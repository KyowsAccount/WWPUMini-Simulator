using System.Collections.Generic;
using System.Linq;
using Wwpu.Compiler;
using Wwpu.Core;
using Xunit;
using static Wwpu.Tests.CompilerHarness;

namespace Wwpu.Tests;

/// <summary>Erros achados na auditoria do compilador: cada teste falhava antes da correção.</summary>
public sealed class CompilerRegressionTests
{
    [Fact]
    public void CompoundAssignToAnElement_EvaluatesAnIndexWithACallOnlyOnce()
    {
        Outcome o = Run("""
            u8 n = 0;
            u8 v[4];
            u8 prox() { n += 1; return n; }
            void main() {
                v[prox()] += 5;
                out(1, n);
                out(1, v[1]);
                out(1, v[2]);
            }
            """, SourceLanguage.C);
        Assert.Equal(new[] { 1, 5, 0 }, o.Out1);
    }

    [Fact]
    public void CompoundAssignToAnElement_ReadsAnInputIndexOnlyOnce()
    {
        // o índice vem de IN 1; se a porta fosse lida duas vezes, o incremento iria para outro elemento só se ela mudasse,
        // então o teste conta quantas instruções IN existem no código gerado
        CompileResult r = Compile("u8 h[4]; void main() { h[inp(1)] += 1; }", SourceLanguage.C);
        Assert.True(r.Success);
        Assert.Equal(1, r.Assembly.Split('\n').Count(l => l.TrimStart().StartsWith("IN ")));
    }

    [Fact]
    public void Python_CompoundAssignToAListElement_EvaluatesTheIndexCallOnce()
    {
        Outcome o = Run("""
            n = 0
            v = [0, 0, 0, 0]
            def prox():
                global n
                n += 1
                return n
            v[prox()] += 5
            out(1, n)
            out(1, v[1])
            """, SourceLanguage.Python);
        Assert.Equal(new[] { 1, 5 }, o.Out1);
    }

    [Fact]
    public void Python_RangeEnd_IsEvaluatedBeforeTheLoopVariableGetsItsStart()
    {
        Outcome o = Run("""
            i = 3
            for i in range(i):
                out(1, i)
            """, SourceLanguage.Python);
        Assert.Equal(new[] { 0, 1, 2 }, o.Out1);
    }

    [Fact]
    public void Python_ListAssignment_UsesTheValueReadBeforeTheIndexCallChangesIt()
    {
        Outcome o = Run("""
            x = 1
            a = [0, 0, 0, 0]
            def f():
                global x
                x = 3
                return 2
            a[f()] = x
            out(1, a[2])
            out(1, a[1])
            out(1, x)
            """, SourceLanguage.Python);
        Assert.Equal(new[] { 1, 0, 3 }, o.Out1);
    }

    [Fact]
    public void SafeMode_FoldedConstantsSaturateLikeTheMachine()
    {
        Outcome o = Run("""
            void main() {
                cfg(6, 1);
                u8 x = inp(1);
                out(1, x << 1);
                out(1, 200 << 1);
                out(1, x * 2);
                out(1, 100 * 3);
                out(1, x + 100);
                out(1, 200 + 100);
            }
            """, SourceLanguage.C, inputs: new Dictionary<int, byte> { [1] = 200 });
        Assert.Equal(new[] { 255, 255, 255, 255, 255, 255 }, o.Out1);
    }

    [Fact]
    public void Python_GlobalDeclaredInALaterFunction_IsVisibleToEarlierFunctions()
    {
        Outcome o = Run("""
            def mostra():
                out(1, n)

            def poe():
                global n
                n = 5

            poe()
            mostra()
            """, SourceLanguage.Python);
        Assert.Equal(new[] { 5 }, o.Out1);
    }

    [Fact]
    public void AddressToLine_AfterAnInlineCall_GoesBackToTheCallerLine()
    {
        string src = "u8 dobro(u8 x) {\n    return x + x;\n}\nvoid main() {\n    u8 a = inp(1);\n    u8 y = dobro(a) + 1;\n    out(1, y);\n}\n";
        BuildOutput b = ProgramBuilder.Build(src, SourceLanguage.C, CpuVariant.Normal);
        Assert.True(b.Assembly.Success);
        int firstOut = b.Assembly.LineToAddress[7];
        Assert.Equal(6, b.Assembly.AddressToLine[firstOut - 1]); // a conta depois da chamada ainda é da linha 6
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void CfgModesTheCompilerDependsOn_ProduceAWarning(int mode)
    {
        CompileResult r = Compile($"void main() {{ cfg({mode}, 1); out(1, 1); }}", SourceLanguage.C);
        Assert.True(r.Success);
        Assert.Contains(r.Warnings, w => w.Message.Contains("modo") && w.Message.Contains("compilador"));
    }

    [Fact]
    public void Cfg_SafeModeAndZeroReg_DoNotWarn()
    {
        CompileResult r = Compile("void main() { cfg(0, 1); cfg(6, 1); out(1, 1); }", SourceLanguage.C);
        Assert.True(r.Success);
        Assert.Empty(r.Warnings);
    }
}
