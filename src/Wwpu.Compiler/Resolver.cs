using System;
using System.Collections.Generic;
using System.Linq;
using Wwpu.Core;

namespace Wwpu.Compiler;

/// <summary>
/// Liga nomes a variáveis e funções, descobre constantes, calcula tamanhos de vetor, rejeita recursão
/// e dobra expressões constantes (aritmética de 8 bits, como a máquina).
/// </summary>
internal sealed class Resolver
{
    public static readonly string[] Builtins = { "inp", "out", "halt", "cfg", "len" };

    /// <summary>Comandos da GPU como funções (só na variante GPU). Uma função do próprio programa com o mesmo nome tem prioridade.</summary>
    public static readonly string[] GpuBuiltins = { "print", "puts", "printf", "number", "pixel", "line", "show", "clear", "clear_buffer", "read_pixel" };

    private sealed class Scope
    {
        public Scope(Scope? parent) { Parent = parent; }

        public Scope? Parent { get; }

        public Dictionary<string, Var> Names { get; } = new();

        public Var? Find(string name)
        {
            for (Scope? s = this; s is not null; s = s.Parent)
            {
                if (s.Names.TryGetValue(name, out Var? v))
                {
                    return v;
                }
            }

            return null;
        }
    }

    private readonly ProgramNode _program;
    private readonly DiagnosticBag _diag;
    private readonly bool _python;
    private readonly Dictionary<string, FuncDecl> _funcs = new();
    private readonly Dictionary<FuncDecl, HashSet<FuncDecl>> _calls = new();
    private readonly List<(Var Var, Expr Init)> _constCandidates = new();
    private readonly List<(Var Var, DeclStmt Decl)> _arrays = new();
    private readonly Scope _root = new(null);
    private readonly Scope _globals;
    private Scope _scope;
    private FuncDecl? _current;
    private int _loopDepth;

    private int _ramSize = 128;

    private Resolver(ProgramNode program, DiagnosticBag diag)
    {
        _program = program;
        _diag = diag;
        _python = program.Language == SourceLanguage.Python;

        // Máscaras dos modos do CFG (ZeroReg = 1, FlagsLock = 2, ... SafeMode = 64, Bit7 = 128) valem em qualquer lugar,
        // mas ficam um escopo acima das globais: o programa pode declarar uma variável com o mesmo nome.
        for (int bit = 0; bit < CfgBits.Names.Length; bit++)
        {
            _root.Names[CfgBits.Names[bit]] = new Var(CfgBits.Names[bit], null, 0) { ConstValue = 1 << bit, ReadOnly = true, Assignments = 1 };
        }

        _globals = new Scope(_root);
        _scope = _globals;
    }

    public List<Var> AllVars { get; } = new();

    /// <summary>Função de entrada em C (main); null em Python.</summary>
    public FuncDecl? Main { get; private set; }

    public static Resolver Run(ProgramNode program, DiagnosticBag diag, int ramSize = 128)
    {
        Resolver r = new(program, diag) { _ramSize = ramSize };
        r.Resolve();
        return r;
    }

    private void Resolve()
    {
        RegisterFunctions();
        if (_python)
        {
            DeclarePythonGlobals();
        }
        else
        {
            foreach (DeclStmt d in _program.Globals)
            {
                BindDecl(d);
            }
        }

        foreach (FuncDecl f in _program.Funcs)
        {
            BindFunction(f);
        }

        if (_python)
        {
            _scope = _globals;
            _current = null;
            BindList(_program.Entry);
        }
        else
        {
            if (!_funcs.TryGetValue("main", out FuncDecl? main))
            {
                _diag.Error(1, 1, "Faltou a função main(): é por ela que o programa começa.");
            }
            else
            {
                Main = main;
                if (main.Params.Count > 0)
                {
                    _diag.Error(main.Line, main.Col, "main() não pode ter parâmetros.");
                }
            }
        }

        if (_diag.HasErrors)
        {
            return;
        }

        CheckRecursion();
        DiscoverConstants();
        ComputeArraySizes();
        if (_diag.HasErrors)
        {
            return;
        }

        FoldProgram();
    }

    // ---------------- declarações ----------------

    private void RegisterFunctions()
    {
        foreach (FuncDecl f in _program.Funcs)
        {
            if (Builtins.Contains(f.Name))
            {
                _diag.Error(f.Line, f.Col, $"'{f.Name}' já é uma função embutida da WWPU Mini; escolha outro nome.");
                continue;
            }

            if (!_funcs.TryAdd(f.Name, f))
            {
                _diag.Error(f.Line, f.Col, $"A função '{f.Name}' já foi definida.");
            }

            _calls[f] = new HashSet<FuncDecl>();
        }
    }

    private Var NewVar(string name, FuncDecl? owner, int line, bool array)
    {
        Var v = new(name, owner, line);
        if (array)
        {
            v.ArraySize = 0;
        }

        AllVars.Add(v);
        return v;
    }

    private void DeclareIn(Scope scope, Var v, int line, int col)
    {
        if (!scope.Names.TryAdd(v.Name, v))
        {
            _diag.Error(line, col, $"A variável '{v.Name}' já foi declarada neste bloco.");
        }
    }

    private void BindFunction(FuncDecl f)
    {
        _current = f;
        _scope = new Scope(_globals);
        _loopDepth = 0;
        foreach (string p in f.Params)
        {
            Var v = NewVar(p, f, f.Line, array: false);
            v.IsParam = true;
            v.Assignments = 2; // atribuída a cada chamada: nunca é constante
            f.ParamVars.Add(v);
            DeclareIn(_scope, v, f.Line, f.Col);
        }

        if (_python)
        {
            HashSet<string> globalNames = new();
            CollectGlobalDecls(f.Body, globalNames);
            foreach (string g in globalNames)
            {
                if (!_globals.Names.ContainsKey(g))
                {
                    _globals.Names[g] = NewVar(g, null, f.Line, array: false);
                }
            }

            Dictionary<string, (bool Array, int Line)> assigned = new();
            CollectAssigned(f.Body, assigned);
            foreach ((string name, (bool isArray, int line)) in assigned)
            {
                if (globalNames.Contains(name) || _scope.Names.ContainsKey(name))
                {
                    continue;
                }

                _scope.Names[name] = NewVar(name, f, line, isArray);
            }

            _globalDecls = globalNames;
        }

        BindList(f.Body);
        _current = null;
        _scope = _globals;
    }

    private HashSet<string> _globalDecls = new();

    private static void CollectGlobalDecls(List<Stmt> body, HashSet<string> into)
    {
        foreach (Stmt s in body)
        {
            switch (s)
            {
                case GlobalStmt g:
                    foreach (string n in g.Names)
                    {
                        into.Add(n);
                    }

                    break;
                case IfStmt i:
                    CollectGlobalDecls(i.Then, into);
                    if (i.Else is not null)
                    {
                        CollectGlobalDecls(i.Else, into);
                    }

                    break;
                case WhileStmt w:
                    CollectGlobalDecls(w.Body, into);
                    break;
                case ForStmt f:
                    CollectGlobalDecls(f.Body, into);
                    break;
            }
        }
    }

    private static void CollectAssigned(List<Stmt> body, Dictionary<string, (bool Array, int Line)> into)
    {
        foreach (Stmt s in body)
        {
            switch (s)
            {
                case AssignStmt { Target: NameRef n } a:
                    into.TryAdd(n.Name, (false, a.Line));
                    break;
                case DeclStmt d:
                    into[d.Name] = (d.ArraySize.HasValue, d.Line);
                    break;
                case IfStmt i:
                    CollectAssigned(i.Then, into);
                    if (i.Else is not null)
                    {
                        CollectAssigned(i.Else, into);
                    }

                    break;
                case WhileStmt w:
                    CollectAssigned(w.Body, into);
                    break;
                case ForStmt f:
                    CollectAssigned(f.Init, into);
                    if (f.Step is not null)
                    {
                        CollectAssigned(new List<Stmt> { f.Step }, into);
                    }

                    CollectAssigned(f.Body, into);
                    break;
            }
        }
    }

    private void DeclarePythonGlobals()
    {
        Dictionary<string, (bool Array, int Line)> assigned = new();
        CollectAssigned(_program.Entry, assigned);
        foreach ((string name, (bool isArray, int line)) in assigned)
        {
            _globals.Names[name] = NewVar(name, null, line, isArray);
        }

        // "global x" em qualquer função cria x mesmo que o módulo nunca o atribua (e vale para funções definidas antes)
        foreach (FuncDecl f in _program.Funcs)
        {
            HashSet<string> declared = new();
            CollectGlobalDecls(f.Body, declared);
            Dictionary<string, (bool Array, int Line)> inFunction = new();
            CollectAssigned(f.Body, inFunction);
            foreach (string name in declared)
            {
                if (!_globals.Names.ContainsKey(name))
                {
                    bool isArray = inFunction.TryGetValue(name, out (bool Array, int Line) info) && info.Array;
                    _globals.Names[name] = NewVar(name, null, f.Line, isArray);
                }
            }
        }
    }

    // ---------------- ligação de nomes ----------------

    private void BindList(List<Stmt> list)
    {
        foreach (Stmt s in list)
        {
            BindStmt(s);
        }
    }

    private void BindDecl(DeclStmt d)
    {
        if (_python)
        {
            // em Python o nome já foi criado na coleta de atribuições
            d.Var = _scope.Find(d.Name) ?? _globals.Find(d.Name);
            if (d.Var is null)
            {
                return;
            }
        }
        else
        {
            if (Builtins.Contains(d.Name) || _funcs.ContainsKey(d.Name))
            {
                _diag.Error(d.Line, d.Col, $"O nome '{d.Name}' já é de uma função.");
            }

            d.Var = NewVar(d.Name, _current, d.Line, d.ArraySize.HasValue);
            d.Var.ReadOnly = d.IsConst;
            DeclareIn(_scope, d.Var, d.Line, d.Col);
        }

        if (d.SizeExpr is not null)
        {
            d.SizeExpr = BindExpr(d.SizeExpr);
        }

        if (d.Init is not null)
        {
            d.Init = BindExpr(d.Init);
            d.Var!.Assignments++;
            AddWeight(d.Var);
            if (!_python && d.Var.Assignments == 1)
            {
                _constCandidates.Add((d.Var, d.Init));
            }
        }

        if (d.ArrayInit is not null)
        {
            for (int i = 0; i < d.ArrayInit.Count; i++)
            {
                d.ArrayInit[i] = BindExpr(d.ArrayInit[i]);
            }

            d.Var!.Assignments++;
        }

        if (d.ArraySize.HasValue)
        {
            _arrays.Add((d.Var!, d));
        }
    }

    private void AddWeight(Var v) => v.Weight += Math.Pow(10, Math.Min(_loopDepth, 3));

    private void BindStmt(Stmt s)
    {
        switch (s)
        {
            case DeclStmt d:
                BindDecl(d);
                break;
            case BlockStmt b:
            {
                Scope saved = _scope;
                _scope = new Scope(saved);
                BindList(b.Body);
                _scope = saved;
                break;
            }

            case AssignStmt a:
                BindAssign(a);
                break;
            case ExprStmt e:
                e.E = BindExpr(e.E);
                break;
            case IfStmt i:
                i.Cond = BindExpr(i.Cond);
                BindScoped(i.Then);
                if (i.Else is not null)
                {
                    BindScoped(i.Else);
                }

                break;
            case WhileStmt w:
                _loopDepth++;
                w.Cond = BindExpr(w.Cond);
                BindScoped(w.Body);
                _loopDepth--;
                break;
            case ForStmt f:
            {
                Scope saved = _scope;
                _scope = new Scope(saved); // a variável declarada no for vale só dentro dele
                BindList(f.Init);
                _loopDepth++;
                if (f.Cond is not null)
                {
                    f.Cond = BindExpr(f.Cond);
                }

                if (f.Step is not null)
                {
                    BindStmt(f.Step);
                }

                BindScoped(f.Body);
                _loopDepth--;
                _scope = saved;
                break;
            }

            case ReturnStmt r:
                BindReturn(r);
                break;
        }
    }

    private void BindScoped(List<Stmt> body)
    {
        Scope saved = _scope;
        _scope = _python ? saved : new Scope(saved);
        BindList(body);
        _scope = saved;
    }

    private void BindReturn(ReturnStmt r)
    {
        if (r.Value is not null)
        {
            r.Value = BindExpr(r.Value);
        }

        if (_current is null)
        {
            if (r.Value is not null)
            {
                _diag.Error(r.Line, r.Col, "O programa principal não devolve valor: use 'return;'.");
            }

            return;
        }

        if (r.Value is not null && !_current.ReturnsValue)
        {
            _diag.Error(r.Line, r.Col, $"A função '{_current.Name}' é void e não pode devolver um valor.");
        }
        else if (r.Value is null && _current.ReturnsValue && !_python)
        {
            _diag.Error(r.Line, r.Col, $"A função '{_current.Name}' precisa devolver um valor (return valor;).");
        }
    }

    private void BindAssign(AssignStmt a)
    {
        a.Value = BindExpr(a.Value);
        switch (a.Target)
        {
            case NameRef n:
            {
                Var? v = LookupVar(n.Name, n.Line, n.Col);
                n.Var = v;
                if (v is not null)
                {
                    if (v.IsArray)
                    {
                        _diag.Error(n.Line, n.Col, $"'{n.Name}' é um vetor: atribua a um elemento ({n.Name}[i] = ...).");
                    }

                    if (v.ReadOnly)
                    {
                        _diag.Error(n.Line, n.Col, $"'{n.Name}' é constante (const/#define) e não pode receber outro valor.");
                    }

                    v.Assignments++;
                    AddWeight(v);
                    if (_python && a.Op is null && !v.IsParam && IsDirectChild(a))
                    {
                        _constCandidates.Add((v, a.Value));
                    }
                }

                break;
            }

            case IndexRef ix:
            {
                ix.Index = BindExpr(ix.Index);
                Var? v = LookupVar(ix.Name, ix.Line, ix.Col);
                ix.Var = v;
                if (v is not null)
                {
                    if (!v.IsArray)
                    {
                        _diag.Error(ix.Line, ix.Col, $"'{ix.Name}' não é um vetor.");
                    }

                    if (v.ReadOnly)
                    {
                        _diag.Error(ix.Line, ix.Col, $"'{ix.Name}' é constante (const) e não pode ser alterado.");
                    }

                    AddWeight(v);
                }

                break;
            }
        }
    }

    /// <summary>Atribuição direta no nível do módulo (Python) ou no topo do corpo de uma função.</summary>
    private bool IsDirectChild(AssignStmt a) =>
        (_current is null ? _program.Entry : _current.Body).Contains(a);

    private Var? LookupVar(string name, int line, int col)
    {
        Var? v;
        if (_python && _current is not null && _globalDecls.Contains(name))
        {
            v = _globals.Find(name);
        }
        else
        {
            v = _scope.Find(name);
        }

        if (v is null)
        {
            _diag.Error(line, col, $"A variável '{name}' não foi declarada.{SuggestVar(name)}");
        }

        return v;
    }

    private string SuggestVar(string name)
    {
        string? best = null;
        int bestDistance = name.Length <= 4 ? 1 : 2;
        for (Scope? s = _scope; s is not null; s = s.Parent)
        {
            foreach (string candidate in s.Names.Keys)
            {
                int d = EditDistance(name.ToLowerInvariant(), candidate.ToLowerInvariant());
                if (d <= bestDistance && d > 0)
                {
                    bestDistance = d;
                    best = candidate;
                }
            }
        }

        return best is null ? "" : $" Quis dizer '{best}'?";
    }

    internal static int EditDistance(string a, string b)
    {
        int[,] d = new int[a.Length + 1, b.Length + 1];
        for (int i = 0; i <= a.Length; i++)
        {
            d[i, 0] = i;
        }

        for (int j = 0; j <= b.Length; j++)
        {
            d[0, j] = j;
        }

        for (int i = 1; i <= a.Length; i++)
        {
            for (int j = 1; j <= b.Length; j++)
            {
                int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + cost);
            }
        }

        return d[a.Length, b.Length];
    }

    private Expr BindExpr(Expr e)
    {
        switch (e)
        {
            case IntLit lit:
                if (lit.Value > 255)
                {
                    _diag.Error(lit.Line, lit.Col, $"O valor {(lit.Value >= 1_000_000 ? "grande demais" : lit.Value.ToString())} não cabe em 8 bits (0 a 255).");
                }

                return lit;
            case NameRef n:
            {
                Var? v = LookupVar(n.Name, n.Line, n.Col);
                n.Var = v;
                if (v is not null)
                {
                    AddWeight(v);
                }

                return n;
            }

            case IndexRef ix:
            {
                ix.Index = BindExpr(ix.Index);
                ix.Var = LookupVar(ix.Name, ix.Line, ix.Col);
                if (ix.Var is not null)
                {
                    if (!ix.Var.IsArray)
                    {
                        _diag.Error(ix.Line, ix.Col, $"'{ix.Name}' não é um vetor.");
                    }

                    AddWeight(ix.Var);
                }

                return ix;
            }

            case UnaryExpr u:
                u.Operand = BindExpr(u.Operand);
                return u;
            case BinaryExpr b:
                b.Left = BindExpr(b.Left);
                b.Right = BindExpr(b.Right);
                return b;
            case CondExpr c:
                c.Cond = BindExpr(c.Cond);
                c.Then = BindExpr(c.Then);
                c.Else = BindExpr(c.Else);
                return c;
            case CallExpr call:
                return BindCall(call);
            default:
                return e;
        }
    }

    private Expr BindCall(CallExpr call)
    {
        if (call.Name == "len")
        {
            if (call.Args.Count != 1 || call.Args[0] is not NameRef arr)
            {
                _diag.Error(call.Line, call.Col, "len() espera o nome de uma lista: len(dados).");
                return call;
            }

            Var? v = LookupVar(arr.Name, arr.Line, arr.Col);
            arr.Var = v;
            if (v is not null && !v.IsArray)
            {
                _diag.Error(arr.Line, arr.Col, $"'{arr.Name}' não é uma lista.");
            }

            return call;
        }

        for (int i = 0; i < call.Args.Count; i++)
        {
            call.Args[i] = BindExpr(call.Args[i]);
        }

        if (call.Name == "cfg")
        {
            // com o SafeMode possível, somas, * e << constantes não são dobradas (quem satura é a máquina);
            // se o valor ainda não é conhecido aqui, assume que pode ligá-lo
            int? mask = call.Args.Count == 1 ? ConstEval(call.Args[0], reportErrors: false) : null;
            if (mask is null || (mask.Value & (1 << (int)CfgMode.SafeMode)) != 0)
            {
                _program.UsesSafeMode = true;
            }
        }

        if (Builtins.Contains(call.Name))
        {
            return call;
        }

        if (!_funcs.TryGetValue(call.Name, out FuncDecl? f))
        {
            if (GpuBuiltins.Contains(call.Name))
            {
                return call;
            }

            string hint = "";
            string? best = Builtins.Concat(_funcs.Keys).OrderBy(n => EditDistance(call.Name, n)).FirstOrDefault();
            if (best is not null && EditDistance(call.Name, best) <= (call.Name.Length <= 4 ? 1 : 2))
            {
                hint = $" Quis dizer '{best}'?";
            }
            else if (_python && call.Name is "print" or "input")
            {
                hint = " Use out(porta, valor) para escrever e inp(porta) para ler.";
            }

            _diag.Error(call.Line, call.Col, $"A função '{call.Name}' não existe.{hint}");
            return call;
        }

        call.Func = f;
        f.Called = true;
        if (call.Args.Any(a => a is StrLit))
        {
            _diag.Error(call.Line, call.Col,
                $"A função '{f.Name}' do programa só recebe números (u8). O texto entre aspas só vale nas funções embutidas print, puts e printf, " +
                "que perdem para uma função sua com o mesmo nome: troque o nome da sua função para usar o texto.");
        }

        if (call.Args.Count != f.Params.Count)
        {
            _diag.Error(call.Line, call.Col, $"A função '{f.Name}' espera {f.Params.Count} argumento(s), mas recebeu {call.Args.Count}.");
        }

        if (_current is not null)
        {
            _calls[_current].Add(f);
        }

        return call;
    }

    // ---------------- recursão ----------------

    private void CheckRecursion()
    {
        Dictionary<FuncDecl, int> state = new(); // 1 = visitando, 2 = pronto
        void Visit(FuncDecl f)
        {
            state[f] = 1;
            foreach (FuncDecl callee in _calls[f])
            {
                if (state.TryGetValue(callee, out int st))
                {
                    if (st == 1)
                    {
                        _diag.Error(callee.Line, callee.Col,
                            $"A função '{callee.Name}' chama a si mesma (direta ou indiretamente): a WWPU não tem pilha, então recursão não é suportada. Use um laço.");
                    }
                }
                else
                {
                    Visit(callee);
                }
            }

            state[f] = 2;
        }

        foreach (FuncDecl f in _program.Funcs)
        {
            if (!state.ContainsKey(f))
            {
                Visit(f);
            }
        }
    }

    // ---------------- constantes ----------------

    private void DiscoverConstants()
    {
        bool changed = true;
        while (changed)
        {
            changed = false;
            foreach ((Var v, Expr init) in _constCandidates)
            {
                if (v.ConstValue.HasValue || v.IsArray || v.Assignments != 1)
                {
                    continue;
                }

                int? value = ConstEval(init, reportErrors: false);
                if (value.HasValue)
                {
                    v.ConstValue = value;
                    changed = true;
                }
            }
        }
    }

    private void ComputeArraySizes()
    {
        foreach ((Var v, DeclStmt d) in _arrays)
        {
            int? size = null;
            if (d.SizeFromInit)
            {
                size = d.ArrayInit?.Count ?? 0;
            }
            else if (d.SizeExpr is not null)
            {
                size = ConstEval(d.SizeExpr, reportErrors: true);
                if (size is null)
                {
                    _diag.Error(d.SizeExpr.Line, d.SizeExpr.Col, $"O tamanho do vetor '{d.Name}' precisa ser uma constante.");
                    continue;
                }
            }

            // RAM de 128 bytes: até 127 elementos (como sempre). RAM maior: até 255 (as constantes são de 8 bits) e o vetor cabe inteiro num banco.
            int maxSize = _ramSize <= 128 ? 127 : Math.Min(255, _ramSize);
            if (size is null || size < 1 || size > maxSize)
            {
                _diag.Error(d.Line, d.Col, _ramSize <= 128
                    ? $"O vetor '{d.Name}' precisa ter de 1 a 127 elementos (a RAM tem 128 bytes)."
                    : $"O vetor '{d.Name}' precisa ter de 1 a {maxSize} elementos (a RAM tem {_ramSize} bytes e um vetor cabe num banco de 256).");
                continue;
            }

            if (d.ArrayInit is not null && !d.FillWithFirst && d.ArrayInit.Count > size)
            {
                _diag.Error(d.Line, d.Col, $"O vetor '{d.Name}' tem {size} elemento(s), mas a lista inicial tem {d.ArrayInit.Count}.");
                continue;
            }

            if (v.ArraySize is > 0 && v.ArraySize != size)
            {
                _diag.Error(d.Line, d.Col, $"A lista '{d.Name}' é redefinida com outro tamanho ({v.ArraySize} e {size}).");
                continue;
            }

            v.ArraySize = size;
            d.ArraySize = size;
        }

        foreach (Var v in AllVars)
        {
            if (v.IsArray && v.ArraySize == 0)
            {
                _diag.Error(v.Line, 1, $"O vetor '{v.Name}' nunca recebeu tamanho.");
            }
        }
    }

    /// <summary>Valor de uma expressão constante em 8 bits (com a aritmética da máquina), ou null se não for constante.</summary>
    internal int? ConstEval(Expr e, bool reportErrors)
    {
        switch (e)
        {
            case IntLit lit:
                return lit.Value & 0xFF;
            case NameRef { Var.ConstValue: not null } n:
                return n.Var!.ConstValue;
            case UnaryExpr u:
            {
                int? x = ConstEval(u.Operand, reportErrors);
                if (x is null)
                {
                    return null;
                }

                return u.Op switch
                {
                    "-" => (-x.Value) & 0xFF,
                    "~" => (~x.Value) & 0xFF,
                    "!" => x.Value == 0 ? 1 : 0,
                    _ => null
                };
            }

            case BinaryExpr b:
            {
                int? l = ConstEval(b.Left, reportErrors);
                int? r = ConstEval(b.Right, reportErrors);
                if (l is null || r is null)
                {
                    // && e || com a esquerda decisiva não precisam da direita
                    if (b.Op == "&&" && l == 0)
                    {
                        return 0;
                    }

                    if (b.Op == "||" && l is > 0)
                    {
                        return 1;
                    }

                    return null;
                }

                if (b.Op is "+" or "*" or "<<" && _program.UsesSafeMode)
                {
                    return null; // com SafeMode ADD satura em 255 (e *, << usam ADD): só a máquina sabe o resultado
                }

                int? folded = ConstMath.Apply(b.Op, l.Value, r.Value);
                if (folded is null && reportErrors && b.Op is "/" or "%" && r.Value == 0)
                {
                    _diag.Error(b.Line, b.Col, "Divisão por zero numa expressão constante.");
                }

                return folded;
            }

            case CondExpr c:
            {
                int? cond = ConstEval(c.Cond, reportErrors);
                if (cond is null)
                {
                    return null;
                }

                return cond.Value != 0 ? ConstEval(c.Then, reportErrors) : ConstEval(c.Else, reportErrors);
            }

            case CallExpr { Name: "len" } call when call.Args.Count == 1 && call.Args[0] is NameRef { Var.ArraySize: > 0 } arr:
                return arr.Var!.ArraySize;
            default:
                return null;
        }
    }

    // ---------------- dobra de constantes ----------------

    private void FoldProgram()
    {
        foreach (DeclStmt d in _program.Globals)
        {
            FoldStmt(d);
        }

        foreach (FuncDecl f in _program.Funcs)
        {
            FoldList(f.Body);
        }

        FoldList(_program.Entry);
    }

    private void FoldList(List<Stmt> list)
    {
        foreach (Stmt s in list)
        {
            FoldStmt(s);
        }
    }

    private void FoldStmt(Stmt s)
    {
        switch (s)
        {
            case DeclStmt d:
                if (d.SizeExpr is not null)
                {
                    d.SizeExpr = Fold(d.SizeExpr);
                }

                if (d.Init is not null)
                {
                    d.Init = Fold(d.Init);
                }

                if (d.ArrayInit is not null)
                {
                    for (int i = 0; i < d.ArrayInit.Count; i++)
                    {
                        d.ArrayInit[i] = Fold(d.ArrayInit[i]);
                    }
                }

                break;
            case BlockStmt b:
                FoldList(b.Body);
                break;
            case AssignStmt a:
                a.Value = Fold(a.Value);
                if (a.Target is IndexRef ix)
                {
                    ix.Index = Fold(ix.Index);
                }

                break;
            case ExprStmt e:
                e.E = Fold(e.E);
                break;
            case IfStmt i:
                i.Cond = Fold(i.Cond);
                FoldList(i.Then);
                if (i.Else is not null)
                {
                    FoldList(i.Else);
                }

                break;
            case WhileStmt w:
                w.Cond = Fold(w.Cond);
                FoldList(w.Body);
                break;
            case ForStmt f:
                FoldList(f.Init);
                if (f.Cond is not null)
                {
                    f.Cond = Fold(f.Cond);
                }

                if (f.Step is not null)
                {
                    FoldStmt(f.Step);
                }

                FoldList(f.Body);
                break;
            case ReturnStmt r when r.Value is not null:
                r.Value = Fold(r.Value);
                break;
        }
    }

    private Expr Fold(Expr e)
    {
        switch (e)
        {
            case UnaryExpr u:
                u.Operand = Fold(u.Operand);
                break;
            case BinaryExpr b:
                b.Left = Fold(b.Left);
                b.Right = Fold(b.Right);
                break;
            case CondExpr c:
                c.Cond = Fold(c.Cond);
                c.Then = Fold(c.Then);
                c.Else = Fold(c.Else);
                if (c.Cond is IntLit cond)
                {
                    return cond.Value != 0 ? c.Then : c.Else;
                }

                break;
            case IndexRef ix:
                ix.Index = Fold(ix.Index);
                return ix;
            case CallExpr call:
                for (int i = 0; i < call.Args.Count; i++)
                {
                    if (call.Name != "len")
                    {
                        call.Args[i] = Fold(call.Args[i]);
                    }
                }

                break;
        }

        if (e is IntLit)
        {
            return e;
        }

        int? value = ConstEval(e, reportErrors: true);
        return value.HasValue ? new IntLit(value.Value).At<IntLit>(e.Line, e.Col) : e;
    }
}
