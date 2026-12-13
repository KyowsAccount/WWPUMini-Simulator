using System.Collections.Generic;

namespace Wwpu.Compiler;

/// <summary>Subconjunto de C: tipos de 8 bits, globais, funções, if/while/do/for, vetores, #define.</summary>
internal sealed class CParser : ParserBase
{
    private static readonly HashSet<string> TypeWords = new()
    {
        "unsigned", "signed", "char", "short", "int", "long", "u8", "uint8_t", "int8_t", "byte", "bool", "_Bool",
        "void", "const", "static", "volatile", "register", "inline", "extern", "float", "double",
        "uint16_t", "int16_t", "uint32_t", "int32_t", "size_t"
    };

    private static readonly HashSet<string> Unsupported = new()
    {
        "long", "float", "double", "uint16_t", "int16_t", "uint32_t", "int32_t", "size_t"
    };

    private bool _warnedWide;

    private CParser(List<Token> tokens, DiagnosticBag diag) : base(tokens, diag, python: false)
    {
    }

    public static ProgramNode Parse(string source, DiagnosticBag diag)
    {
        CParser parser = new(Lexer.Tokenize(source, python: false), diag);
        ProgramNode program = new() { Language = SourceLanguage.C };
        parser.ParseProgram(program);
        return program;
    }

    private void ParseProgram(ProgramNode program)
    {
        while (!AtEof)
        {
            if (Cur.Kind == Tk.Directive)
            {
                ParseDirective(program);
                continue;
            }

            if (AcceptOp(";"))
            {
                continue;
            }

            Token start = Cur;
            TypeInfo? type = ParseTypeSpec();
            if (type is null)
            {
                throw Err(start, $"Esperava uma declaração (um tipo como u8, depois o nome), mas achei {start}.");
            }

            Token name = ExpectIdent("o nome da função ou variável");
            if (Cur.IsOp("("))
            {
                FuncDecl? func = ParseFunction(type.Value, name);
                if (func is not null)
                {
                    program.Funcs.Add(func);
                }

                continue;
            }

            foreach (DeclStmt decl in ParseDeclarators(type.Value, name))
            {
                program.Globals.Add(decl);
            }
        }
    }

    private void ParseDirective(ProgramNode program)
    {
        Token d = Next();
        string text = d.Text;
        if (text.StartsWith("include") || text.StartsWith("pragma"))
        {
            return;
        }

        if (!text.StartsWith("define"))
        {
            throw Err(d, $"Diretiva '#{text.Split(' ')[0]}' não é suportada (só #include e #define simples).");
        }

        string rest = text.Substring("define".Length).Trim();
        int nameEnd = 0;
        while (nameEnd < rest.Length && (char.IsAsciiLetterOrDigit(rest[nameEnd]) || rest[nameEnd] == '_'))
        {
            nameEnd++;
        }

        if (nameEnd == 0)
        {
            throw Err(d, "#define sem nome.");
        }

        string name = rest[..nameEnd];
        if (nameEnd < rest.Length && rest[nameEnd] == '(')
        {
            throw Err(d, "#define com parâmetros (macro de função) não é suportado.");
        }

        string value = rest[nameEnd..].Trim();
        Expr init;
        if (value.Length == 0)
        {
            init = new IntLit(1).At<IntLit>(d.Line, d.Col);
        }
        else
        {
            List<Token> toks = Lexer.Tokenize(value, python: false);
            for (int i = 0; i < toks.Count; i++)
            {
                // a posição dos tokens do #define aponta para a linha da diretiva
                toks[i] = toks[i] with { Line = d.Line, Col = d.Col };
            }

            CParser sub = new(toks, Diag);
            init = sub.ParseExpr();
            if (!sub.AtEof)
            {
                throw Err(d, "O valor do #define precisa ser uma única expressão.");
            }
        }

        program.Globals.Add(new DeclStmt { Name = name, Init = init, IsConst = true }.At<DeclStmt>(d.Line, d.Col));
    }

    private readonly record struct TypeInfo(bool IsVoid, bool IsConst);

    private TypeInfo? ParseTypeSpec()
    {
        bool any = false;
        bool isVoid = false;
        bool isConst = false;
        bool wide = false;
        bool signed = false;
        bool hasChar = false;
        Token first = Cur;
        while (Cur.Kind == Tk.Ident && TypeWords.Contains(Cur.Text))
        {
            Token t = Next();
            any = true;
            if (Unsupported.Contains(t.Text))
            {
                throw Err(t, $"O tipo '{t.Text}' não é suportado: a WWPU Mini só tem inteiros de 8 bits (use u8).");
            }

            switch (t.Text)
            {
                case "void": isVoid = true; break;
                case "const": isConst = true; break;
                case "int": case "short": wide = true; break;
                case "signed": case "int8_t": signed = true; break;
                case "char": case "u8": case "uint8_t": case "byte": hasChar = true; break;
            }
        }

        if (!any)
        {
            return null;
        }

        if (Cur.IsOp("*"))
        {
            throw Err(Cur, "Ponteiros não são suportados.");
        }

        if (!_warnedWide && !isVoid && wide && !hasChar)
        {
            _warnedWide = true;
            Diag.Warning(first.Line, first.Col, "'int' tem só 8 bits aqui (valores de 0 a 255, sem sinal): 200 + 100 dá 44 e i >= 0 é sempre verdadeiro.");
        }
        else if (!_warnedWide && !isVoid && signed)
        {
            _warnedWide = true;
            Diag.Warning(first.Line, first.Col, "Tipos com sinal não existem: os valores são sempre de 0 a 255 (u8).");
        }

        return new TypeInfo(isVoid, isConst);
    }

    private bool AtTypeStart() => Cur.Kind == Tk.Ident && TypeWords.Contains(Cur.Text);

    private FuncDecl? ParseFunction(TypeInfo type, Token name)
    {
        ExpectOp("(");
        FuncDecl func = new() { Name = name.Text, ReturnsValue = !type.IsVoid };
        func.At<FuncDecl>(name.Line, name.Col);
        if (Cur.IsWord("void") && PeekTok().IsOp(")"))
        {
            Next();
        }
        else if (!Cur.IsOp(")"))
        {
            do
            {
                Token ps = Cur;
                TypeInfo? pt = ParseTypeSpec();
                if (pt is null || pt.Value.IsVoid)
                {
                    throw Err(ps, "Esperava o tipo do parâmetro (ex.: u8 x).");
                }

                Token pn = ExpectIdent("o nome do parâmetro");
                if (Cur.IsOp("["))
                {
                    throw Err(Cur, "Vetores como parâmetro não são suportados: use uma variável global.");
                }

                func.Params.Add(pn.Text);
            }
            while (AcceptOp(","));
        }

        ExpectOp(")");
        if (AcceptOp(";"))
        {
            return null; // protótipo
        }

        func.Body = ParseBlockBody();
        return func;
    }

    private List<DeclStmt> ParseDeclarators(TypeInfo type, Token firstName)
    {
        List<DeclStmt> decls = new();
        Token name = firstName;
        while (true)
        {
            DeclStmt decl = new DeclStmt { Name = name.Text, IsConst = type.IsConst }.At<DeclStmt>(name.Line, name.Col);
            if (AcceptOp("["))
            {
                if (Cur.IsOp("]"))
                {
                    decl.SizeFromInit = true;
                }
                else
                {
                    decl.SizeExpr = ParseExpr();
                }

                ExpectOp("]");
                decl.ArraySize = 0; // marca "é vetor"; o tamanho real vem do resolvedor
                if (Cur.IsOp("["))
                {
                    throw Err(Cur, "Vetores de mais de uma dimensão não são suportados.");
                }
            }

            if (AcceptOp("="))
            {
                if (decl.ArraySize.HasValue)
                {
                    ExpectOp("{", "para a lista inicial do vetor");
                    decl.ArrayInit = new List<Expr>();
                    if (!Cur.IsOp("}"))
                    {
                        do
                        {
                            if (Cur.IsOp("}"))
                            {
                                break;
                            }

                            decl.ArrayInit.Add(ParseExpr());
                        }
                        while (AcceptOp(","));
                    }

                    ExpectOp("}");
                }
                else
                {
                    decl.Init = ParseExpr();
                }
            }
            else if (decl.SizeFromInit)
            {
                throw Err(Cur, "Vetor sem tamanho precisa de uma lista inicial: u8 v[] = {1, 2, 3};");
            }

            decls.Add(decl);
            if (AcceptOp(","))
            {
                name = ExpectIdent("o nome da variável");
                continue;
            }

            ExpectOp(";", "no fim da declaração");
            return decls;
        }
    }

    private List<Stmt> ParseBlockBody()
    {
        ExpectOp("{");
        List<Stmt> body = new();
        while (!Cur.IsOp("}"))
        {
            if (AtEof)
            {
                throw Err(Cur, "Faltou fechar o bloco com '}'.");
            }

            ParseStatementInto(body);
        }

        ExpectOp("}");
        return body;
    }

    /// <summary>Corpo de if/while/for: um bloco { } ou um único comando.</summary>
    private List<Stmt> ParseBody()
    {
        if (Cur.IsOp("{"))
        {
            return ParseBlockBody();
        }

        List<Stmt> single = new();
        ParseStatementInto(single);
        return single;
    }

    private void ParseStatementInto(List<Stmt> into)
    {
        Token t = Cur;
        if (t.IsOp("{"))
        {
            BlockStmt block = new BlockStmt { Body = ParseBlockBody() }.At<BlockStmt>(t.Line, t.Col);
            into.Add(block);
            return;
        }

        if (AcceptOp(";"))
        {
            return;
        }

        if (t.Kind == Tk.Directive)
        {
            throw Err(t, "Diretivas (#define, #include) só podem ficar fora das funções.");
        }

        if (t.Kind == Tk.Ident)
        {
            switch (t.Text)
            {
                case "if":
                    into.Add(ParseIf());
                    return;
                case "while":
                {
                    Next();
                    ExpectOp("(");
                    Expr cond = ParseExpr();
                    ExpectOp(")");
                    into.Add(new WhileStmt { Cond = cond, Body = ParseBody() }.At<WhileStmt>(t.Line, t.Col));
                    return;
                }

                case "do":
                {
                    Next();
                    List<Stmt> body = ParseBody();
                    if (!AcceptWord("while"))
                    {
                        throw Err(Cur, "Esperava 'while' depois do corpo do do.");
                    }

                    ExpectOp("(");
                    Expr cond = ParseExpr();
                    ExpectOp(")");
                    ExpectOp(";");
                    into.Add(new WhileStmt { Cond = cond, Body = body, DoWhile = true }.At<WhileStmt>(t.Line, t.Col));
                    return;
                }

                case "for":
                    into.Add(ParseFor());
                    return;
                case "break":
                    Next();
                    ExpectOp(";");
                    into.Add(new BreakStmt().At<BreakStmt>(t.Line, t.Col));
                    return;
                case "continue":
                    Next();
                    ExpectOp(";");
                    into.Add(new ContinueStmt().At<ContinueStmt>(t.Line, t.Col));
                    return;
                case "return":
                {
                    Next();
                    Expr? value = Cur.IsOp(";") ? null : ParseExpr();
                    ExpectOp(";");
                    into.Add(new ReturnStmt { Value = value }.At<ReturnStmt>(t.Line, t.Col));
                    return;
                }

                case "switch":
                case "goto":
                    throw Err(t, $"'{t.Text}' não é suportado (use if/else).");
            }

            if (AtTypeStart())
            {
                TypeInfo? type = ParseTypeSpec();
                Token name = ExpectIdent("o nome da variável");
                foreach (DeclStmt d in ParseDeclarators(type!.Value, name))
                {
                    into.Add(d);
                }

                return;
            }
        }

        into.Add(ParseSimple(needSemicolon: true));
    }

    private IfStmt ParseIf()
    {
        Token t = Next(); // if
        ExpectOp("(");
        Expr cond = ParseExpr();
        ExpectOp(")");
        IfStmt stmt = new IfStmt { Cond = cond, Then = ParseBody() }.At<IfStmt>(t.Line, t.Col);
        if (AcceptWord("else"))
        {
            if (Cur.IsWord("if"))
            {
                stmt.Else = new List<Stmt> { ParseIf() };
            }
            else
            {
                stmt.Else = ParseBody();
            }
        }

        return stmt;
    }

    private ForStmt ParseFor()
    {
        Token t = Next(); // for
        ExpectOp("(");
        ForStmt stmt = new ForStmt().At<ForStmt>(t.Line, t.Col);
        if (!Cur.IsOp(";"))
        {
            if (AtTypeStart())
            {
                TypeInfo? type = ParseTypeSpec();
                Token name = ExpectIdent("o nome da variável");
                foreach (DeclStmt d in ParseDeclarators(type!.Value, name))
                {
                    stmt.Init.Add(d); // consome o ';'
                }
            }
            else
            {
                stmt.Init.Add(ParseSimple(needSemicolon: true));
            }
        }
        else
        {
            Next();
        }

        if (!Cur.IsOp(";"))
        {
            stmt.Cond = ParseExpr();
        }

        ExpectOp(";");
        if (!Cur.IsOp(")"))
        {
            stmt.Step = ParseSimple(needSemicolon: false);
        }

        ExpectOp(")");
        stmt.Body = ParseBody();
        return stmt;
    }

    /// <summary>Atribuição, i++ / i--, ou chamada de função como comando.</summary>
    private Stmt ParseSimple(bool needSemicolon)
    {
        Token t = Cur;
        Stmt result;
        if (t.IsOp("++") || t.IsOp("--"))
        {
            Next();
            Expr target = ParseLvalue();
            result = new AssignStmt { Target = target, Op = t.Text == "++" ? "+" : "-", Value = new IntLit(1).At<IntLit>(t.Line, t.Col) }
                .At<AssignStmt>(t.Line, t.Col);
        }
        else
        {
            Expr e = ParseExpr();
            Token op = Cur;
            if (op.Kind == Tk.Op && IsAssignOp(op.Text))
            {
                if (e is not (NameRef or IndexRef))
                {
                    throw Err(op, "O lado esquerdo de uma atribuição precisa ser uma variável ou um elemento de vetor.");
                }

                Next();
                Expr value = ParseExpr();
                string? binary = op.Text == "=" ? null : op.Text[..^1];
                result = new AssignStmt { Target = e, Op = binary, Value = value }.At<AssignStmt>(op.Line, op.Col);
            }
            else if (op.IsOp("++") || op.IsOp("--"))
            {
                if (e is not (NameRef or IndexRef))
                {
                    throw Err(op, $"'{op.Text}' precisa de uma variável.");
                }

                Next();
                result = new AssignStmt { Target = e, Op = op.Text == "++" ? "+" : "-", Value = new IntLit(1).At<IntLit>(op.Line, op.Col) }
                    .At<AssignStmt>(op.Line, op.Col);
            }
            else
            {
                if (e is not CallExpr)
                {
                    Diag.Warning(t.Line, t.Col, "Expressão sem efeito: o valor é descartado.");
                }

                result = new ExprStmt { E = e }.At<ExprStmt>(t.Line, t.Col);
            }
        }

        if (needSemicolon)
        {
            ExpectOp(";", "no fim do comando");
        }

        return result;
    }

    private Expr ParseLvalue()
    {
        Token n = ExpectIdent("uma variável");
        if (AcceptOp("["))
        {
            Expr index = ParseExpr();
            ExpectOp("]");
            return new IndexRef(n.Text, index).At<IndexRef>(n.Line, n.Col);
        }

        return new NameRef(n.Text).At<NameRef>(n.Line, n.Col);
    }

    private static bool IsAssignOp(string op) =>
        op is "=" or "+=" or "-=" or "*=" or "/=" or "%=" or "&=" or "|=" or "^=" or "<<=" or ">>=";
}
