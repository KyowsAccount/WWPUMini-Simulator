using Wwpu.Compiler;
using Xunit;
using static Wwpu.Tests.CompilerHarness;

namespace Wwpu.Tests;

public sealed class LanguageGuideTests
{
    [Fact]
    public void CExample_CompilesAndRuns()
    {
        Outcome low = Run(LanguageGuide.CExample, SourceLanguage.C);
        Assert.Equal(new[] { 15 }, low.Out1);
        Assert.Empty(low.Port(2));

        Outcome high = Run(LanguageGuide.CExample, SourceLanguage.C,
            inputs: new System.Collections.Generic.Dictionary<int, byte> { [1] = 11 });
        Assert.Equal(new[] { 1 }, high.Port(2));
    }

    [Fact]
    public void PythonExample_CompilesAndRuns_LikeTheCOne()
    {
        Outcome low = Run(LanguageGuide.PythonExample, SourceLanguage.Python);
        Assert.Equal(new[] { 15 }, low.Out1);
        Assert.Empty(low.Port(2));

        Outcome high = Run(LanguageGuide.PythonExample, SourceLanguage.Python,
            inputs: new System.Collections.Generic.Dictionary<int, byte> { [1] = 11 });
        Assert.Equal(new[] { 1 }, high.Port(2));
    }

    [Fact]
    public void Topics_AreNotEmpty()
    {
        Assert.All(LanguageGuide.Topics, t =>
        {
            Assert.False(string.IsNullOrWhiteSpace(t.Title));
            Assert.False(string.IsNullOrWhiteSpace(t.Text));
        });
    }
}
