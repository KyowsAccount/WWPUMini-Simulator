using System;
using System.Collections.Generic;
using System.Linq;
using Wwpu.Core;

namespace Wwpu.Compiler;

/// <summary>Linha de assembly gerada e a linha do código-fonte de onde veio (0 = sem origem).</summary>
public sealed record AsmLine(string Text, int SourceLine);

/// <summary>
/// Gerador de código. Registradores: R1..Rk são temporários (pilha), os de cima (R7 para baixo) guardam as variáveis
/// mais usadas, R0 nunca é usado. Funções são expandidas no ponto da chamada (a máquina não tem pilha).
/// </summary>
internal sealed class CodeGen
{
    private readonly record struct Op(bool IsImm, int Value, bool IsTemp)
    {
        public int Reg => Value;

        public static Op Imm(int v) => new(true, v & 0xFF, false);

        public static Op R(int r, bool temp) => new(false, r, temp);
    }

    private sealed class ReturnTarget
    {
        public int Reg { get; init; }

        public string Label { get; init; } = "";

        public int Uses { get; set; }
    }

    private readonly ProgramNode _program;
    private readonly Resolver _resolver;
    private readonly DiagnosticBag _diag;
    private readonly CpuVariant _variant;
    private readonly string[] _sourceLines;
    private readonly int _promote;
    private readonly int _ramSize;
    private readonly GpuCommandTable _gpuCommands;

    private readonly List<AsmLine> _lines = new();
    private readonly Stack<(string Break, string Continue)?> _loops = new();
    private readonly Stack<ReturnTarget> _returns = new();
    private int _top;
    private int _tempLimit;
    private int _labelCounter;
    private int _curLine;
    private int _commentLine = -1;
    private string _programEnd = "";
    private readonly Stack<FuncDecl> _inlining = new();

    public CodeGen(ProgramNode program, Resolver resolver, DiagnosticBag diag, CpuVariant variant, string[] sourceLines, int promote, int ramSize = 128, GpuCommandTable? gpuCommands = null)
    {
        _ramSize = ramSize;
        _gpuCommands = gpuCommands ?? GpuCommandTable.Default;
        _program = program;
        _resolver = resolver;
        _diag = diag;
        _variant = variant;
        _sourceLines = sourceLines;
        _promote = promote;
    }

    public IReadOnlyList<AsmLine> Lines => _lines;

    public int MaxTemps { get; private set; }

    public int Promoted { get; private set; }

    /// <summary>Variáveis escalares que podem ir para registrador, da mais usada para a menos usada.</summary>
    public static List<Var> PromotionOrder(Resolver resolver) =>
        resolver.AllVars.Where(IsLive).Where(v => !v.IsArray && v.ConstValue is null).OrderByDescending(v => v.Weight).ToList();

    private static bool IsLive(Var v) => v.Weight > 0 && (v.Owner is null || v.Owner.Called || v.Owner.Name == "main");

    // ---------------- emissão ----------------

    private static readonly HashSet<string> AluMnemonics = new() { "ADD", "ADI", "SUB", "SUI", "AND", "OR", "XOR", "NAND", "NOR", "XNOR" };

    /// <summary>Registrador escrito pela última instrução da ALU, se nada mudou as flags desde então (nem há rótulo no meio).</summary>
    private int _flagsFromReg = -1;

    private void Emit(string text)
    {
        _lines.Add(new AsmLine("    " + text, _curLine));
        _flagsFromReg = -1;
        string mnemonic = text.Split(' ')[0];
        if (!AluMnemonics.Contains(mnemonic))
        {
            return;
        }

        // ADI/SUI escrevem no primeiro operando; as de três registradores, no último
        string[] operands = text[(mnemonic.Length + 1)..].Split(',');
        string target = mnemonic is "ADI" or "SUI" ? operands[0] : operands[^1];
        _flagsFromReg = int.Parse(target.Trim()[1..]);
    }

    private void Label(string name)
    {
        _lines.Add(new AsmLine(name + ":", _curLine));
        _flagsFromReg = -1; // alguém pode saltar para cá com outras flags
    }

    /// <summary>Deixa ZF/PF refletindo o valor do registrador, sem repetir a conta se a última instrução já os deixou assim.</summary>
    private void EmitFlagsOf(int reg)
    {
        if (_flagsFromReg == reg && !_program.UsesSafeMode)
        {
            return;
        }

        Emit($"ADI {R(reg)}, 0");
    }

    private string NewLabel() => $"L{++_labelCounter}";

    private static string R(int r) => $"R{r}";

    private void Error(Node n, string message) => _diag.Error(n.Line, n.Col, message);

    private int AllocTemp(Node at)
    {
        if (_top >= _tempLimit)
        {
            Error(at, "A expressão é complexa demais: acabaram os registradores. Divida em partes usando variáveis.");
            return Math.Max(1, _tempLimit);
        }

        _top++;
        MaxTemps = Math.Max(MaxTemps, _top);
        return _top;
    }

    // ---------------- alocação ----------------

    private void AssignHomes()
    {
        foreach (Var v in _resolver.AllVars)
        {
            v.Register = -1;
            v.RamAddress = -1;
        }

        List<Var> order = PromotionOrder(_resolver);
        Promoted = Math.Min(_promote, order.Count);
        for (int i = 0; i < Promoted; i++)
        {
            order[i].Register = 7 - i;
        }

        _tempLimit = 7 - Promoted;
        int next = 0;
        foreach (Var v in _resolver.AllVars)
        {
            if (!IsLive(v) || v.ConstValue is not null || v.Register >= 0)
            {
                continue;
            }

            int size = v.ArraySize ?? 1;
            if (_ramSize > 256 && size > 1 && (next & 255) + size > 256)
            {
                next = (next + 255) & ~255; // com bancos, um vetor fica inteiro dentro de um banco de 256 bytes
            }

            v.RamAddress = next;
            next += size;
        }

        if (next > _ramSize)
        {
            _diag.Error(1, 1, _ramSize == 128
                ? $"A RAM só tem 128 bytes e o programa precisa de {next}. Use menos variáveis ou vetores menores ou escolha mais RAM no seletor."
                : $"A RAM só tem {_ramSize} bytes e o programa precisa de {next}. Use menos variáveis ou vetores menores ou escolha mais RAM no seletor.");
        }
    }

    // ---------------- acesso à RAM (com bancos) ----------------

    /// <summary>
    /// STR/LOD de um endereço fixo. Acima de 255 o byte alto vai no banco (BANK) e o banco volta a 0 logo depois:
    /// assim o resto do programa sempre pode supor o banco 0.
    /// </summary>
    private void EmitMem(string op, int reg, int address)
    {
        if (address < 256)
        {
            Emit($"{op} {R(reg)}, [{address}]");
            return;
        }

        Emit($"BANK {address >> 8}");
        Emit($"{op} {R(reg)}, [{address & 255}]");
        Emit("BANK 0");
    }

    /// <summary>
    /// Índice variável na Network: soma o byte baixo da base do vetor ao índice, escolhe o banco e usa OUT 6 + STRX/LODX.
    /// O vetor cabe num banco, então índice + byte baixo nunca passa de 255.
    /// </summary>
    private void EmitIndirect(string op, int valueReg, int addrReg, int baseAddress)
    {
        int low = baseAddress & 255;
        int bank = baseAddress >> 8;
        if (low != 0)
        {
            Emit($"ADI {R(addrReg)}, {low}");
        }

        if (bank != 0)
        {
            Emit($"BANK {bank}");
        }

        Emit($"OUT 6, {R(addrReg)}");
        Emit($"{op} {R(valueReg)}, [R0]");
        if (bank != 0)
        {
            Emit("BANK 0");
        }
    }

    // ---------------- programa ----------------

    public void Generate()
    {
        AssignHomes();
        if (_diag.HasErrors)
        {
            return;
        }

        _programEnd = NewLabel();
        _lines.Add(new AsmLine($"; Gerado pelo compilador da WWPU Mini ({(_program.Language == SourceLanguage.C ? "C" : "Python")}).", 0));

        if (_program.Language == SourceLanguage.C)
        {
            foreach (DeclStmt d in _program.Globals)
            {
                GenGlobalInit(d);
            }

            FuncDecl? main = _resolver.Main;
            if (main is not null)
            {
                _curLine = main.Line;
                GenInline(main, new List<Expr>(), main, dest: -1, wantValue: false);
            }
        }
        else
        {
            GenBody(_program.Entry);
        }

        _curLine = 0;
        Label(_programEnd);
        Emit("HLT");
    }

    private void GenGlobalInit(DeclStmt d)
    {
        if (d.Var is null || d.Var.ConstValue is not null)
        {
            return;
        }

        _curLine = d.Line;
        GenDecl(d, skipZeros: true);
    }

    // ---------------- comandos ----------------

    private void Comment(Stmt s)
    {
        _curLine = s.Line;
        if (s.Line > 0 && s.Line != _commentLine && s.Line <= _sourceLines.Length)
        {
            _commentLine = s.Line;
            string text = _sourceLines[s.Line - 1].Trim();
            if (text.Length > 0)
            {
                _lines.Add(new AsmLine("; " + text, s.Line));
            }
        }
    }

    private void GenBody(List<Stmt> body)
    {
        foreach (Stmt s in body)
        {
            GenStmt(s);
        }
    }

    private void GenStmt(Stmt s)
    {
        Comment(s);
        int mark = _top;
        switch (s)
        {
            case BlockStmt b:
                GenBody(b.Body);
                break;
            case DeclStmt d:
                GenDecl(d, skipZeros: false);
                break;
            case AssignStmt a:
                GenAssign(a);
                break;
            case ExprStmt e:
                if (e.E is CallExpr call)
                {
                    GenCall(call, -1, wantValue: false);
                }

                break;
            case IfStmt i:
                GenIf(i);
                break;
            case WhileStmt w:
                GenWhile(w);
                break;
            case ForStmt f:
                GenFor(f);
                break;
            case BreakStmt:
                if (_loops.Count == 0 || _loops.Peek() is null)
                {
                    Error(s, "'break' fora de um laço.");
                }
                else
                {
                    Emit($"JMP {_loops.Peek()!.Value.Break}");
                }

                break;
            case ContinueStmt:
                if (_loops.Count == 0 || _loops.Peek() is null)
                {
                    Error(s, "'continue' fora de um laço.");
                }
                else
                {
                    Emit($"JMP {_loops.Peek()!.Value.Continue}");
                }

                break;
            case ReturnStmt r:
                GenReturn(r);
                break;
        }

        _top = mark;
    }

    private void GenDecl(DeclStmt d, bool skipZeros)
    {
        Var? v = d.Var;
        if (v is null || v.ConstValue is not null)
        {
            return;
        }

        if (d.ArraySize.HasValue)
        {
            if (d.ArrayInit is null)
            {
                return;
            }

            // Python reexecuta a atribuição de lista; só no começo do programa dá para confiar na RAM zerada.
            bool canSkipZero = skipZeros || (_program.Language == SourceLanguage.Python && _program.Entry.Contains(d) && v.Assignments == 1);
            int size = v.ArraySize ?? 0;
            int arrayMark = _top;
            int cache = AllocTemp(d);
            int cachedValue = -1;
            for (int i = 0; i < size; i++)
            {
                Expr element = d.FillWithFirst ? d.ArrayInit[0] : i < d.ArrayInit.Count ? d.ArrayInit[i] : new IntLit(0);
                if (element is IntLit lit)
                {
                    if (lit.Value == 0 && canSkipZero)
                    {
                        continue;
                    }

                    if (cachedValue != lit.Value)
                    {
                        Emit($"LDI {R(cache)}, {lit.Value}");
                        cachedValue = lit.Value;
                    }

                    EmitMem("STR", cache, v.RamAddress + i);
                    continue;
                }

                Op value = GenExpr(element);
                StoreRam(v.RamAddress + i, value, d);
                cachedValue = -1; // o temporário do cache pode ter sido reaproveitado
                _top = arrayMark + 1;
            }

            _top = arrayMark;
            return;
        }

        if (d.Init is null)
        {
            return;
        }

        if (skipZeros && d.Init is IntLit { Value: 0 })
        {
            return;
        }

        StoreVar(v, d.Init, d);
    }

    private void GenAssign(AssignStmt a)
    {
        Expr value = a.Value;
        if (a.Op is not null)
        {
            Expr current = a.Target is NameRef n
                ? new NameRef(n.Name) { Var = n.Var }.At<NameRef>(a.Line, a.Col)
                : CloneIndex((IndexRef)a.Target);
            value = new BinaryExpr(a.Op, current, a.Value).At<BinaryExpr>(a.Line, a.Col);
        }

        if (a.Op is not null && a.Target is IndexRef { Var: { } cv, Index: not IntLit } cix && HasCall(cix.Index))
        {
            GenCompoundOnce(a, cix, cv);
            return;
        }

        switch (a.Target)
        {
            case NameRef { Var: { } v } target:
                if (v.ConstValue is not null)
                {
                    return; // atribuição única já embutida como constante
                }

                if (v.IsArray)
                {
                    Error(target, $"'{v.Name}' é um vetor: atribua a um elemento.");
                    return;
                }

                StoreVar(v, value, a);
                break;
            case IndexRef { Var: { } av } ix:
                GenIndexWrite(ix, av, value, a);
                break;
        }
    }

    /// <summary>Valor já calculado (um registrador que não pode ser consumido), usado para não repetir uma expressão com chamada.</summary>
    private sealed class PreEvaluated : Expr
    {
        public PreEvaluated(int register) { Register = register; }

        public int Register { get; }
    }

    /// <summary><c>v[f()] op= x</c>: o índice (que chama função ou lê porta) é calculado uma vez só.</summary>
    private void GenCompoundOnce(AssignStmt a, IndexRef ix, Var v)
    {
        int mark = _top;
        Op idx = GenReg(ix.Index);
        Op shared = Op.R(idx.Reg, false); // quem usar o índice copia antes de mexer
        int current = AllocTemp(ix);
        ReadElement(ix, v, current, shared);
        PreEvaluated old = new PreEvaluated(current);
        BinaryExpr combined = new BinaryExpr(a.Op!, old, a.Value).At<BinaryExpr>(a.Line, a.Col);
        Op val = GenReg(combined);
        WriteElement(ix, v, val, shared);
        _top = mark;
    }

    private static IndexRef CloneIndex(IndexRef ix) =>
        new IndexRef(ix.Name, ix.Index) { Var = ix.Var }.At<IndexRef>(ix.Line, ix.Col);

    /// <summary>Calcula a expressão e grava na variável (registrador ou RAM).</summary>
    private void StoreVar(Var v, Expr value, Node at)
    {
        int mark = _top;
        if (v.Register >= 0)
        {
            GenExpr(value, v.Register);
        }
        else
        {
            Op op = GenExpr(value);
            StoreRam(v.RamAddress, op, at);
        }

        _top = mark;
    }

    private void StoreRam(int address, Op op, Node at)
    {
        if (op.IsImm)
        {
            int t = AllocTemp(at);
            Emit($"LDI {R(t)}, {op.Value}");
            EmitMem("STR", t, address);
            return;
        }

        EmitMem("STR", op.Reg, address);
    }

    private void GenIf(IfStmt i)
    {
        if (i.Cond is IntLit c)
        {
            if (c.Value != 0)
            {
                GenBody(i.Then);
            }
            else if (i.Else is not null)
            {
                GenBody(i.Else);
            }

            return;
        }

        string elseLabel = NewLabel();
        GenCondJump(i.Cond, elseLabel, jumpWhen: false);
        GenBody(i.Then);
        if (i.Else is { Count: > 0 })
        {
            string end = NewLabel();
            Emit($"JMP {end}");
            Label(elseLabel);
            GenBody(i.Else);
            Label(end);
        }
        else
        {
            Label(elseLabel);
        }
    }

    private void GenWhile(WhileStmt w)
    {
        string top = NewLabel();
        string cont = w.DoWhile ? NewLabel() : top;
        string end = NewLabel();
        bool alwaysTrue = w.Cond is IntLit { Value: not 0 };
        if (w.Cond is IntLit { Value: 0 } && !w.DoWhile)
        {
            return;
        }

        _loops.Push((end, cont));
        if (w.DoWhile)
        {
            Label(top);
            GenBody(w.Body);
            Label(cont);
            _curLine = w.Line;
            if (alwaysTrue)
            {
                Emit($"JMP {top}");
            }
            else
            {
                GenCondJump(w.Cond, top, jumpWhen: true);
            }
        }
        else
        {
            Label(top);
            if (!alwaysTrue)
            {
                GenCondJump(w.Cond, end, jumpWhen: false);
            }

            GenBody(w.Body);
            _curLine = w.Line;
            Emit($"JMP {top}");
        }

        _loops.Pop();
        Label(end);
    }

    private void GenFor(ForStmt f)
    {
        GenBody(f.Init);
        string top = NewLabel();
        string cont = NewLabel();
        string end = NewLabel();
        if (f.Cond is IntLit { Value: 0 })
        {
            return;
        }

        _loops.Push((end, cont));
        Label(top);
        if (f.Cond is not null and not IntLit)
        {
            GenCondJump(f.Cond, end, jumpWhen: false);
        }

        GenBody(f.Body);
        Label(cont);
        if (f.Step is not null)
        {
            GenStmt(f.Step);
        }

        _curLine = f.Line;
        Emit($"JMP {top}");
        _loops.Pop();
        Label(end);
    }

    private void GenReturn(ReturnStmt r)
    {
        if (_returns.Count == 0)
        {
            // return no programa principal: termina
            Emit($"JMP {_programEnd}");
            return;
        }

        ReturnTarget target = _returns.Peek();
        if (r.Value is not null)
        {
            if (target.Reg < 0)
            {
                GenExpr(r.Value); // descartado, mas pode ter efeitos
            }
            else
            {
                GenExpr(r.Value, target.Reg);
            }
        }

        target.Uses++;
        Emit($"JMP {target.Label}");
    }

    // ---------------- condições ----------------

    /// <summary>Salta para o rótulo quando a verdade da expressão for igual a <paramref name="jumpWhen"/>; senão segue em frente.</summary>
    private void GenCondJump(Expr e, string target, bool jumpWhen)
    {
        if (e is IntLit lit)
        {
            if ((lit.Value != 0) == jumpWhen)
            {
                Emit($"JMP {target}");
            }

            return;
        }

        int mark = _top;
        switch (e)
        {
            case UnaryExpr { Op: "!" } u:
                GenCondJump(u.Operand, target, !jumpWhen);
                break;
            case BinaryExpr { Op: "&&" } and:
                if (!jumpWhen)
                {
                    GenCondJump(and.Left, target, false);
                    GenCondJump(and.Right, target, false);
                }
                else
                {
                    string skip = NewLabel();
                    GenCondJump(and.Left, skip, false);
                    GenCondJump(and.Right, target, true);
                    Label(skip);
                }

                break;
            case BinaryExpr { Op: "||" } or:
                if (jumpWhen)
                {
                    GenCondJump(or.Left, target, true);
                    GenCondJump(or.Right, target, true);
                }
                else
                {
                    string skip = NewLabel();
                    GenCondJump(or.Left, skip, true);
                    GenCondJump(or.Right, target, false);
                    Label(skip);
                }

                break;
            case BinaryExpr b when b.Op is "==" or "!=" or "<" or "<=" or ">" or ">=":
                GenCompareJump(b, target, jumpWhen);
                break;
            default:
            {
                Op a = GenExpr(e);
                if (a.IsImm)
                {
                    if ((a.Value != 0) == jumpWhen)
                    {
                        Emit($"JMP {target}");
                    }
                }
                else
                {
                    EmitFlagsOf(a.Reg);
                    Emit($"BRC {(jumpWhen ? "NZF" : "ZF")}, {target}");
                }

                break;
            }
        }

        _top = mark;
    }

    /// <summary>Avalia os dois lados; se o da direita chama função, o da esquerda que mora num registrador de variável é copiado antes.</summary>
    private (Op A, Op B) GenOperands(Expr left, Expr right)
    {
        Op a = GenExpr(left);
        if (!a.IsImm && !a.IsTemp && HasCall(right))
        {
            int t = AllocTemp(left);
            Emit($"MOV {R(a.Reg)}, {R(t)}");
            a = Op.R(t, true);
        }

        Op b = GenExpr(right);
        return (a, b);
    }

    private void GenCompareJump(BinaryExpr b, string target, bool jumpWhen)
    {
        (Op a, Op c) = GenOperands(b.Left, b.Right);
        if (a.IsImm && c.IsImm)
        {
            bool truth = b.Op switch
            {
                "==" => a.Value == c.Value,
                "!=" => a.Value != c.Value,
                "<" => a.Value < c.Value,
                "<=" => a.Value <= c.Value,
                ">" => a.Value > c.Value,
                _ => a.Value >= c.Value
            };
            if (truth == jumpWhen)
            {
                Emit($"JMP {target}");
            }

            return;
        }

        if (b.Op is "==" or "!=")
        {
            bool jumpOnZero = (b.Op == "==") == jumpWhen;
            if (a.IsImm)
            {
                (a, c) = (c, a);
            }

            if (c.IsImm)
            {
                if (c.Value == 0)
                {
                    EmitFlagsOf(a.Reg);
                }
                else
                {
                    int r = a.IsTemp ? a.Reg : CopyToTemp(a, b);
                    Emit($"SUI {R(r)}, {c.Value}");
                }
            }
            else
            {
                int t = a.IsTemp ? a.Reg : c.IsTemp ? c.Reg : AllocTemp(b);
                Emit($"SUB {R(a.Reg)}, {R(c.Reg)}, {R(t)}");
            }

            Emit($"BRC {(jumpOnZero ? "ZF" : "NZF")}, {target}");
            return;
        }

        // Comparações de ordem: a > b  <=>  carry de (a + ~b). a < b = b > a; a <= b = não (a > b); a >= b = não (b > a).
        (Op x, Op y, bool negate) = b.Op switch
        {
            ">" => (a, c, false),
            "<" => (c, a, false),
            "<=" => (a, c, true),
            _ => (c, a, true) // ">="
        };
        GenGreaterFlag(x, y, b);
        bool jumpOnCarry = negate ? !jumpWhen : jumpWhen;
        Emit($"BRC {(jumpOnCarry ? "OF" : "NOF")}, {target}");
    }

    private int CopyToTemp(Op a, Node at)
    {
        int t = AllocTemp(at);
        if (a.IsImm)
        {
            Emit($"LDI {R(t)}, {a.Value}");
        }
        else
        {
            Emit($"MOV {R(a.Reg)}, {R(t)}");
        }

        return t;
    }

    /// <summary>Deixa OF = (x &gt; y), sem sinal: o carry de x + (255 - y).</summary>
    private void GenGreaterFlag(Op x, Op y, Node at)
    {
        if (y.IsImm)
        {
            int r = x.IsImm ? CopyToTemp(x, at) : x.IsTemp ? x.Reg : CopyToTemp(x, at);
            Emit($"ADI {R(r)}, {255 - y.Value}");
            return;
        }

        int t = y.IsTemp ? y.Reg : AllocTemp(at);
        Emit($"NAND {R(y.Reg)}, {R(y.Reg)}, {R(t)}");
        if (x.IsImm)
        {
            Emit($"ADI {R(t)}, {x.Value}");
        }
        else
        {
            Emit($"ADD {R(x.Reg)}, {R(t)}, {R(t)}");
        }
    }

    private static bool HasCall(Expr e) => e switch
    {
        CallExpr => true,
        UnaryExpr u => HasCall(u.Operand),
        BinaryExpr b => HasCall(b.Left) || HasCall(b.Right),
        CondExpr c => HasCall(c.Cond) || HasCall(c.Then) || HasCall(c.Else),
        IndexRef i => HasCall(i.Index),
        _ => false
    };

    // ---------------- expressões ----------------

    /// <summary>Resultado como registrador (carrega constantes num temporário).</summary>
    private Op GenReg(Expr e)
    {
        Op op = GenExpr(e);
        if (!op.IsImm)
        {
            return op;
        }

        int t = AllocTemp(e);
        Emit($"LDI {R(t)}, {op.Value}");
        return Op.R(t, true);
    }

    /// <summary>
    /// Avalia a expressão. Com <paramref name="dest"/> &gt;= 0 o valor termina nesse registrador. Sem destino, o resultado
    /// é uma constante, um registrador de variável ou o temporário mais baixo livre.
    /// </summary>
    private Op GenExpr(Expr e, int dest = -1)
    {
        int mark = _top;
        Op result = GenExprInner(e, dest);
        if (dest >= 0)
        {
            if (result.IsImm)
            {
                Emit($"LDI {R(dest)}, {result.Value}");
            }
            else if (result.Reg != dest)
            {
                Emit($"MOV {R(result.Reg)}, {R(dest)}");
            }

            _top = mark;
            return Op.R(dest, false);
        }

        if (result.IsTemp)
        {
            if (result.Reg != mark + 1)
            {
                Emit($"MOV {R(result.Reg)}, {R(mark + 1)}");
                result = Op.R(mark + 1, true);
            }

            _top = mark + 1;
            MaxTemps = Math.Max(MaxTemps, _top);
        }
        else
        {
            _top = mark;
        }

        return result;
    }

    private Op GenExprInner(Expr e, int dest)
    {
        switch (e)
        {
            case IntLit lit:
                return Op.Imm(lit.Value);
            case NameRef n:
                return GenName(n, dest);
            case IndexRef ix:
                return GenIndexRead(ix, dest);
            case PreEvaluated pre:
                return Op.R(pre.Register, false);
            case UnaryExpr u:
                return GenUnary(u, dest);
            case BinaryExpr b:
                return GenBinary(b, dest);
            case CondExpr c:
                return GenTernary(c, dest);
            case CallExpr call:
                return GenCall(call, dest, wantValue: true) ?? Op.Imm(0);
            default:
                Error(e, "Expressão não suportada.");
                return Op.Imm(0);
        }
    }

    private Op GenName(NameRef n, int dest)
    {
        Var? v = n.Var;
        if (v is null)
        {
            return Op.Imm(0);
        }

        if (v.ConstValue.HasValue)
        {
            return Op.Imm(v.ConstValue.Value);
        }

        if (v.IsArray)
        {
            Error(n, $"'{v.Name}' é um vetor: use {v.Name}[i].");
            return Op.Imm(0);
        }

        if (v.Register >= 0)
        {
            return Op.R(v.Register, false);
        }

        int t = dest >= 0 ? dest : AllocTemp(n);
        EmitMem("LOD", t, v.RamAddress);
        return Op.R(t, dest < 0);
    }

    private Op GenUnary(UnaryExpr u, int dest)
    {
        if (u.Op == "!")
        {
            return GenBoolValue(u, dest);
        }

        Op a = GenReg(u.Operand);
        if (u.Op == "~")
        {
            int t = dest >= 0 ? dest : a.IsTemp ? a.Reg : AllocTemp(u);
            Emit($"NAND {R(a.Reg)}, {R(a.Reg)}, {R(t)}");
            return Op.R(t, dest < 0);
        }

        // -x = 0 - x
        int z = AllocTemp(u);
        Emit($"LDI {R(z)}, 0");
        int target = dest >= 0 ? dest : a.IsTemp ? a.Reg : z;
        Emit($"SUB {R(z)}, {R(a.Reg)}, {R(target)}");
        return Op.R(target, dest < 0);
    }

    private Op GenBoolValue(Expr e, int dest)
    {
        int t = AllocTemp(e);
        string end = NewLabel();
        Emit($"LDI {R(t)}, 1");
        GenCondJump(e, end, jumpWhen: true);
        Emit($"LDI {R(t)}, 0");
        Label(end);
        return Op.R(t, true);
    }

    private Op GenTernary(CondExpr c, int dest)
    {
        int t = dest >= 0 ? dest : AllocTemp(c);
        string elseLabel = NewLabel();
        string end = NewLabel();
        GenCondJump(c.Cond, elseLabel, jumpWhen: false);
        GenExpr(c.Then, t);
        Emit($"JMP {end}");
        Label(elseLabel);
        GenExpr(c.Else, t);
        Label(end);
        return Op.R(t, dest < 0);
    }

    private Op GenBinary(BinaryExpr b, int dest)
    {
        switch (b.Op)
        {
            case "+":
            case "-":
            case "&":
            case "|":
            case "^":
                return GenAlu(b, dest);
            case "*":
                return GenMul(b, dest);
            case "/":
            case "%":
                return GenDivMod(b, dest);
            case "<<":
            case ">>":
                return GenShift(b, dest);
            default:
                return GenBoolValue(b, dest);
        }
    }

    private static string AluMnemonic(string op) => op switch
    {
        "+" => "ADD",
        "-" => "SUB",
        "&" => "AND",
        "|" => "OR",
        _ => "XOR"
    };

    private Op GenAlu(BinaryExpr b, int dest)
    {
        (Op a, Op c) = GenOperands(b.Left, b.Right);
        string op = b.Op;
        bool commutative = op != "-";

        if (a.IsImm && c.IsImm && !(op == "+" && _program.UsesSafeMode))
        {
            return Op.Imm(ConstMath.Apply(op, a.Value, c.Value) ?? 0);
        }

        if (a.IsImm && c.IsImm)
        {
            int t = AllocTemp(b);
            Emit($"LDI {R(t)}, {a.Value}");
            a = Op.R(t, true);
        }

        if (a.IsImm && commutative)
        {
            (a, c) = (c, a);
        }

        if (c.IsImm && !a.IsImm && op is "+" or "-")
        {
            int target = dest >= 0 ? dest : a.IsTemp ? a.Reg : AllocTemp(b);
            if (target != a.Reg)
            {
                Emit($"MOV {R(a.Reg)}, {R(target)}");
            }

            if (c.Value != 0)
            {
                Emit($"{(op == "+" ? "ADI" : "SUI")} {R(target)}, {c.Value}");
            }

            return Op.R(target, dest < 0);
        }

        // demais casos precisam dos dois lados em registrador
        if (a.IsImm)
        {
            int t = AllocTemp(b);
            Emit($"LDI {R(t)}, {a.Value}");
            a = Op.R(t, true);
        }

        if (c.IsImm)
        {
            int t = AllocTemp(b);
            Emit($"LDI {R(t)}, {c.Value}");
            c = Op.R(t, true);
        }

        int res = dest >= 0 ? dest : a.IsTemp ? a.Reg : c.IsTemp ? c.Reg : AllocTemp(b);
        Emit($"{AluMnemonic(op)} {R(a.Reg)}, {R(c.Reg)}, {R(res)}");
        return Op.R(res, dest < 0);
    }

    private Op GenMul(BinaryExpr b, int dest)
    {
        (Op a, Op c) = GenOperands(b.Left, b.Right);
        if (a.IsImm && c.IsImm)
        {
            if (!_program.UsesSafeMode)
            {
                return Op.Imm(ConstMath.Apply("*", a.Value, c.Value) ?? 0);
            }

            a = Op.R(CopyToTemp(a, b), true); // com SafeMode quem soma satura é a máquina
        }

        if (a.IsImm)
        {
            (a, c) = (c, a);
        }

        if (c.IsImm)
        {
            int k = c.Value;
            if (k == 0)
            {
                return Op.Imm(0);
            }

            if (k == 1)
            {
                return a;
            }

            int acc = a.IsTemp ? a.Reg : AllocTemp(b);
            if (k is 2 or 4 or 8 or 16 or 32 or 64 or 128)
            {
                if (acc != a.Reg)
                {
                    Emit($"MOV {R(a.Reg)}, {R(acc)}");
                }

                for (int i = 1; i < k; i <<= 1)
                {
                    Emit($"ADD {R(acc)}, {R(acc)}, {R(acc)}");
                }

                return Op.R(acc, true);
            }

            if (k <= 5)
            {
                // a * k = a + a + ... (k parcelas); precisa manter 'a' intacto: copia para um acumulador novo
                int sum = AllocTemp(b);
                Emit($"MOV {R(a.Reg)}, {R(sum)}");
                for (int i = 1; i < k; i++)
                {
                    Emit($"ADD {R(sum)}, {R(a.Reg)}, {R(sum)}");
                }

                return Op.R(sum, true);
            }

            int total = AllocTemp(b);
            int count = AllocTemp(b);
            string loop = NewLabel();
            Emit($"LDI {R(total)}, 0");
            Emit($"LDI {R(count)}, {k}");
            Label(loop);
            Emit($"ADD {R(total)}, {R(a.Reg)}, {R(total)}");
            Emit($"SUI {R(count)}, 1");
            Emit($"BRC NZF, {loop}");
            return Op.R(total, true);
        }

        int acc2 = AllocTemp(b);
        int cnt = AllocTemp(b);
        string top = NewLabel();
        string end = NewLabel();
        Emit($"LDI {R(acc2)}, 0");
        Emit($"MOV {R(c.Reg)}, {R(cnt)}");
        Emit($"ADI {R(cnt)}, 0");
        Emit($"BRC ZF, {end}");
        Label(top);
        Emit($"ADD {R(acc2)}, {R(a.Reg)}, {R(acc2)}");
        Emit($"SUI {R(cnt)}, 1");
        Emit($"BRC NZF, {top}");
        Label(end);
        return Op.R(acc2, true);
    }

    private Op GenShift(BinaryExpr b, int dest)
    {
        if (b.Right is not IntLit amount)
        {
            Error(b.Right, "O deslocamento precisa de uma quantidade constante (ex.: x << 2).");
            return Op.Imm(0);
        }

        int n = amount.Value;
        if (n >= 8)
        {
            if (HasCall(b.Left))
            {
                GenExpr(b.Left); // o resultado é sempre 0, mas a chamada precisa acontecer
            }

            return Op.Imm(0);
        }

        if (b.Op == ">>")
        {
            if (n == 0)
            {
                return GenExpr(b.Left);
            }

            BinaryExpr div = new BinaryExpr("/", b.Left, new IntLit(1 << n).At<IntLit>(b.Line, b.Col)).At<BinaryExpr>(b.Line, b.Col);
            return GenDivMod(div, dest);
        }

        Op a = GenReg(b.Left);
        if (n == 0)
        {
            return a;
        }

        int acc = a.IsTemp ? a.Reg : AllocTemp(b);
        if (acc != a.Reg)
        {
            Emit($"MOV {R(a.Reg)}, {R(acc)}");
        }

        for (int i = 0; i < n; i++)
        {
            Emit($"ADD {R(acc)}, {R(acc)}, {R(acc)}");
        }

        return Op.R(acc, true);
    }

    private Op GenDivMod(BinaryExpr b, int dest)
    {
        bool wantQuotient = b.Op == "/";
        (Op a, Op c) = GenOperands(b.Left, b.Right);
        if (c.IsImm && c.Value == 0)
        {
            Error(b, "Divisão por zero.");
            return Op.Imm(0);
        }

        if (a.IsImm && c.IsImm)
        {
            return Op.Imm(ConstMath.Apply(b.Op, a.Value, c.Value) ?? 0);
        }

        // x % 2^k  =  x & (2^k - 1)
        if (!wantQuotient && c.IsImm && !a.IsImm && (c.Value & (c.Value - 1)) == 0)
        {
            int mask = c.Value - 1;
            int t = AllocTemp(b);
            Emit($"LDI {R(t)}, {mask}");
            int res = a.IsTemp ? a.Reg : t;
            Emit($"AND {R(a.Reg)}, {R(t)}, {R(res)}");
            return Op.R(res, true);
        }

        // resto (r) começa como cópia do dividendo
        int r;
        if (a.IsImm)
        {
            r = AllocTemp(b);
            Emit($"LDI {R(r)}, {a.Value}");
        }
        else
        {
            r = a.IsTemp ? a.Reg : CopyToTemp(a, b);
        }

        int q = wantQuotient ? AllocTemp(b) : -1;
        int tmp = AllocTemp(b);
        string top = NewLabel();
        string end = NewLabel();
        if (q >= 0)
        {
            Emit($"LDI {R(q)}, 0");
        }

        if (c.IsImm)
        {
            Label(top);
            Emit($"NAND {R(r)}, {R(r)}, {R(tmp)}");
            Emit($"ADI {R(tmp)}, {c.Value}");
            Emit($"BRC OF, {end}"); // divisor > resto: terminou
            Emit($"SUI {R(r)}, {c.Value}");
        }
        else
        {
            if (q >= 0)
            {
                string notZero = NewLabel();
                Emit($"ADI {R(c.Reg)}, 0");
                Emit($"BRC NZF, {notZero}");
                Emit($"LDI {R(q)}, 255"); // divisão por zero: quociente 255, resto = dividendo
                Emit($"JMP {end}");
                Label(notZero);
            }
            else
            {
                Emit($"ADI {R(c.Reg)}, 0");
                Emit($"BRC ZF, {end}"); // divisão por zero: resto = dividendo
            }

            Label(top);
            Emit($"NAND {R(r)}, {R(r)}, {R(tmp)}");
            Emit($"ADD {R(c.Reg)}, {R(tmp)}, {R(tmp)}");
            Emit($"BRC OF, {end}");
            Emit($"SUB {R(r)}, {R(c.Reg)}, {R(r)}");
        }

        if (q >= 0)
        {
            Emit($"ADI {R(q)}, 1");
        }

        Emit($"JMP {top}");
        Label(end);
        return Op.R(wantQuotient ? q : r, true);
    }

    // ---------------- vetores ----------------

    private bool HasIndirect => _variant == CpuVariant.Network;

    private int ConstIndex(IndexRef ix, Var v, int index)
    {
        if (index >= (v.ArraySize ?? 0))
        {
            Error(ix, $"O índice {index} está fora do vetor '{v.Name}' (tamanho {v.ArraySize}).");
        }

        return v.RamAddress + index;
    }

    private Op GenIndexRead(IndexRef ix, int dest)
    {
        Var? v = ix.Var;
        if (v is null)
        {
            return Op.Imm(0);
        }

        if (ix.Index is IntLit lit)
        {
            int t = dest >= 0 ? dest : AllocTemp(ix);
            EmitMem("LOD", t, ConstIndex(ix, v, lit.Value));
            return Op.R(t, dest < 0);
        }

        int result = AllocTemp(ix);
        Op idx = GenReg(ix.Index);
        ReadElement(ix, v, result, idx);
        return Op.R(result, true);
    }

    /// <summary>Lê v[idx] (índice variável, já em registrador) para o registrador <paramref name="result"/>.</summary>
    private void ReadElement(IndexRef ix, Var v, int result, Op idx)
    {
        if (HasIndirect)
        {
            int addr = idx.IsTemp ? idx.Reg : CopyToTemp(idx, ix);
            EmitIndirect("LODX", result, addr, v.RamAddress);
            return;
        }

        // sem endereçamento indireto: sequência de comparações; o último elemento não precisa de teste
        // (um índice fora do vetor é indefinido, como em C: na prática cai no último elemento)
        int counter = idx.IsTemp ? idx.Reg : CopyToTemp(idx, ix);
        string end = NewLabel();
        int size = v.ArraySize ?? 0;
        for (int k = 0; k < size; k++)
        {
            if (k == size - 1)
            {
                EmitMem("LOD", result, v.RamAddress + k);
                break;
            }

            string next = NewLabel();
            if (k == 0)
            {
                EmitFlagsOf(counter);
            }
            else
            {
                Emit($"SUI {R(counter)}, 1");
            }

            Emit($"BRC NZF, {next}");
            EmitMem("LOD", result, v.RamAddress + k);
            Emit($"JMP {end}");
            Label(next);
        }

        Label(end);
    }

    private void GenIndexWrite(IndexRef ix, Var v, Expr value, Node at)
    {
        int mark = _top;
        if (ix.Index is IntLit lit)
        {
            Op op = GenExpr(value);
            StoreRam(ConstIndex(ix, v, lit.Value), op, at);
            _top = mark;
            return;
        }

        Op val = GenReg(value);
        if (!val.IsTemp && HasCall(ix.Index))
        {
            val = Op.R(CopyToTemp(val, ix), true); // a chamada do índice pode mudar a variável; vale o valor lido antes
        }

        Op idx = GenReg(ix.Index);
        WriteElement(ix, v, val, idx);
        _top = mark;
    }

    /// <summary>Grava o registrador <paramref name="val"/> em v[idx] (índice variável, já em registrador).</summary>
    private void WriteElement(IndexRef ix, Var v, Op val, Op idx)
    {
        if (HasIndirect)
        {
            int addr = idx.IsTemp ? idx.Reg : CopyToTemp(idx, ix);
            EmitIndirect("STRX", val.Reg, addr, v.RamAddress);
            return;
        }

        int counter = idx.IsTemp ? idx.Reg : CopyToTemp(idx, ix);
        string end = NewLabel();
        int size = v.ArraySize ?? 0;
        for (int k = 0; k < size; k++)
        {
            if (k == size - 1)
            {
                EmitMem("STR", val.Reg, v.RamAddress + k);
                break;
            }

            string next = NewLabel();
            if (k == 0)
            {
                EmitFlagsOf(counter);
            }
            else
            {
                Emit($"SUI {R(counter)}, 1");
            }

            Emit($"BRC NZF, {next}");
            EmitMem("STR", val.Reg, v.RamAddress + k);
            Emit($"JMP {end}");
            Label(next);
        }

        Label(end);
    }

    // ---------------- chamadas ----------------

    private Op? GenCall(CallExpr call, int dest, bool wantValue)
    {
        switch (call.Name)
        {
            case "inp":
            {
                if (!ConstArg(call, 0, 1, 5, "porta de entrada", out int port))
                {
                    return Op.Imm(0);
                }

                int t = dest >= 0 ? dest : AllocTemp(call);
                Emit($"IN {port}, {R(t)}");
                return Op.R(t, dest < 0);
            }

            case "out":
            {
                if (call.Args.Count != 2)
                {
                    Error(call, "out(porta, valor) espera 2 argumentos.");
                    return null;
                }

                if (!ConstArg(call, 0, 1, 6, "porta de saída", out int port))
                {
                    return null;
                }

                int mark = _top;
                Op value = GenReg(call.Args[1]);
                Emit($"OUT {port}, {R(value.Reg)}");
                _top = mark;
                RejectValue(call, wantValue);
                return null;
            }

            case "halt":
                if (call.Args.Count != 0)
                {
                    Error(call, "halt() não tem argumentos.");
                }

                Emit("HLT");
                RejectValue(call, wantValue);
                return null;
            case "cfg":
            {
                if (call.Args.Count != 1)
                {
                    Error(call, "cfg() recebe um único valor de 8 bits, em que cada bit liga um modo: cfg(SafeMode | ZeroReg). " +
                        "A forma cfg(modo, estado) não existe mais; cfg(0) desliga todos.");
                    return null;
                }

                if (ConstArg(call, 0, 0, 255, "valor do CFG", out int cfgValue))
                {
                    // modos que mudam o que o código gerado assume (flags, RAM, desvios): só valem em assembly
                    int blocked = cfgValue & (CfgBits.Mask(CfgMode.FlagsLock, CfgMode.RomMode, CfgMode.IgnoreJmps, CfgMode.RcwCram));
                    if (blocked != 0)
                    {
                        Error(call, $"O CFG ligaria {CfgBits.Format(blocked).Replace("|", ", ")}: esses modos não podem ser ligados em C ou Python, " +
                            "porque mudam o que o compilador assume (flags, RAM ou desvios) e o programa gerado funcionaria errado. " +
                            "Para usá-los, escreva em assembly (\"Ver assembly gerado\" → \"Usar como assembly\", ou escolha Assembly na lista de linguagens).");
                    }
                    else
                    {
                        Emit($"CFG {CfgBits.Format(cfgValue)}");
                    }
                }

                RejectValue(call, wantValue);
                return null;
            }

            case "len":
                Error(call, "len() só vale para uma lista.");
                return Op.Imm(0);
        }

        if (call.Func is null)
        {
            return Resolver.GpuBuiltins.Contains(call.Name) ? GenGpuCall(call, dest, wantValue) : Op.Imm(0);
        }

        return GenInline(call.Func, call.Args, call, dest, wantValue);
    }

    // ---------------- GPU como funções (print, pixel, line, ...) ----------------
    // Os códigos são os padrão (provisórios) de godot/gpu_commands.json: 1..14 na ordem da Tabela 7 do relatório.

    private Op? GenGpuCall(CallExpr call, int dest, bool wantValue)
    {
        if (_variant != CpuVariant.Gpu)
        {
            string what = call.Name is "print" or "puts" or "printf" or "number" ? "escreve nos displays" : "desenha na tela";
            Error(call, $"{call.Name}() {what} da GPU: escolha a variante GPU na barra de cima. Nas outras variantes use out(porta, valor) e inp(porta).");
            return wantValue ? Op.Imm(0) : null;
        }

        switch (call.Name)
        {
            case "print":
            case "puts":
            case "printf":
                GenPrint(call);
                break;
            case "number":
                if (GpuArgs(call, 1, "number(valor)"))
                {
                    GenNumber(call, call.Args[0]);
                }

                break;
            case "pixel":
                if (GpuArgs(call, 2, "pixel(x, y)"))
                {
                    GpuPorts(new[] { call.Args[0], call.Args[1] }, new[] { 3, 5 });
                    GpuCommand(call, GpuCommandKind.Pnd);
                }

                break;
            case "line":
                if (GpuArgs(call, 4, "line(x0, y0, x1, y1)"))
                {
                    GpuPorts(call.Args.ToArray(), new[] { 3, 5, 2, 4 });
                    GpuCommand(call, GpuCommandKind.Drw);
                }

                break;
            case "show":
                if (GpuArgs(call, 0, "show()"))
                {
                    GpuCommand(call, GpuCommandKind.Mbs);
                }

                break;
            case "clear":
                if (GpuArgs(call, 0, "clear()"))
                {
                    GpuCommand(call, GpuCommandKind.Cev);
                }

                break;
            case "clear_buffer":
                if (GpuArgs(call, 0, "clear_buffer()"))
                {
                    GpuCommand(call, GpuCommandKind.Csb);
                }

                break;
            case "read_pixel":
            {
                if (!GpuArgs(call, 2, "read_pixel(x, y)"))
                {
                    return Op.Imm(0);
                }

                GpuPorts(new[] { call.Args[0], call.Args[1] }, new[] { 3, 5 });
                GpuCommand(call, GpuCommandKind.Pxd);
                int t = dest >= 0 ? dest : AllocTemp(call);
                Emit($"IN 1, {R(t)}");
                return Op.R(t, dest < 0);
            }
        }

        RejectValue(call, wantValue);
        return null;
    }

    private bool GpuArgs(CallExpr call, int count, string usage)
    {
        if (call.Args.Count == count)
        {
            return true;
        }

        Error(call, $"Use {usage}: esperava {count} argumento(s), mas recebeu {call.Args.Count}.");
        return false;
    }

    /// <summary>OUT 6 = o código do comando (dispara a GPU).</summary>
    private void GpuCommand(Node at, GpuCommandKind kind)
    {
        if (!GpuCode(at, kind, out int code))
        {
            return;
        }

        int mark = _top;
        int t = AllocTemp(at);
        Emit($"LDI {R(t)}, {code}");
        Emit($"OUT 6, {R(t)}");
        _top = mark;
    }

    /// <summary>O código do comando na tabela de comandos da GPU em uso (godot/gpu_commands.json, que o usuário pode editar).</summary>
    private bool GpuCode(Node at, GpuCommandKind kind, out int code)
    {
        if (_gpuCommands.TryGetCode(kind, out byte found))
        {
            code = found;
            return true;
        }

        code = 0;
        Error(at, $"A tabela de comandos da GPU (gpu_commands.json) não tem o comando {kind.ToString().ToUpperInvariant()}.");
        return false;
    }

    /// <summary>
    /// Coordenadas (0 a 15) ou valores de 4 bits, cada um na sua porta. Todos os argumentos são calculados antes do primeiro OUT:
    /// um argumento que também usa a GPU (uma função que desenha, read_pixel) reescreve essas portas e apagaria as anteriores.
    /// </summary>
    private void GpuPorts(Expr[] args, int[] ports)
    {
        foreach (Expr e in args)
        {
            if (e is IntLit lit && lit.Value > 15)
            {
                Error(lit, $"A coordenada vai de 0 a 15; recebeu {lit.Value}.");
                return;
            }
        }

        int mark = _top;
        Op[] values = new Op[args.Length];
        for (int i = 0; i < args.Length; i++)
        {
            values[i] = GenReg(args[i]);
        }

        for (int i = 0; i < args.Length; i++)
        {
            Emit($"OUT {ports[i]}, {R(values[i].Reg)}");
        }

        _top = mark;
    }

    /// <summary>
    /// Texto no display de caracteres: limpa o buffer (CCB), põe cada caractere (CHR, ASCII em OUT 2:OUT 3) e puxa o buffer
    /// para o display (MBC). Número (print(x) ou printf("%d", x)): NMB, que vai direto ao display de número.
    /// </summary>
    private void GenPrint(CallExpr call)
    {
        if (call.Args.Count == 0)
        {
            Error(call, $"{call.Name}() espera um texto entre aspas ou um número.");
            return;
        }

        if (call.Args[0] is not StrLit s)
        {
            if (call.Name == "print" && call.Args.Count == 1)
            {
                GenNumber(call, call.Args[0]);
            }
            else
            {
                Error(call, $"{call.Name}() espera um texto entre aspas. Para mostrar um número use print(valor) ou number(valor).");
            }

            return;
        }

        string text = s.Value.TrimEnd('\n');
        if (call.Args.Count > 1)
        {
            if (call.Name == "printf" && call.Args.Count == 2 && text == "%d")
            {
                GenNumber(call, call.Args[1]);
            }
            else
            {
                Error(call, "O texto não aceita valores no meio. Só existe printf(\"%d\", x) para um número; para os dois, use print(\"texto\") e number(x): cada um tem o seu display.");
            }

            return;
        }

        if (call.Name == "printf" && text.Contains('%'))
        {
            Error(s, "printf só imprime texto fixo ou printf(\"%d\", x) para um número.");
            return;
        }

        if (text.Length > 16)
        {
            Error(s, $"O display de caracteres tem 16 posições, e o texto tem {text.Length}.");
            return;
        }

        foreach (char c in text)
        {
            if (c < 32 || c > 126)
            {
                Error(s, $"O display só mostra ASCII de 32 a 126; o caractere '{c}' não cabe.");
                return;
            }
        }

        if (!GpuCode(call, GpuCommandKind.Ccb, out int clearBuffer)
            || !GpuCode(call, GpuCommandKind.Chr, out int putChar)
            || !GpuCode(call, GpuCommandKind.Mbc, out int moveBuffer))
        {
            return;
        }

        int mark = _top;
        int command = AllocTemp(call);
        int value = AllocTemp(call);
        Emit($"LDI {R(command)}, {clearBuffer}");
        Emit($"OUT 6, {R(command)}");
        Emit($"LDI {R(command)}, {putChar}");
        int lastHigh = -1;
        int lastLow = -1;
        foreach (char c in text)
        {
            if (c >> 4 != lastHigh)
            {
                lastHigh = c >> 4;
                Emit($"LDI {R(value)}, {lastHigh}");
                Emit($"OUT 2, {R(value)}");
            }

            if ((c & 15) != lastLow)
            {
                lastLow = c & 15;
                Emit($"LDI {R(value)}, {lastLow}");
                Emit($"OUT 3, {R(value)}");
            }

            Emit($"OUT 6, {R(command)}");
        }

        Emit($"LDI {R(command)}, {moveBuffer}");
        Emit($"OUT 6, {R(command)}");
        _top = mark;
    }

    /// <summary>NMB: o número (OUT 2 = nibble alto, OUT 3 = nibble baixo) vai direto ao display de número, que não tem buffer.</summary>
    private void GenNumber(CallExpr call, Expr arg)
    {
        if (arg is not IntLit && HasCall(arg))
        {
            Error(arg, "Para mostrar um número, guarde o valor numa variável antes (a conta é feita duas vezes e uma chamada, como inp(), seria repetida).");
            return;
        }

        Expr high = arg is IntLit h ? new IntLit(h.Value >> 4).At<IntLit>(arg.Line, arg.Col)
            : new BinaryExpr(">>", arg, new IntLit(4).At<IntLit>(arg.Line, arg.Col)).At<BinaryExpr>(arg.Line, arg.Col);
        Expr low = arg is IntLit l ? new IntLit(l.Value & 15).At<IntLit>(arg.Line, arg.Col)
            : new BinaryExpr("&", arg, new IntLit(15).At<IntLit>(arg.Line, arg.Col)).At<BinaryExpr>(arg.Line, arg.Col);
        GpuPorts(new[] { high, low }, new[] { 2, 3 });
        GpuCommand(call, GpuCommandKind.Nmb);
    }

    private void RejectValue(CallExpr call, bool wantValue)
    {
        if (wantValue)
        {
            Error(call, $"'{call.Name}' não devolve valor.");
        }
    }

    private bool ConstArg(CallExpr call, int index, int min, int max, string what, out int value)
    {
        value = 0;
        if (index >= call.Args.Count)
        {
            Error(call, $"Falta o argumento ({what}) em {call.Name}().");
            return false;
        }

        if (call.Args[index] is not IntLit lit)
        {
            Error(call.Args[index], $"O {what} precisa ser um número constante (ele vem escrito na instrução).");
            return false;
        }

        if (lit.Value < min || lit.Value > max)
        {
            Error(lit, $"O {what} vai de {min} a {max}; recebeu {lit.Value}.");
            return false;
        }

        value = lit.Value;
        return true;
    }

    private Op? GenInline(FuncDecl f, List<Expr> args, Node at, int dest, bool wantValue)
    {
        if (_inlining.Contains(f))
        {
            Error(at, $"A função '{f.Name}' chama a si mesma: recursão não é suportada.");
            return Op.Imm(0);
        }

        if (wantValue && !f.ReturnsValue)
        {
            Error(at, $"A função '{f.Name}' não devolve valor.");
            return Op.Imm(0);
        }

        int mark = _top;
        int callerLine = _curLine;
        List<Op> values = new();
        for (int i = 0; i < args.Count; i++)
        {
            if (args[i] is NameRef { Var.IsArray: true } arrayArg)
            {
                Error(arrayArg, "Vetores não podem ser passados como argumento: use uma variável global.");
                return Op.Imm(0);
            }

            Op op = GenExpr(args[i]);
            bool laterCall = args.Skip(i + 1).Any(HasCall);
            if (!op.IsImm && !op.IsTemp && laterCall)
            {
                int t = AllocTemp(args[i]);
                Emit($"MOV {R(op.Reg)}, {R(t)}");
                op = Op.R(t, true);
            }

            values.Add(op);
        }

        for (int i = 0; i < f.ParamVars.Count && i < values.Count; i++)
        {
            Var p = f.ParamVars[i];
            if (p.Register >= 0)
            {
                if (values[i].IsImm)
                {
                    Emit($"LDI {R(p.Register)}, {values[i].Value}");
                }
                else if (values[i].Reg != p.Register)
                {
                    Emit($"MOV {R(values[i].Reg)}, {R(p.Register)}");
                }
            }
            else if (p.RamAddress >= 0)
            {
                StoreRam(p.RamAddress, values[i], at);
            }
        }

        _top = mark;

        int ret = -1;
        bool ownsReturn = false;
        if (f.ReturnsValue)
        {
            if (dest >= 0)
            {
                ret = dest;
            }
            else
            {
                ret = AllocTemp(at);
                ownsReturn = true;
            }
        }

        ReturnTarget target = new() { Reg = ret, Label = NewLabel() };
        _returns.Push(target);
        _inlining.Push(f);
        _loops.Push(null);
        int labelBefore = _lines.Count;
        GenBody(f.Body);
        _loops.Pop();
        _inlining.Pop();
        _returns.Pop();
        _curLine = callerLine; // o resto do comando que chamou continua sendo da linha de quem chamou

        // um "return" no fim do corpo não precisa pular para a linha seguinte
        if (target.Uses > 0 && _lines.Count > labelBefore && _lines[^1].Text == $"    JMP {target.Label}")
        {
            _lines.RemoveAt(_lines.Count - 1);
            target.Uses--;
        }

        if (target.Uses > 0)
        {
            Label(target.Label);
        }

        if (ret < 0)
        {
            _top = mark;
            return wantValue ? Op.Imm(0) : null;
        }

        if (!wantValue)
        {
            _top = mark;
            return null;
        }

        return Op.R(ret, ownsReturn);
    }
}
