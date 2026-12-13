using System.Collections.Generic;
using System.Linq;
using Wwpu.Compiler;
using Wwpu.Core;
using Xunit;
using static Wwpu.Tests.CompilerHarness;

namespace Wwpu.Tests;

public sealed class CompilerFeatureTests
{
    [Fact]
    public void Fibonacci_SameResultInCAndPython()
    {
        int[] expected = { 1, 1, 2, 3, 5, 8, 13, 21, 34, 55, 89, 144, 233 };
        Outcome c = Run("""
            void main() {
                u8 a = 1, b = 1, i;
                for (i = 0; i < 13; i++) {
                    out(1, a);
                    u8 next = a + b;
                    a = b;
                    b = next;
                }
            }
            """, SourceLanguage.C);
        Outcome py = Run("""
            a = 1
            b = 1
            for i in range(13):
                out(1, a)
                a, b = b, a + b
            """.Replace("a, b = b, a + b", "n = a + b\n    a = b\n    b = n"), SourceLanguage.Python);
        Assert.Equal(expected, c.Out1);
        Assert.Equal(expected, py.Out1);
    }

    [Fact]
    public void DoWhile_CompoundAssignments_AndCharLiterals()
    {
        Outcome o = Run("""
            #define BASE 10
            const u8 STEP = 3;
            void main() {
                u8 x = BASE;
                x += STEP;       out(1, x);   // 13
                x -= 1;          out(1, x);   // 12
                x *= 2;          out(1, x);   // 24
                x /= 5;          out(1, x);   // 4
                x %= 3;          out(1, x);   // 1
                x <<= 3;         out(1, x);   // 8
                x >>= 1;         out(1, x);   // 4
                x |= 3;          out(1, x);   // 7
                x &= 6;          out(1, x);   // 6
                x ^= 15;         out(1, x);   // 9
                out(1, 'A');
                u8 n = 0;
                do { n++; } while (n < 5);
                out(1, n);
            }
            """, SourceLanguage.C);
        Assert.Equal(new[] { 13, 12, 24, 4, 1, 8, 4, 7, 6, 9, 65, 5 }, o.Out1);
    }

    [Fact]
    public void NestedLoops_BreakAndContinue_TargetTheInnerLoop()
    {
        Outcome o = Run("""
            void main() {
                u8 i, j, count = 0;
                for (i = 0; i < 4; i++) {
                    for (j = 0; j < 10; j++) {
                        if (j == 3) continue;
                        if (j == 6) break;
                        count++;
                    }
                }
                out(1, count);
            }
            """, SourceLanguage.C);
        Assert.Equal(new[] { 20 }, o.Out1); // por i: j = 0,1,2,4,5 -> 5; 4 vezes
    }

    [Fact]
    public void ManyVariables_SpillToRam_AndStillWork()
    {
        Outcome o = Run("""
            void main() {
                u8 a = 1, b = 2, c = 3, d = 4, e = 5, f = 6, g = 7, h = 8, i = 9, j = 10;
                u8 k;
                for (k = 0; k < 3; k++) {
                    a += b; b += c; c += d; d += e; e += f; f += g; g += h; h += i; i += j; j += a;
                }
                out(1, a); out(1, b); out(1, c); out(1, d); out(1, e);
                out(1, f); out(1, g); out(1, h); out(1, i); out(1, j);
            }
            """, SourceLanguage.C);
        int[] v = { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 };
        for (int k = 0; k < 3; k++)
        {
            for (int idx = 0; idx < 10; idx++)
            {
                v[idx] = (v[idx] + v[(idx + 1) % 10]) & 0xFF;
            }
        }

        Assert.Equal(v, o.Out1);
    }

    [Fact]
    public void DynamicArrayIndex_OnNormalVariant_UsesComparisonChain()
    {
        Outcome o = Run("""
            u8 v[6] = {9, 4, 7, 1, 8, 2};
            void main() {
                u8 i, sum = 0, max = 0;
                for (i = 0; i < 6; i++) {
                    sum += v[i];
                    if (v[i] > max) max = v[i];
                    v[i] = v[i] + 1;
                }
                out(1, sum);
                out(1, max);
                out(1, v[0]);
                out(1, v[5]);
            }
            """, SourceLanguage.C);
        Assert.Equal(new[] { 31, 9, 10, 3 }, o.Out1);
    }

    [Fact]
    public void DynamicArrayIndex_OnNetworkVariant_UsesIndirectAddressing()
    {
        string src = """
            u8 v[6] = {9, 4, 7, 1, 8, 2};
            void main() {
                u8 i, sum = 0;
                for (i = 0; i < 6; i++) {
                    sum += v[i];
                    v[i] = v[i] + 1;
                }
                out(1, sum);
                out(1, v[5]);
            }
            """;
        Outcome o = Run(src, SourceLanguage.C, CpuVariant.Network);
        Assert.Equal(new[] { 31, 3 }, o.Out1);
        Assert.Contains("STRX", o.Assembly);
        Assert.Contains("LODX", o.Assembly);
    }

    [Fact]
    public void BubbleSort_InPython()
    {
        Outcome o = Run("""
            v = [5, 2, 9, 1, 7, 3]
            n = len(v)
            for i in range(n):
                for j in range(n - 1):
                    if v[j] > v[j + 1]:
                        t = v[j]
                        v[j] = v[j + 1]
                        v[j + 1] = t
            for k in range(n):
                out(1, v[k])
            """, SourceLanguage.Python);
        Assert.Equal(new[] { 1, 2, 3, 5, 7, 9 }, o.Out1);
    }

    [Fact]
    public void Python_RangeVariants_ChainedComparisons_AndLogic()
    {
        Outcome o = Run("""
            for i in range(10, 0, -3):
                out(1, i)
            n = inp(1)
            for i in range(0, n, 2):
                out(2, i)
            x = 5
            if 0 < x < 10 and not x == 7:
                out(1, 1)
            elif x == 7:
                out(1, 2)
            else:
                out(1, 3)
            y = 200 if x > 3 else 100
            out(1, y)
            out(1, ord("a"))
            """, SourceLanguage.Python, inputs: new Dictionary<int, byte> { [1] = 7 });
        Assert.Equal(new[] { 10, 7, 4, 1, 1, 200, 97 }, o.Out1);
        Assert.Equal(new[] { 0, 2, 4, 6 }, o.Port(2));
    }

    [Fact]
    public void Python_FunctionsWithGlobalsAndEarlyReturn()
    {
        Outcome o = Run("""
            count = 0

            def classify(v):
                global count
                count = count + 1
                if v < 10:
                    return 1
                if v < 100:
                    return 2
                return 3

            out(1, classify(5))
            out(1, classify(50))
            out(1, classify(250))
            out(1, count)
            """, SourceLanguage.Python);
        Assert.Equal(new[] { 1, 2, 3, 3 }, o.Out1);
    }

    [Fact]
    public void Division_ByZero_AtRunTime_IsDefined()
    {
        Outcome o = Run("""
            void main() {
                u8 a = inp(1);
                u8 b = inp(2);
                out(1, a / b);
                out(1, a % b);
            }
            """, SourceLanguage.C, inputs: new Dictionary<int, byte> { [1] = 77, [2] = 0 });
        Assert.Equal(new[] { 255, 77 }, o.Out1);
    }

    [Fact]
    public void CfgBuiltin_EmitsCfg()
    {
        Outcome o = Run("void main() { cfg(SafeMode); u8 a = 200; u8 b = 100; out(1, a + b); }", SourceLanguage.C);
        Assert.Equal(new[] { 255 }, o.Out1); // SafeMode satura a soma
    }

    [Fact]
    public void ReturnInsideMain_Halts()
    {
        Outcome o = Run("void main() { out(1, 1); return; out(1, 2); }", SourceLanguage.C);
        Assert.Equal(new[] { 1 }, o.Out1);
    }

    [Fact]
    public void GeneratedAssembly_CarriesSourceComments_AndALineMap()
    {
        CompileResult r = Compile("void main() {\n    out(1, 7);\n}\n", SourceLanguage.C);
        Assert.True(r.Success);
        string[] lines = r.Assembly.TrimEnd('\n').Split('\n');
        Assert.Equal(lines.Length, r.AsmLineToSourceLine.Length);
        int outLine = System.Array.FindIndex(lines, l => l.Contains("OUT 1"));
        Assert.Equal(2, r.AsmLineToSourceLine[outLine]);
        Assert.Contains("; out(1, 7);", r.Assembly);
    }

    [Fact]
    public void RegisterPromotion_ShrinksTheProgram()
    {
        string src = """
            void main() {
                u8 i, s = 0;
                for (i = 0; i < 20; i++) { s += i; }
                out(1, s);
            }
            """;
        CompileResult r = Compile(src, SourceLanguage.C);
        Assert.True(r.Success);
        Assert.DoesNotContain("STR ", r.Assembly); // i e s ficam em registradores
        Assert.Equal(new[] { 190 }, Run(src, SourceLanguage.C).Out1);
    }

    [Fact]
    public void GpuVariant_CanDriveThePortsDirectly()
    {
        Outcome o = Run("void main() { out(2, 3); out(3, 4); out(6, 14); }", SourceLanguage.C, CpuVariant.Gpu);
        Assert.Equal(new[] { 3 }, o.Port(2));
        Assert.Equal(new[] { 14 }, o.Port(6));
    }
}
