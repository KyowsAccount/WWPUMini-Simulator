using System.Collections.Generic;

namespace Wwpu.Compiler;

/// <summary>Linguagem do código-fonte aceito pelo compilador.</summary>
public enum SourceLanguage
{
    Assembly,
    C,
    Python
}

/// <summary>Variável (escalar ou vetor de u8). Os campos de alocação são preenchidos pelo gerador de código.</summary>
public sealed class Var
{
    public Var(string name, FuncDecl? owner, int line)
    {
        Name = name;
        Owner = owner;
        Line = line;
    }

    public string Name { get; }

    /// <summary>Função dona (null = global).</summary>
    public FuncDecl? Owner { get; }

    public int Line { get; }

    /// <summary>Tamanho do vetor, ou null para escalar.</summary>
    public int? ArraySize { get; set; }

    public bool IsParam { get; set; }

    /// <summary>Declarada com const ou #define: não pode receber atribuição.</summary>
    public bool ReadOnly { get; set; }

    /// <summary>Quando não-nulo, a variável é uma constante de compilação (0..255).</summary>
    public int? ConstValue { get; set; }

    /// <summary>Quantas vezes é atribuída (declaração com valor conta).</summary>
    public int Assignments { get; set; }

    /// <summary>Peso de uso (acessos × 10^profundidade de laço): decide quem vai para registrador.</summary>
    public double Weight { get; set; }

    public bool IsArray => ArraySize.HasValue;

    // ---- alocação (gerador) ----
    public int Register { get; set; } = -1;

    public int RamAddress { get; set; } = -1;

    public override string ToString() => Owner is null ? Name : $"{Owner.Name}.{Name}";
}

public abstract class Node
{
    public int Line { get; set; }

    public int Col { get; set; }

    public T At<T>(int line, int col) where T : Node
    {
        Line = line;
        Col = col;
        return (T)this;
    }
}

// ---------------- Expressões ----------------
public abstract class Expr : Node
{
}

public sealed class IntLit : Expr
{
    public IntLit(int value) { Value = value; }

    public int Value { get; }
}

/// <summary>Texto entre aspas: só existe como primeiro argumento de print, puts e printf (vai para o display de caracteres).</summary>
public sealed class StrLit : Expr
{
    public StrLit(string value) { Value = value; }

    public string Value { get; }
}

public sealed class NameRef : Expr
{
    public NameRef(string name) { Name = name; }

    public string Name { get; }

    public Var? Var { get; set; }
}

public sealed class IndexRef : Expr
{
    public IndexRef(string name, Expr index) { Name = name; Index = index; }

    public string Name { get; }

    public Expr Index { get; set; }

    public Var? Var { get; set; }
}

/// <summary>Operadores: "-", "~", "!".</summary>
public sealed class UnaryExpr : Expr
{
    public UnaryExpr(string op, Expr operand) { Op = op; Operand = operand; }

    public string Op { get; }

    public Expr Operand { get; set; }
}

/// <summary>Operadores: + - * / % &amp; | ^ &lt;&lt; &gt;&gt; == != &lt; &lt;= &gt; &gt;= &amp;&amp; ||.</summary>
public sealed class BinaryExpr : Expr
{
    public BinaryExpr(string op, Expr left, Expr right) { Op = op; Left = left; Right = right; }

    public string Op { get; }

    public Expr Left { get; set; }

    public Expr Right { get; set; }
}

public sealed class CondExpr : Expr
{
    public CondExpr(Expr cond, Expr then, Expr otherwise) { Cond = cond; Then = then; Else = otherwise; }

    public Expr Cond { get; set; }

    public Expr Then { get; set; }

    public Expr Else { get; set; }
}

public sealed class CallExpr : Expr
{
    public CallExpr(string name, List<Expr> args) { Name = name; Args = args; }

    public string Name { get; }

    public List<Expr> Args { get; }

    public FuncDecl? Func { get; set; }
}

// ---------------- Comandos ----------------
public abstract class Stmt : Node
{
}

public sealed class DeclStmt : Stmt
{
    public string Name { get; set; } = "";

    public int? ArraySize { get; set; }

    /// <summary>Expressão do tamanho do vetor (resolvida para ArraySize).</summary>
    public Expr? SizeExpr { get; set; }

    /// <summary>Python: [x] * N preenche o vetor inteiro com x.</summary>
    public bool FillWithFirst { get; set; }

    /// <summary>Vetor declarado com [] e lista inicial: o tamanho vem da lista.</summary>
    public bool SizeFromInit { get; set; }

    public Expr? Init { get; set; }

    public List<Expr>? ArrayInit { get; set; }

    public bool IsConst { get; set; }

    public Var? Var { get; set; }
}

public sealed class AssignStmt : Stmt
{
    /// <summary>NameRef ou IndexRef.</summary>
    public Expr Target { get; set; } = null!;

    /// <summary>null para "=", ou o operador de "op=" (ex.: "+").</summary>
    public string? Op { get; set; }

    public Expr Value { get; set; } = null!;
}

public sealed class ExprStmt : Stmt
{
    public Expr E { get; set; } = null!;
}

public sealed class IfStmt : Stmt
{
    public Expr Cond { get; set; } = null!;

    public List<Stmt> Then { get; set; } = new();

    public List<Stmt>? Else { get; set; }
}

public sealed class WhileStmt : Stmt
{
    public Expr Cond { get; set; } = null!;

    public List<Stmt> Body { get; set; } = new();

    public bool DoWhile { get; set; }
}

public sealed class ForStmt : Stmt
{
    public List<Stmt> Init { get; set; } = new();

    public Expr? Cond { get; set; }

    public Stmt? Step { get; set; }

    public List<Stmt> Body { get; set; } = new();
}

/// <summary>Bloco { ... } de C: cria um escopo de nomes.</summary>
public sealed class BlockStmt : Stmt
{
    public List<Stmt> Body { get; set; } = new();
}

public sealed class BreakStmt : Stmt
{
}

public sealed class ContinueStmt : Stmt
{
}

public sealed class ReturnStmt : Stmt
{
    public Expr? Value { get; set; }
}

/// <summary>Python: "global x, y" dentro de uma função.</summary>
public sealed class GlobalStmt : Stmt
{
    public List<string> Names { get; set; } = new();
}

public sealed class FuncDecl : Node
{
    public string Name { get; set; } = "";

    public List<string> Params { get; set; } = new();

    public List<Stmt> Body { get; set; } = new();

    /// <summary>Declarada com tipo de retorno diferente de void (C); em Python vale para qualquer def.</summary>
    public bool ReturnsValue { get; set; }

    public List<Var> ParamVars { get; } = new();

    public bool Called { get; set; }
}

public sealed class ProgramNode
{
    public SourceLanguage Language { get; init; }

    /// <summary>Declarações globais (C) em ordem.</summary>
    public List<DeclStmt> Globals { get; } = new();

    public List<FuncDecl> Funcs { get; } = new();

    /// <summary>O programa pode ligar o SafeMode (cfg do modo 6 ou com modo não constante): somas não são dobradas.</summary>
    public bool UsesSafeMode { get; set; }

    /// <summary>Comandos de nível de módulo (Python), em ordem. Em C fica vazio: a entrada é main().</summary>
    public List<Stmt> Entry { get; } = new();
}
