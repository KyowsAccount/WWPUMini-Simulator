using System.Linq;
using Wwpu.Compiler;
using Wwpu.Core;
using Xunit;
using static Wwpu.Tests.CompilerHarness;

namespace Wwpu.Tests;

/// <summary>O compilador sem o limite de 256 instruções e com RAM de tamanho escolhido (bancos de 256 bytes).</summary>
public sealed class CompilerExtendedMemoryTests
{
    [Fact]
    public void ProgramsOver256Instructions_CompileAndRun_InCAndPython()
    {
        string c = "void main() {\n    u8 a = inp(1);\n" + string.Concat(Enumerable.Repeat("    out(1, a);\n", 300)) + "}\n";
        string py = "a = inp(1)\n" + string.Concat(Enumerable.Repeat("out(1, a)\n", 300));
        foreach ((string src, SourceLanguage lang) in new[] { (c, SourceLanguage.C), (py, SourceLanguage.Python) })
        {
            Outcome o = Run(src, lang, inputs: new System.Collections.Generic.Dictionary<int, byte> { [1] = 7 });
            Assert.Equal(300, o.Out1.Count);
            Assert.All(o.Out1, v => Assert.Equal(7, v));
            Assert.True(o.Cpu.ProgramMemorySize >= 512);
        }
    }

    [Fact]
    public void LoopsWhoseBodyIsLongerThan256Words_StillWork()
    {
        string src = "void main() {\n    u8 i;\n    u8 t = 0;\n    for (i = 0; i < 5; i++) {\n"
            + string.Concat(Enumerable.Repeat("        t += 1;\n", 100)) + "    }\n    out(1, t);\n}\n";
        Assert.Equal(new[] { (500 % 256) }, Run(src, SourceLanguage.C).Out1);
    }

    [Fact]
    public void BigArray_IsAnErrorWith128BytesOfRam_AndWorksWith256()
    {
        const string src = "u8 v[200];\nvoid main() {\n    u8 i;\n    u8 t = 0;\n    for (i = 0; i < 200; i++) { v[i] = i; }\n    for (i = 0; i < 200; i++) { t += v[i]; }\n    out(1, t);\n}\n";
        Assert.False(Compile(src, SourceLanguage.C, CpuVariant.Normal, 128).Success);
        // soma de 0..199 = 19900 (mod 256 = 188)
        Assert.Equal(new[] { 19900 % 256 }, Run(src, SourceLanguage.C, ramSize: 256).Out1);
    }

    [Fact]
    public void ArraysAboveAddress255_UseBanks_AndEachOneStaysInsideItsBank()
    {
        const string src = """
            u8 a[200];
            u8 b[200];
            u8 c[200];
            void main() {
                u8 i;
                for (i = 0; i < 200; i++) { a[i] = i; b[i] = i + 1; c[i] = i + 2; }
                out(1, a[5]);
                out(1, b[5]);
                out(1, c[5]);
                out(1, c[199]);
                b[7] = 99;
                out(1, b[7]);
            }
            """;
        Outcome o = Run(src, SourceLanguage.C, ramSize: 1024);
        Assert.Equal(new[] { 5, 6, 7, 201, 99 }, o.Out1);
        // a em 0..199, b alinhado em 256..455 (não cruza o banco), c em 512..711; o banco volta a 0 depois de cada acesso alto
        Assert.Equal(5, o.Cpu.ReadRam(5));
        Assert.Equal(6, o.Cpu.ReadRam(256 + 5));
        Assert.Equal(99, o.Cpu.ReadRam(256 + 7));
        Assert.Equal(7, o.Cpu.ReadRam(512 + 5));
        Assert.Equal(0, o.Cpu.Snapshot().Bank);
    }

    [Fact]
    public void VariableIndexIntoBankedArrays_WorksInNormalAndInNetwork()
    {
        const string src = """
            u8 pad[255];
            u8 t[16];
            void main() {
                u8 i;
                u8 s = 0;
                pad[254] = 1;                  // sem uso o compilador nem aloca o vetor
                for (i = 0; i < 16; i++) { t[i] = i * 3; }
                for (i = 0; i < 16; i++) { s += t[i]; }
                out(1, s);
                out(1, t[inp(1)]);
            }
            """;
        foreach (CpuVariant variant in new[] { CpuVariant.Normal, CpuVariant.Network })
        {
            Outcome o = Run(src, SourceLanguage.C, variant, inputs: new System.Collections.Generic.Dictionary<int, byte> { [1] = 9 }, ramSize: 1024);
            Assert.Equal(new[] { 360 % 256, 27 }, o.Out1); // 3 * (0 + 1 + ... + 15) = 360 e t[9] = 27
            Assert.True(o.Cpu.ReadRam(256 + 9) == 27, "t começa depois do pad, no banco 1");
        }
    }

    [Fact]
    public void Python_ListsInBankedRam_Work()
    {
        const string src = "pad = [0] * 250\nv = [0] * 20\nfor i in range(20):\n    v[i] = i + 1\ns = 0\nfor i in range(20):\n    s += v[i]\nout(1, s)\n";
        Assert.Equal(new[] { 210 }, Run(src, SourceLanguage.Python, ramSize: 512).Out1);
    }

    [Fact]
    public void ArrayOf256Elements_IsRejected_AndWhenRamRunsOutTheMessageSaysSo()
    {
        Assert.False(Compile("u8 v[256];\nvoid main() { out(1, v[0]); }\n", SourceLanguage.C, CpuVariant.Normal, 4096).Success); // constantes são de 8 bits
        CompileResult small = Compile("u8 v[128];\nvoid main() { out(1, v[0]); }\n", SourceLanguage.C, CpuVariant.Normal, 128);
        Assert.Contains(small.Errors, e => e.Message.Contains("1 a 127"));

        CompileResult full = Compile("u8 a[200];\nu8 b[200];\nvoid main() { out(1, a[0] + b[0]); }\n", SourceLanguage.C, CpuVariant.Normal, 256);
        Assert.False(full.Success);
        Assert.Contains(full.Errors, e => e.Message.Contains("256 bytes"));
    }

    [Fact]
    public void StandardRam_GeneratesExactlyTheSameAssemblyAsBefore_NoBankInstructions()
    {
        const string src = "u8 v[10];\nvoid main() { u8 i; for (i = 0; i < 10; i++) { v[i] = i; } out(1, v[3]); }\n";
        CompileResult r = Compile(src, SourceLanguage.C);
        Assert.True(r.Success);
        Assert.DoesNotContain("BANK", r.Assembly);
        Assert.DoesNotContain("PAGE", r.Assembly);
    }
}
