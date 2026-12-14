using System.Collections.Generic;
using System.Linq;
using Wwpu.Compiler;
using Wwpu.Core;
using Xunit;
using static Wwpu.Tests.CompilerHarness;

namespace Wwpu.Tests;

public sealed class CompilerBasicTests
{
    [Fact]
    public void C_CountsOneToFive()
    {
        Outcome o = Run("""
            void main() {
                u8 i;
                for (i = 1; i <= 5; i++) {
                    out(1, i);
                }
            }
            """, SourceLanguage.C);
        Assert.Equal(new[] { 1, 2, 3, 4, 5 }, o.Out1);
    }

    [Fact]
    public void Python_CountsOneToFive()
    {
        Outcome o = Run("""
            for i in range(1, 6):
                out(1, i)
            """, SourceLanguage.Python);
        Assert.Equal(new[] { 1, 2, 3, 4, 5 }, o.Out1);
    }

    [Fact]
    public void C_ArithmeticWrapsLikeTheMachine()
    {
        Outcome o = Run("""
            void main() {
                u8 a = inp(1);
                u8 b = inp(2);
                out(1, a + b);
                out(1, a - b);
                out(1, a & b);
                out(1, a | b);
                out(1, a ^ b);
                out(1, ~a);
                out(1, -a);
            }
            """, SourceLanguage.C, inputs: new Dictionary<int, byte> { [1] = 200, [2] = 100 });
        Assert.Equal(new[] { 44, 100, 64, 236, 172, 55, 56 }, o.Out1);
    }

    [Fact]
    public void ConstantExpressionsAreFolded()
    {
        CompileResult r = Compile("void main() { out(1, 3 + 4 * 2); }", SourceLanguage.C);
        Assert.True(r.Success, Describe(r));
        Assert.Contains("LDI", r.Assembly);
        Assert.DoesNotContain("ADD", r.Assembly);
        Assert.Equal(new[] { 11 }, Run("void main() { out(1, 3 + 4 * 2); }", SourceLanguage.C).Out1);
    }

    [Fact]
    public void Comparisons_MatchCSharpOnEdgeValues()
    {
        int[] values = { 0, 1, 2, 100, 126, 127, 128, 129, 200, 254, 255 };
        string c = """
            void main() {
                u8 a = inp(1);
                u8 b = inp(2);
                out(1, a == b);
                out(1, a != b);
                out(1, a < b);
                out(1, a <= b);
                out(1, a > b);
                out(1, a >= b);
            }
            """;
        foreach (int a in values)
        {
            foreach (int b in values)
            {
                Outcome o = Run(c, SourceLanguage.C, inputs: new Dictionary<int, byte> { [1] = (byte)a, [2] = (byte)b });
                int[] expected =
                {
                    a == b ? 1 : 0, a != b ? 1 : 0, a < b ? 1 : 0, a <= b ? 1 : 0, a > b ? 1 : 0, a >= b ? 1 : 0
                };
                Assert.True(expected.SequenceEqual(o.Out1), $"a={a} b={b}: esperado {string.Join(",", expected)}, veio {string.Join(",", o.Out1)}");
            }
        }
    }

    [Fact]
    public void If_Else_And_Loops()
    {
        Outcome o = Run("""
            void main() {
                u8 n = 0;
                u8 sum = 0;
                while (1) {
                    n = n + 1;
                    if (n > 10) break;
                    if (n % 2 == 0) continue;
                    sum += n;
                }
                out(1, sum);
                if (sum == 25) out(1, 1); else out(1, 0);
            }
            """, SourceLanguage.C);
        Assert.Equal(new[] { 25, 1 }, o.Out1);
    }

    [Fact]
    public void Mul_Div_Mod_MatchCSharp()
    {
        int[] values = { 0, 1, 2, 3, 7, 10, 16, 100, 127, 128, 200, 255 };
        string c = """
            void main() {
                u8 a = inp(1);
                u8 b = inp(2);
                out(1, a * b);
                if (b != 0) {
                    out(1, a / b);
                    out(1, a % b);
                }
            }
            """;
        foreach (int a in values)
        {
            foreach (int b in values)
            {
                Outcome o = Run(c, SourceLanguage.C, inputs: new Dictionary<int, byte> { [1] = (byte)a, [2] = (byte)b });
                List<int> expected = new() { (a * b) & 0xFF };
                if (b != 0)
                {
                    expected.Add(a / b);
                    expected.Add(a % b);
                }

                Assert.True(expected.SequenceEqual(o.Out1), $"a={a} b={b}: esperado {string.Join(",", expected)}, veio {string.Join(",", o.Out1)}");
            }
        }
    }

    [Fact]
    public void InlineFunctions_ReturnValues_AndKeepSeparateLocals()
    {
        Outcome o = Run("""
            u8 square(u8 x) { return x * x; }
            u8 gcd(u8 a, u8 b) {
                while (b != 0) {
                    u8 t = a % b;
                    a = b;
                    b = t;
                }
                return a;
            }
            void main() {
                out(1, square(7));
                out(1, gcd(48, 18));
                out(1, square(square(3)));
            }
            """, SourceLanguage.C);
        Assert.Equal(new[] { 49, 6, 81 }, o.Out1);
    }

    [Fact]
    public void Arrays_WithConstantIndex()
    {
        Outcome o = Run("""
            u8 v[4] = {5, 6, 7, 8};
            void main() {
                v[1] = v[0] + v[3];
                out(1, v[1]);
                out(1, v[2]);
            }
            """, SourceLanguage.C);
        Assert.Equal(new[] { 13, 7 }, o.Out1);
    }

    [Fact]
    public void Python_Functions_Lists_AndGlobals()
    {
        Outcome o = Run("""
            total = 0
            data = [3, 1, 4]

            def add(x):
                global total
                total = total + x

            add(data[0])
            add(data[1])
            add(data[2])
            out(1, total)
            out(1, len(data))
            """, SourceLanguage.Python);
        Assert.Equal(new[] { 8, 3 }, o.Out1);
    }

    [Fact]
    public void ShortCircuit_And_Ternary()
    {
        Outcome o = Run("""
            u8 calls = 0;
            u8 bump() { calls = calls + 1; return 1; }
            void main() {
                u8 a = inp(1);
                if (a > 5 && bump()) out(1, 1);
                if (a > 5 || bump()) out(1, 2);
                out(1, a > 5 ? 10 : 20);
                out(1, calls);
            }
            """, SourceLanguage.C, inputs: new Dictionary<int, byte> { [1] = 3 });
        // a=3: o primeiro && curto-circuita (bump não roda); o || avalia bump uma vez
        Assert.Equal(new[] { 2, 20, 1 }, o.Out1);
    }
}
