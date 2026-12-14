using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Wwpu.Compiler;
using Wwpu.Core;
using Xunit;
using static Wwpu.Tests.CompilerHarness;

namespace Wwpu.Tests;

/// <summary>
/// Teste diferencial de programas inteiros: atribuições, if/else, laços com break/continue e uma função expandida
/// no ponto da chamada. O mesmo programa aleatório roda num interpretador em C# e, compilado de C e de Python, na CPU.
/// </summary>
public sealed class CompilerProgramDifferentialTests
{
    private const string Names = "abcdefpq";

    private abstract record E
    {
        public abstract int Eval(int[] env);

        public abstract string C();

        public abstract string Py();
    }

    private sealed record Lit(int V) : E
    {
        public override int Eval(int[] env) => V;

        public override string C() => V.ToString();

        public override string Py() => V.ToString();
    }

    private sealed record V(int I) : E
    {
        public override int Eval(int[] env) => env[I];

        public override string C() => Names[I].ToString();

        public override string Py() => C();
    }

    private sealed record Not(E X) : E
    {
        public override int Eval(int[] env) => X.Eval(env) == 0 ? 1 : 0;

        public override string C() => $"(!{X.C()})";

        public override string Py() => $"(not {X.Py()})";
    }

    private sealed record B(string Op, E L, E R) : E
    {
        public override int Eval(int[] env)
        {
            int a = L.Eval(env);
            if (Op == "&&")
            {
                return a != 0 && R.Eval(env) != 0 ? 1 : 0;
            }

            if (Op == "||")
            {
                return a != 0 || R.Eval(env) != 0 ? 1 : 0;
            }

            int b = R.Eval(env);
            return ConstMathFor(Op, a, b);
        }

        public override string C() => $"({L.C()} {Op} {R.C()})";

        public override string Py() => Op switch
        {
            "&&" => $"({L.Py()} and {R.Py()})",
            "||" => $"({L.Py()} or {R.Py()})",
            "/" => $"({L.Py()} // {R.Py()})",
            _ => $"({L.Py()} {Op} {R.Py()})"
        };
    }

    private sealed record Call(E A, E B2) : E
    {
        public static E Body = new Lit(0);

        public override int Eval(int[] env)
        {
            int[] inner = new int[8];
            inner[6] = A.Eval(env);
            inner[7] = B2.Eval(env);
            return Body.Eval(inner);
        }

        public override string C() => $"fn({A.C()}, {B2.C()})";

        public override string Py() => $"fn({A.Py()}, {B2.Py()})";
    }

    private static int ConstMathFor(string op, int a, int b) => op switch
    {
        "+" => (a + b) & 0xFF,
        "-" => (a - b) & 0xFF,
        "*" => (a * b) & 0xFF,
        "&" => a & b,
        "|" => a | b,
        "^" => a ^ b,
        "==" => a == b ? 1 : 0,
        "!=" => a != b ? 1 : 0,
        "<" => a < b ? 1 : 0,
        "<=" => a <= b ? 1 : 0,
        ">" => a > b ? 1 : 0,
        ">=" => a >= b ? 1 : 0,
        "/" => b == 0 ? 255 : a / b,
        "%" => b == 0 ? a : a % b,
        _ => throw new InvalidOperationException(op)
    };

    private static readonly string[] Ops = { "+", "-", "*", "&", "|", "^", "==", "!=", "<", "<=", ">", ">=", "&&", "||", "/", "%" };

    private static E GenExpr(Random rng, int depth, int[] vars, bool allowCall)
    {
        if (depth == 0 || rng.Next(4) == 0)
        {
            return rng.Next(3) == 0 ? new Lit(rng.Next(256)) : new V(vars[rng.Next(vars.Length)]);
        }

        int pick = rng.Next(12);
        if (pick == 0)
        {
            return new Not(GenExpr(rng, depth - 1, vars, allowCall));
        }

        if (pick == 1 && allowCall)
        {
            return new Call(GenExpr(rng, depth - 1, vars, false), GenExpr(rng, depth - 1, vars, false));
        }

        return new B(Ops[rng.Next(Ops.Length)], GenExpr(rng, depth - 1, vars, allowCall), GenExpr(rng, depth - 1, vars, allowCall));
    }

    private abstract record S;

    private sealed record Assign(int Var, E Value) : S;

    private sealed record If(E Cond, List<S> Then, List<S> Else) : S;

    private sealed record Repeat(int Count, int Counter, List<S> Body) : S;

    private sealed record Break : S;

    private sealed record Continue : S;

    private static readonly int[] MainVars = { 0, 1, 2, 3, 4, 5 };

    private static List<S> GenBlock(Random rng, int depth, int counters, bool inLoop)
    {
        List<S> block = new();
        int n = rng.Next(1, 4);
        for (int i = 0; i < n; i++)
        {
            int pick = rng.Next(10);
            if (pick < 5 || depth == 0)
            {
                block.Add(new Assign(rng.Next(6), GenExpr(rng, 2, MainVars, allowCall: true)));
            }
            else if (pick < 7)
            {
                block.Add(new If(GenExpr(rng, 2, MainVars, true), GenBlock(rng, depth - 1, counters, inLoop),
                    rng.Next(2) == 0 ? new List<S>() : GenBlock(rng, depth - 1, counters, inLoop)));
            }
            else if (pick < 9 && counters < 2)
            {
                block.Add(new Repeat(rng.Next(1, 5), counters, GenBlock(rng, depth - 1, counters + 1, inLoop: true)));
            }
            else if (inLoop)
            {
                block.Add(new If(GenExpr(rng, 1, MainVars, false), new List<S> { rng.Next(2) == 0 ? new Break() : new Continue() }, new List<S>()));
            }
        }

        return block;
    }

    private enum Flow { Normal, Break, Continue }

    private static Flow Exec(List<S> block, int[] env)
    {
        foreach (S s in block)
        {
            switch (s)
            {
                case Assign a:
                    env[a.Var] = a.Value.Eval(env);
                    break;
                case If i:
                {
                    Flow f = Exec(i.Cond.Eval(env) != 0 ? i.Then : i.Else, env);
                    if (f != Flow.Normal)
                    {
                        return f;
                    }

                    break;
                }

                case Repeat r:
                    for (int k = 0; k < r.Count; k++)
                    {
                        Flow f = Exec(r.Body, env);
                        if (f == Flow.Break)
                        {
                            break;
                        }
                    }

                    break;
                case Break:
                    return Flow.Break;
                case Continue:
                    return Flow.Continue;
            }
        }

        return Flow.Normal;
    }

    private static void PrintC(List<S> block, StringBuilder sb, int indent)
    {
        string pad = new(' ', indent * 4);
        foreach (S s in block)
        {
            switch (s)
            {
                case Assign a:
                    sb.Append(pad).Append(Names[a.Var]).Append(" = ").Append(a.Value.C()).Append(";\n");
                    break;
                case If i:
                    sb.Append(pad).Append("if (").Append(i.Cond.C()).Append(") {\n");
                    PrintC(i.Then, sb, indent + 1);
                    if (i.Else.Count > 0)
                    {
                        sb.Append(pad).Append("} else {\n");
                        PrintC(i.Else, sb, indent + 1);
                    }

                    sb.Append(pad).Append("}\n");
                    break;
                case Repeat r:
                    sb.Append(pad).Append($"for (k{r.Counter} = 0; k{r.Counter} < {r.Count}; k{r.Counter}++) {{\n");
                    PrintC(r.Body, sb, indent + 1);
                    sb.Append(pad).Append("}\n");
                    break;
                case Break:
                    sb.Append(pad).Append("break;\n");
                    break;
                case Continue:
                    sb.Append(pad).Append("continue;\n");
                    break;
            }
        }
    }

    private static void PrintPy(List<S> block, StringBuilder sb, int indent)
    {
        string pad = new(' ', indent * 4);
        if (block.Count == 0)
        {
            sb.Append(pad).Append("pass\n");
            return;
        }

        foreach (S s in block)
        {
            switch (s)
            {
                case Assign a:
                    sb.Append(pad).Append(Names[a.Var]).Append(" = ").Append(a.Value.Py()).Append('\n');
                    break;
                case If i:
                    sb.Append(pad).Append("if ").Append(i.Cond.Py()).Append(":\n");
                    PrintPy(i.Then, sb, indent + 1);
                    if (i.Else.Count > 0)
                    {
                        sb.Append(pad).Append("else:\n");
                        PrintPy(i.Else, sb, indent + 1);
                    }

                    break;
                case Repeat r:
                    sb.Append(pad).Append($"for k{r.Counter} in range({r.Count}):\n");
                    PrintPy(r.Body, sb, indent + 1);
                    break;
                case Break:
                    sb.Append(pad).Append("break\n");
                    break;
                case Continue:
                    sb.Append(pad).Append("continue\n");
                    break;
            }
        }
    }

    public static IEnumerable<object[]> Seeds() => Enumerable.Range(11, 30).Select(seed => new object[] { seed });

    [Theory]
    [MemberData(nameof(Seeds))]
    public void RandomPrograms_MatchTheInterpreter_InCAndPython(int seed)
    {
        Random rng = new(seed);
        int compiled = 0;
        for (int n = 0; n < 25; n++)
        {
            Call.Body = GenExpr(rng, 2, new[] { 6, 7 }, allowCall: false);
            List<S> body = GenBlock(rng, 2, 0, inLoop: false);

            StringBuilder c = new();
            c.Append($"u8 fn(u8 p, u8 q) {{ return {Call.Body.C()}; }}\n");
            c.Append("void main() {\n    u8 a = inp(1); u8 b = inp(2); u8 c = inp(3); u8 d = inp(4); u8 e = inp(5); u8 f = 7;\n    u8 k0; u8 k1;\n");
            PrintC(body, c, 1);
            c.Append("    out(1, a); out(1, b); out(1, c); out(1, d); out(1, e); out(1, f);\n}\n");

            StringBuilder py = new();
            py.Append($"def fn(p, q):\n    return {Call.Body.Py()}\n");
            py.Append("a = inp(1)\nb = inp(2)\nc = inp(3)\nd = inp(4)\ne = inp(5)\nf = 7\n");
            PrintPy(body, py, 0);
            py.Append("out(1, a)\nout(1, b)\nout(1, c)\nout(1, d)\nout(1, e)\nout(1, f)\n");

            BuildOutput probe = ProgramBuilder.Build(c.ToString(), SourceLanguage.C, CpuVariant.Normal);
            if (!probe.Assembly.Success && probe.Assembly.Errors.Any(x =>
                    x.Message.Contains("complexa demais") || x.Message.Contains("Divisão por zero") || x.Message.Contains("256 palavras")
                    || x.Message.Contains("fora do intervalo")))
            {
                continue; // grande demais para a máquina (256 instruções) ou divisor constante zero: o erro é o esperado
            }

            compiled++;
            int[][] inputs = { new[] { 1, 2, 3, 4, 5 }, new[] { 200, 100, 7, 0, 255 }, new[] { 0, 0, 0, 0, 0 } };
            foreach (int[] input in inputs)
            {
                int[] env = new int[8];
                Array.Copy(input, env, 5);
                env[5] = 7;
                Exec(body, env);
                int[] expected = env.Take(6).ToArray();

                Dictionary<int, byte> ports = new();
                for (int p = 0; p < 5; p++)
                {
                    ports[p + 1] = (byte)input[p];
                }

                Outcome oc = Run(c.ToString(), SourceLanguage.C, inputs: ports);
                Assert.True(expected.SequenceEqual(oc.Out1),
                    $"C, entradas {string.Join(",", input)}: esperado {string.Join(",", expected)}, veio {string.Join(",", oc.Out1)}\n{c}\n{oc.Assembly}");
                Outcome op = Run(py.ToString(), SourceLanguage.Python, inputs: ports);
                Assert.True(expected.SequenceEqual(op.Out1),
                    $"Python, entradas {string.Join(",", input)}: esperado {string.Join(",", expected)}, veio {string.Join(",", op.Out1)}\n{py}\n{op.Assembly}");
            }
        }

        Assert.True(compiled >= 12, $"poucos programas compilaram ({compiled}/25)");
    }
}
