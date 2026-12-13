using System.Collections.Generic;

namespace Wwpu.Compiler;

/// <summary>Subconjunto de Python: def, if/elif/else, while, for em range(), listas de tamanho fixo, operadores inteiros.</summary>
internal sealed class PyParser : ParserBase
{
    private int _hidden;

    private PyParser(List<Token> tokens, DiagnosticBag diag) : base(tokens, diag, python: true)
    {
    }

    public static ProgramNode Parse(string source, DiagnosticBag diag)
    {
        PyParser parser = new(Lexer.Tokenize(source, python: true), diag);
        ProgramNode program = new() { Language = SourceLanguage.Python };
        parser.ParseModule(program);
        return program;
    }

    private void ParseModule(ProgramNode program)
    {
        while (!AtEof)
        {
            if (Cur.Kind == Tk.Newline)
            {
                Next();
                continue;
            }

            if (Cur.Kind == Tk.Indent)
            {
                throw Err(Cur, "Recuo inesperado: a linha começa mais para dentro sem um 'if', 'while', 'for' ou 'def' antes.");
            }

            if (Cur.IsWord("def"))
            {
                program.Funcs.Add(ParseDef());
                continue;
            }

            ParseStatementInto(program.Entry);
        }
    }

    private FuncDecl ParseDef()
    {
        Token d = Next(); // def
        Token name = ExpectIdent("o nome da função");
        ExpectOp("(");
        FuncDecl func = new FuncDecl { Name = name.Text }.At<FuncDecl>(name.Line, name.Col);
        if (!Cur.IsOp(")"))
        {
            do
            {
                Token p = ExpectIdent("o nome do parâmetro");
                if (AcceptOp(":"))
                {
                    SkipAnnotation();
                }

                if (Cur.IsOp("="))
                {
                    throw Err(Cur, "Valores padrão de parâmetros não são suportados.");
                }

                func.Params.Add(p.Text);
            }
            while (AcceptOp(","));
        }

        ExpectOp(")");
        if (AcceptOp("->"))
        {
            SkipAnnotation();
        }

        ExpectOp(":", "depois do cabeçalho da função");
        func.Body = ParseSuite();
        func.ReturnsValue = ReturnsValue(func.Body);
        return func;
    }

    private void SkipAnnotation()
    {
        ExpectIdent("o tipo");
        if (AcceptOp("["))
        {
            int depth = 1;
            while (depth > 0 && !AtEof)
            {
                Token t = Next();
                depth += t.IsOp("[") ? 1 : t.IsOp("]") ? -1 : 0;
            }
        }
    }

    private static bool ReturnsValue(List<Stmt> body)
    {
        foreach (Stmt s in body)
        {
            switch (s)
            {
                case ReturnStmt { Value: not null }:
                    return true;
                case IfStmt i when ReturnsValue(i.Then) || (i.Else is not null && ReturnsValue(i.Else)):
                    return true;
                case WhileStmt w when ReturnsValue(w.Body):
                    return true;
                case ForStmt f when ReturnsValue(f.Body):
                    return true;
            }
        }

        return false;
    }

    /// <summary>Depois do ':' — um bloco recuado ou um comando na mesma linha.</summary>
    private List<Stmt> ParseSuite()
    {
        List<Stmt> body = new();
        if (Cur.Kind == Tk.Newline)
        {
            Next();
            if (Cur.Kind != Tk.Indent)
            {
                throw Err(Cur, "Esperava um bloco recuado depois dos dois-pontos.");
            }

            Next();
            while (Cur.Kind != Tk.Dedent && !AtEof)
            {
                if (Cur.Kind == Tk.Newline)
                {
                    Next();
                    continue;
                }

                ParseStatementInto(body);
            }

            if (Cur.Kind == Tk.Dedent)
            {
                Next();
            }

            return body;
        }

        ParseStatementInto(body);
        return body;
    }

    private void ParseStatementInto(List<Stmt> into)
    {
        Token t = Cur;
        if (t.Kind == Tk.Str)
        {
            // docstring ou texto solto: ignorado
            Next();
            EndOfSimple();
            return;
        }

        if (t.Kind == Tk.Ident)
        {
            switch (t.Text)
            {
                case "def":
                    throw Err(t, "Funções dentro de funções não são suportadas: defina-a no nível do módulo.");
                case "if":
                    into.Add(ParseIf());
                    return;
                case "while":
                {
                    Next();
                    Expr cond = ParseExpr();
                    ExpectOp(":", "depois da condição do while");
                    into.Add(new WhileStmt { Cond = cond, Body = ParseSuite() }.At<WhileStmt>(t.Line, t.Col));
                    return;
                }

                case "for":
                    into.Add(ParseFor());
                    return;
                case "break":
                    Next();
                    EndOfSimple();
                    into.Add(new BreakStmt().At<BreakStmt>(t.Line, t.Col));
                    return;
                case "continue":
                    Next();
                    EndOfSimple();
                    into.Add(new ContinueStmt().At<ContinueStmt>(t.Line, t.Col));
                    return;
                case "pass":
                    Next();
                    EndOfSimple();
                    return;
                case "return":
                {
                    Next();
                    Expr? value = Cur.Kind is Tk.Newline or Tk.Eof ? null : ParseExpr();
                    EndOfSimple();
                    into.Add(new ReturnStmt { Value = value }.At<ReturnStmt>(t.Line, t.Col));
                    return;
                }

                case "global":
                {
                    Next();
                    GlobalStmt g = new GlobalStmt().At<GlobalStmt>(t.Line, t.Col);
                    do
                    {
                        g.Names.Add(ExpectIdent("o nome da variável").Text);
                    }
                    while (AcceptOp(","));
                    EndOfSimple();
                    into.Add(g);
                    return;
                }

                case "import":
                case "from":
                    throw Err(t, "'import' não é suportado: as funções in/out/halt já existem sem importar.");
                case "elif":
                case "else":
                    throw Err(t, $"'{t.Text}' sem um 'if' antes.");
                case "try": case "with": case "class": case "lambda": case "del": case "assert": case "raise": case "yield": case "nonlocal":
                    throw Err(t, $"'{t.Text}' não é suportado.");
            }
        }

        into.Add(ParseSimple());
    }

    private void EndOfSimple()
    {
        if (Cur.Kind == Tk.Newline)
        {
            Next();
            return;
        }

        if (Cur.Kind is Tk.Eof or Tk.Dedent)
        {
            return;
        }

        throw Err(Cur, $"Esperava o fim da linha, mas achei {Cur}.");
    }

    private IfStmt ParseIf()
    {
        Token t = Next(); // if / elif
        Expr cond = ParseExpr();
        ExpectOp(":", "depois da condição");
        IfStmt stmt = new IfStmt { Cond = cond, Then = ParseSuite() }.At<IfStmt>(t.Line, t.Col);
        while (Cur.Kind == Tk.Newline)
        {
            // linhas em branco entre o corpo e o else já foram consumidas pelo lexer; isto é só garantia
            break;
        }

        if (Cur.IsWord("elif"))
        {
            stmt.Else = new List<Stmt> { ParseIf() };
        }
        else if (Cur.IsWord("else"))
        {
            Next();
            ExpectOp(":", "depois do else");
            stmt.Else = ParseSuite();
        }

        return stmt;
    }

    private ForStmt ParseFor()
    {
        Token t = Next(); // for
        Token var = ExpectIdent("a variável do for");
        if (!AcceptWord("in"))
        {
            throw Err(Cur, "Esperava 'in' depois da variável do for.");
        }

        Token fn = Cur;
        if (!(fn.IsWord("range") && PeekTok().IsOp("(")))
        {
            throw Err(fn, "O for só aceita 'range(...)': for i in range(10):");
        }

        Next();
        Next();
        List<Expr> args = new();
        if (!Cur.IsOp(")"))
        {
            do
            {
                args.Add(ParseExpr());
            }
            while (AcceptOp(","));
        }

        ExpectOp(")");
        ExpectOp(":", "depois do range(...)");
        if (args.Count is < 1 or > 3)
        {
            throw Err(fn, "range() aceita 1 a 3 argumentos: range(fim), range(início, fim), range(início, fim, passo).");
        }

        Expr start = args.Count >= 2 ? args[0] : new IntLit(0).At<IntLit>(fn.Line, fn.Col);
        Expr stop = args.Count >= 2 ? args[1] : args[0];
        int step = 1;
        if (args.Count == 3)
        {
            step = ConstStep(args[2], fn);
        }

        ForStmt loop = new ForStmt().At<ForStmt>(t.Line, t.Col);
        Expr stopRef;
        if (stop is IntLit)
        {
            stopRef = stop;
            loop.Init.Add(AssignTo(var.Text, start, var, t));
        }
        else
        {
            // Python avalia início e fim antes de dar o primeiro valor à variável (range(i) com i = 3 roda 0, 1, 2)
            Expr startValue = start;
            if (start is not IntLit)
            {
                string hiddenStart = $"$start{_hidden++}";
                loop.Init.Add(AssignTo(hiddenStart, start, var, t));
                startValue = new NameRef(hiddenStart).At<NameRef>(fn.Line, fn.Col);
            }

            string hidden = $"$stop{_hidden++}";
            loop.Init.Add(AssignTo(hidden, stop, var, t));
            stopRef = new NameRef(hidden).At<NameRef>(fn.Line, fn.Col);
            loop.Init.Add(AssignTo(var.Text, startValue, var, t));
        }

        Expr counter = new NameRef(var.Text).At<NameRef>(var.Line, var.Col);
        loop.Cond = new BinaryExpr(step > 0 ? "<" : ">", counter, stopRef).At<BinaryExpr>(t.Line, t.Col);
        int magnitude = System.Math.Abs(step);
        AssignStmt advance = new AssignStmt
        {
            Target = new NameRef(var.Text).At<NameRef>(var.Line, var.Col),
            Op = step > 0 ? "+" : "-",
            Value = new IntLit(magnitude).At<IntLit>(t.Line, t.Col)
        }.At<AssignStmt>(t.Line, t.Col);
        if (magnitude == 1)
        {
            // com passo 1 o contador nunca estoura 8 bits: i < fim <= 255
            loop.Step = advance;
        }
        else
        {
            // com passo maior o contador poderia dar a volta em 255: sai do laço quando falta menos que um passo para o fim
            Expr remaining = step > 0
                ? new BinaryExpr("-", CloneStop(stopRef), new NameRef(var.Text).At<NameRef>(var.Line, var.Col)).At<BinaryExpr>(t.Line, t.Col)
                : new BinaryExpr("-", new NameRef(var.Text).At<NameRef>(var.Line, var.Col), CloneStop(stopRef)).At<BinaryExpr>(t.Line, t.Col);
            loop.Step = new IfStmt
            {
                Cond = new BinaryExpr("<=", remaining, new IntLit(magnitude).At<IntLit>(t.Line, t.Col)).At<BinaryExpr>(t.Line, t.Col),
                Then = new List<Stmt> { new BreakStmt().At<BreakStmt>(t.Line, t.Col) },
                Else = new List<Stmt> { advance }
            }.At<IfStmt>(t.Line, t.Col);
        }

        loop.Body = ParseSuite();
        return loop;
    }

    private static AssignStmt AssignTo(string name, Expr value, Token at, Token stmt) =>
        new AssignStmt { Target = new NameRef(name).At<NameRef>(at.Line, at.Col), Value = value }.At<AssignStmt>(stmt.Line, stmt.Col);

    private static Expr CloneStop(Expr stop) => stop switch
    {
        IntLit lit => new IntLit(lit.Value).At<IntLit>(lit.Line, lit.Col),
        NameRef n => new NameRef(n.Name).At<NameRef>(n.Line, n.Col),
        _ => stop
    };

    private static int ConstStep(Expr e, Token where)
    {
        if (e is IntLit lit && lit.Value != 0)
        {
            return lit.Value;
        }

        if (e is UnaryExpr { Op: "-", Operand: IntLit neg } && neg.Value != 0)
        {
            return -neg.Value;
        }

        throw Err(where, "O passo do range() precisa ser um número constante diferente de zero.");
    }

    private Stmt ParseSimple()
    {
        Token t = Cur;

        // anotação de tipo: x: int = 3
        if (t.Kind == Tk.Ident && PeekTok().IsOp(":") && PeekTok(2).Kind == Tk.Ident)
        {
            Next();
            Next();
            SkipAnnotation();
            if (!Cur.IsOp("="))
            {
                EndOfSimple();
                return new ExprStmt { E = new IntLit(0).At<IntLit>(t.Line, t.Col) }.At<ExprStmt>(t.Line, t.Col); // só declaração
            }

            return ParseAssignmentAfterTarget(new NameRef(t.Text).At<NameRef>(t.Line, t.Col), t);
        }

        Expr e = ParseExpr();
        Token op = Cur;
        if (op.Kind == Tk.Op && IsAssignOp(op.Text))
        {
            if (e is not (NameRef or IndexRef))
            {
                throw Err(op, "O lado esquerdo de uma atribuição precisa ser uma variável ou um elemento de lista.");
            }

            return ParseAssignmentAfterTarget(e, t);
        }

        if (op.IsOp(","))
        {
            throw Err(op, "Atribuição de várias variáveis de uma vez não é suportada: escreva uma por linha.");
        }

        if (e is not CallExpr)
        {
            Diag.Warning(t.Line, t.Col, "Expressão sem efeito: o valor é descartado.");
        }

        EndOfSimple();
        return new ExprStmt { E = e }.At<ExprStmt>(t.Line, t.Col);
    }

    private Stmt ParseAssignmentAfterTarget(Expr target, Token start)
    {
        Token op = Next();
        if (op.Text == "/=")
        {
            throw Err(op, "Use '//=' para divisão inteira.");
        }

        string? binary = op.Text == "=" ? null : op.Text == "//=" ? "/" : op.Text[..^1];

        // lista: x = [a, b, c]  ou  x = [v] * N
        if (binary is null && Cur.IsOp("[") && target is NameRef nameTarget)
        {
            Token open = Next();
            List<Expr> items = new();
            DeclStmt decl = new DeclStmt { Name = nameTarget.Name, ArraySize = 0, ArrayInit = items }.At<DeclStmt>(start.Line, start.Col);
            if (!Cur.IsOp("]"))
            {
                do
                {
                    if (Cur.IsOp("]"))
                    {
                        break;
                    }

                    items.Add(ParseExpr());
                }
                while (AcceptOp(","));
            }

            ExpectOp("]");
            if (AcceptOp("*"))
            {
                if (items.Count != 1)
                {
                    throw Err(open, "[x] * N precisa de exatamente um elemento antes do '*'.");
                }

                decl.SizeExpr = ParseExpr();
                decl.FillWithFirst = true;
            }
            else
            {
                decl.SizeExpr = new IntLit(items.Count).At<IntLit>(open.Line, open.Col);
            }

            EndOfSimple();
            return decl;
        }

        Expr value = ParseExpr();
        EndOfSimple();
        return new AssignStmt { Target = target, Op = binary, Value = value }.At<AssignStmt>(op.Line, op.Col);
    }

    private static bool IsAssignOp(string op) =>
        op is "=" or "+=" or "-=" or "*=" or "/=" or "//=" or "%=" or "&=" or "|=" or "^=" or "<<=" or ">>=";
}
