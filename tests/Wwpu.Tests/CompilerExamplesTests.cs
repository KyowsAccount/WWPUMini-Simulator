using System;
using System.IO;
using System.Linq;
using Wwpu.Compiler;
using Wwpu.Core;
using Xunit;
using static Wwpu.Tests.CompilerHarness;

namespace Wwpu.Tests;

/// <summary>Os exemplos em C e Python da pasta examples/ compilam, cabem na máquina e fazem o que dizem.</summary>
public sealed class CompilerExamplesTests
{
    private static string Read(string name)
    {
        string dir = AppContext.BaseDirectory;
        for (int i = 0; i < 8; i++)
        {
            string candidate = Path.Combine(dir, "examples", name);
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            dir = Path.GetFullPath(Path.Combine(dir, ".."));
        }

        throw new FileNotFoundException(name);
    }

    [Fact]
    public void Example09_FibonacciInC()
    {
        Outcome o = Run(Read("09_fibonacci.c"), SourceLanguage.C);
        Assert.Equal(new[] { 1, 1, 2, 3, 5, 8, 13, 21, 34, 55, 89, 144, 233 }, o.Out1);
    }

    [Fact]
    public void Example10_PrimesInPython()
    {
        Outcome o = Run(Read("10_primos.py"), SourceLanguage.Python);
        Assert.Equal(new[] { 2, 3, 5, 7, 11, 13, 17, 19, 23, 29, 31, 37, 41, 43, 47 }, o.Out1);
    }

    [Theory]
    [InlineData(CpuVariant.Normal)]
    [InlineData(CpuVariant.Network)]
    public void Example11_BubbleSortInC(CpuVariant variant)
    {
        Outcome o = Run(Read("11_ordenacao.c"), SourceLanguage.C, variant);
        Assert.Equal(new[] { 3, 7, 18, 42, 99, 250 }, o.Out1);
    }

    [Fact]
    public void AllHighLevelExamples_FitInProgramMemory()
    {
        foreach (string file in new[] { "09_fibonacci.c", "10_primos.py", "11_ordenacao.c" })
        {
            SourceLanguage language = SourceCompiler.DetectLanguage(file);
            BuildOutput b = ProgramBuilder.Build(Read(file), language, CpuVariant.Normal);
            Assert.True(b.Assembly.Success, file + ": " + string.Join("; ", b.Assembly.Errors.Select(e => e.Message)));
            Assert.Empty(b.Assembly.Warnings);
        }
    }
}
