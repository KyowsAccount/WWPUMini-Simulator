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
/// Teste diferencial: expressões aleatórias de 8 bits são avaliadas direto em C# e também compiladas (em C e em Python)
/// e executadas na CPU simulada; os resultados precisam ser idênticos.
/// </summary>
public sealed class CompilerDifferentialTests
{
    private abstract record Node
    {
        public abstract int Eval(int[] v);

        public abstract string C();

        public abstract string Py();
    }

    private sealed record Lit(int Value) : Node
    {
        public override int Eval(int[] v) => Value;

        public override string C() => Value.ToString();

        public override string Py() => Value.ToString();
    }

    private sealed record Var(int Index) : Node
    {
        public override int Eval(int[] v) => v[Index];

        public override string C() => "abc"[Index].ToString();

        public override string Py() => C();
    }

    private sealed record Un(string Op, Node X) : Node
    {
        public override int Eval(int[] v)
        {
            int x = X.Eval(v);
            return Op switch { "-" => (-x) & 0xFF, "~" => (~x) & 0xFF, _ => x == 0 ? 1 : 0 };
        }

        public override string C() => $"({Op}{X.C()})";

        public override string Py() => Op == "!" ? $"(not {X.Py()})" : $"({Op}{X.Py()})";
    }

    private sealed record Bin(string Op, Node L, Node R) : Node
    {
        public override int Eval(int[] v)
        {
            int a = L.Eval(v);
            switch (Op)
            {
                case "&&": return a != 0 && R.Eval(v) != 0 ? 1 : 0;
                case "||": return a != 0 || R.Eval(v) != 0 ? 1 : 0;
            }

            int b = R.Eval(v);
            return Op switch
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
                _ => throw new InvalidOperationException(Op)
            };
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

    private sealed record Shift(string Op, Node X, int Amount) : Node
    {
        public override int Eval(int[] v) => Op == "<<" ? (X.Eval(v) << Amount) & 0xFF : X.Eval(v) >> Amount;

        public override string C() => $"({X.C()} {Op} {Amount})";

        public override string Py() => $"({X.Py()} {Op} {Amount})";
    }

    private sealed record Tern(Node C0, Node A, Node B) : Node
    {
        public override int Eval(int[] v) => C0.Eval(v) != 0 ? A.Eval(v) : B.Eval(v);

        public override string C() => $"({C0.C()} ? {A.C()} : {B.C()})";

        public override string Py() => $"({A.Py()} if {C0.Py()} else {B.Py()})";
    }

    private static readonly string[] BinOps =
    {
        "+", "-", "*", "&", "|", "^", "==", "!=", "<", "<=", ">", ">=", "&&", "||", "/", "%"
    };

    private static Node Gen(Random rng, int depth)
    {
        if (depth == 0 || rng.Next(5) == 0)
        {
            return rng.Next(3) == 0
                ? new Lit(rng.Next(4) == 0 ? new[] { 0, 1, 127, 128, 255 }[rng.Next(5)] : rng.Next(256))
                : new Var(rng.Next(3));
        }

        return rng.Next(10) switch
        {
            0 => new Un(new[] { "-", "~", "!" }[rng.Next(3)], Gen(rng, depth - 1)),
            1 => new Shift(rng.Next(2) == 0 ? "<<" : ">>", Gen(rng, depth - 1), rng.Next(0, 9)),
            2 => new Tern(Gen(rng, depth - 1), Gen(rng, depth - 1), Gen(rng, depth - 1)),
            _ => new Bin(BinOps[rng.Next(BinOps.Length)], Gen(rng, depth - 1), Gen(rng, depth - 1))
        };
    }

    private static readonly int[][] Inputs =
    {
        new[] { 0, 0, 0 }, new[] { 255, 255, 255 }, new[] { 200, 100, 7 }, new[] { 127, 128, 129 }, new[] { 1, 2, 3 }, new[] { 13, 0, 250 }
    };

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void RandomExpressions_MatchTheReference_InCAndPython(int seed)
    {
        Random rng = new(seed);
        int compiled = 0;
        for (int n = 0; n < 60; n++)
        {
            Node expr = Gen(rng, 3);
            string c = $"void main() {{ u8 a = inp(1); u8 b = inp(2); u8 c = inp(3); out(1, {expr.C()}); }}";
            string py = $"a = inp(1)\nb = inp(2)\nc = inp(3)\nout(1, {expr.Py()})\n";

            CompileResult cResult = Compile(c, SourceLanguage.C);
            if (!cResult.Success && cResult.Errors.Any(e => e.Message.Contains("complexa demais") || e.Message.Contains("Divisão por zero")))
            {
                continue; // profunda demais para 7 registradores ou divisor constante zero: o erro é o comportamento esperado
            }

            compiled++;
            foreach (int[] inputs in Inputs)
            {
                Dictionary<int, byte> ports = new() { [1] = (byte)inputs[0], [2] = (byte)inputs[1], [3] = (byte)inputs[2] };
                int expected = expr.Eval(inputs);
                Outcome oc = Run(c, SourceLanguage.C, inputs: ports);
                Assert.True(oc.Out1.Count == 1 && oc.Out1[0] == expected,
                    $"C: {expr.C()} com a,b,c={string.Join(",", inputs)}: esperado {expected}, veio {string.Join(",", oc.Out1)}\n{oc.Assembly}");
                Outcome op = Run(py, SourceLanguage.Python, inputs: ports);
                Assert.True(op.Out1.Count == 1 && op.Out1[0] == expected,
                    $"Python: {expr.Py()} com a,b,c={string.Join(",", inputs)}: esperado {expected}, veio {string.Join(",", op.Out1)}\n{op.Assembly}");
            }
        }

        Assert.True(compiled >= 30, $"poucas expressões compilaram ({compiled}/60)");
    }
}
