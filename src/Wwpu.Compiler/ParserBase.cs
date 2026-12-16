using System.Collections.Generic;

namespace Wwpu.Compiler;

/// <summary>Base dos dois analisadores: cursor de tokens e o parser de expressões (as tabelas mudam por dialeto).</summary>
internal abstract class ParserBase
{
    protected readonly List<Token> Tokens;
    protected readonly DiagnosticBag Diag;
    protected readonly bool Python;
    protected int Pos;

    protected ParserBase(List<Token> tokens, DiagnosticBag diag, bool python)
    {
        Tokens = tokens;
        Diag = diag;
        Python = python;
    }

    protected Token Cur => Tokens[Pos];

    protected Token PeekTok(int n = 1) => Tokens[System.Math.Min(Pos + n, Tokens.Count - 1)];

    protected bool AtEof => Cur.Kind == Tk.Eof;

    protected Token Next()
    {
        Token t = Tokens[Pos];
        if (Pos < Tokens.Count - 1)
        {
            Pos++;
        }

        return t;
    }

    protected bool AcceptOp(string op)
    {
        if (Cur.IsOp(op))
        {
            Next();
            return true;
        }

        return false;
    }

    protected bool AcceptWord(string word)
    {
        if (Cur.IsWord(word))
        {
            Next();
            return true;
        }

        return false;
    }

    protected Token ExpectOp(string op, string? context = null)
    {
        if (!Cur.IsOp(op))
        {
            throw Err(Cur, $"Esperava '{op}'{(context is null ? "" : " " + context)}, mas achei {Cur}.");
        }

        return Next();
    }

    protected Token ExpectIdent(string what)
    {
        if (Cur.Kind != Tk.Ident)
        {
            throw Err(Cur, $"Esperava {what}, mas achei {Cur}.");
        }

        return Next();
    }

    protected static CompileException Err(Token t, string message) => new(t.Line, t.Col, message);

    // ---------------- expressões ----------------

    // Níveis de precedência, do mais fraco ao mais forte.
    private int BinaryPrecedence(Token t, out string op)
    {
        op = t.Text;
        if (Python)
        {
            if (t.Kind == Tk.Ident)
            {
                switch (t.Text)
                {
                    case "or": op = "||"; return 1;
                    case "and": op = "&&"; return 2;
                    default: return -1;
                }
            }

            if (t.Kind != Tk.Op)
            {
                return -1;
            }

            switch (t.Text)
            {
                case "==": case "!=": case "<": case "<=": case ">": case ">=": return 4;
                case "|": return 5;
                case "^": return 6;
                case "&": return 7;
                case "<<": case ">>": return 8;
                case "+": case "-": return 9;
                case "*": case "%": return 10;
                case "//": op = "/"; return 10;
                case "/": return 10; // rejeitado adiante com mensagem própria
                case "**": return 11;
                default: return -1;
            }
        }

        if (t.Kind != Tk.Op)
        {
            return -1;
        }

        switch (t.Text)
        {
            case "||": return 1;
            case "&&": return 2;
            case "|": return 3;
            case "^": return 4;
            case "&": return 5;
            case "==": case "!=": return 6;
            case "<": case "<=": case ">": case ">=": return 7;
            case "<<": case ">>": return 8;
            case "+": case "-": return 9;
            case "*": case "/": case "%": return 10;
            default: return -1;
        }
    }

    private static bool IsComparison(string op) => op is "==" or "!=" or "<" or "<=" or ">" or ">=";

    /// <summary>Expressão completa (em C inclui "c ? a : b"; em Python "a if c else b").</summary>
    protected Expr ParseExpr()
    {
        Expr e = ParseBinary(1);
        if (!Python && Cur.IsOp("?"))
        {
            Token q = Next();
            Expr a = ParseExpr();
            ExpectOp(":", "do operador ?:");
            Expr b = ParseExpr();
            return new CondExpr(e, a, b).At<CondExpr>(q.Line, q.Col);
        }

        if (Python && Cur.IsWord("if"))
        {
            Token q = Next();
            Expr cond = ParseBinary(1);
            if (!AcceptWord("else"))
            {
                throw Err(Cur, "Esperava 'else' na expressão condicional (a if cond else b).");
            }

            Expr b = ParseExpr();
            return new CondExpr(cond, e, b).At<CondExpr>(q.Line, q.Col);
        }

        return e;
    }

    private Expr ParseBinary(int minPrec)
    {
        Expr left;
        if (Python && Cur.IsWord("not") && minPrec <= 3)
        {
            Token n = Next();
            left = new UnaryExpr("!", ParseBinary(4)).At<UnaryExpr>(n.Line, n.Col);
        }
        else
        {
            left = ParseUnary();
        }

        while (true)
        {
            Token optok = Cur;
            int prec = BinaryPrecedence(optok, out string op);
            if (prec < minPrec || prec < 0)
            {
                return left;
            }

            if (Python && optok.IsOp("/"))
            {
                throw Err(optok, "Use '//' para divisão inteira: a máquina só tem inteiros de 8 bits.");
            }

            if (Python && optok.IsOp("**"))
            {
                throw Err(optok, "O operador '**' não é suportado.");
            }

            Next();

            if (Python && prec == 4)
            {
                // comparação encadeada: a < b < c  =>  (a < b) and (b < c)
                Expr result = left;
                Expr prev = left;
                Expr right = ParseBinary(5);
                result = new BinaryExpr(op, prev, right).At<BinaryExpr>(optok.Line, optok.Col);
                prev = right;
                while (Cur.Kind == Tk.Op && BinaryPrecedence(Cur, out string op2) == 4)
                {
                    Token t2 = Next();
                    Expr next = ParseBinary(5);
                    if (HasCall(prev))
                    {
                        throw Err(t2, "Comparação encadeada com chamada de função no meio não é suportada: separe em duas comparações.");
                    }

                    result = new BinaryExpr("&&", result, new BinaryExpr(op2, prev, next).At<BinaryExpr>(t2.Line, t2.Col)).At<BinaryExpr>(t2.Line, t2.Col);
                    prev = next;
                }

                left = result;
                continue;
            }

            Expr rhs = ParseBinary(prec + 1);
            left = new BinaryExpr(op, left, rhs).At<BinaryExpr>(optok.Line, optok.Col);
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

    private Expr ParseUnary()
    {
        Token t = Cur;
        if (t.Kind == Tk.Op && (t.Text == "-" || t.Text == "~" || t.Text == "+" || (!Python && t.Text == "!")))
        {
            Next();
            Expr operand = ParseUnary();
            if (t.Text == "+")
            {
                return operand;
            }

            return new UnaryExpr(t.Text, operand).At<UnaryExpr>(t.Line, t.Col);
        }

        if (!Python && t.Kind == Tk.Op && (t.Text == "++" || t.Text == "--"))
        {
            throw Err(t, $"'{t.Text}' só é aceito como comando (i++;), não dentro de uma expressão.");
        }

        return ParsePrimary();
    }

    private Expr ParsePrimary()
    {
        Token t = Cur;
        switch (t.Kind)
        {
            case Tk.Number:
                Next();
                return new IntLit(t.Value).At<IntLit>(t.Line, t.Col);

            case Tk.Str:
                throw Err(t, "Texto entre aspas só é aceito em print(\"...\"), puts, printf, ord(\"x\") ou como comentário (docstring).");

            case Tk.Ident:
            {
                Next();
                if ((t.Text == "true" && !Python) || (t.Text == "True" && Python))
                {
                    return new IntLit(1).At<IntLit>(t.Line, t.Col);
                }

                if ((t.Text == "false" && !Python) || (t.Text == "False" && Python))
                {
                    return new IntLit(0).At<IntLit>(t.Line, t.Col);
                }

                if (Cur.IsOp("("))
                {
                    Next();
                    return ParseCall(t);
                }

                if (Cur.IsOp("["))
                {
                    Next();
                    Expr index = ParseExpr();
                    ExpectOp("]");
                    return new IndexRef(t.Text, index).At<IndexRef>(t.Line, t.Col);
                }

                return new NameRef(t.Text).At<NameRef>(t.Line, t.Col);
            }

            case Tk.Op when t.Text == "(":
            {
                Next();
                Expr inner = ParseExpr();
                ExpectOp(")");
                return inner;
            }

            default:
                throw Err(t, $"Esperava um valor ou expressão, mas achei {t}.");
        }
    }

    private Expr ParseCall(Token name)
    {
        // ord("a") é uma constante
        if (Python && name.Text == "ord" && Cur.Kind == Tk.Str)
        {
            Token s = Next();
            ExpectOp(")");
            if (s.Text.Length != 1)
            {
                throw Err(s, "ord() espera um texto de um caractere.");
            }

            return new IntLit(s.Text[0]).At<IntLit>(name.Line, name.Col);
        }

        // print("texto"), puts("texto"), printf("texto") e printf("%d", x): o texto vai para o display de caracteres da GPU
        if (Cur.Kind == Tk.Str && name.Text is "print" or "puts" or "printf")
        {
            Token s = Next();
            List<Expr> textArgs = new() { new StrLit(s.Text).At<StrLit>(s.Line, s.Col) };
            while (AcceptOp(","))
            {
                textArgs.Add(ParseExpr());
            }

            ExpectOp(")", "ao fechar a chamada");
            return new CallExpr(name.Text, textArgs).At<CallExpr>(name.Line, name.Col);
        }

        List<Expr> args = new();
        if (!Cur.IsOp(")"))
        {
            do
            {
                args.Add(ParseExpr());
            }
            while (AcceptOp(","));
        }

        ExpectOp(")", "ao fechar a chamada");
        return new CallExpr(name.Text, args).At<CallExpr>(name.Line, name.Col);
    }
}
