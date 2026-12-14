using System.Linq;
using Wwpu.Compiler;
using Wwpu.Core;
using Xunit;

namespace Wwpu.Tests;

/// <summary>Do código-fonte em C/Python (ou assembly) até o programa carregado, com linhas sempre do código-fonte.</summary>
public sealed class ProgramBuilderTests
{
    private const string CProgram =
        "void main() {\n" +       // 1
        "    u8 i;\n" +            // 2
        "    for (i = 0; i < 3; i++) {\n" + // 3
        "        out(1, i);\n" +   // 4
        "    }\n" +                // 5
        "}\n";                     // 6

    [Fact]
    public void Assembly_PassesThrough_WithoutGeneratedText()
    {
        BuildOutput b = ProgramBuilder.Build("LDI R1, 5\nHLT\n", SourceLanguage.Assembly, CpuVariant.Normal);
        Assert.True(b.Assembly.Success);
        Assert.Null(b.GeneratedAssembly);
        Assert.Equal(2, b.Assembly.Words.Length);
    }

    [Fact]
    public void C_ProducesWordsWhoseLinesPointAtTheSource()
    {
        BuildOutput b = ProgramBuilder.Build(CProgram, SourceLanguage.C, CpuVariant.Normal);
        Assert.True(b.Assembly.Success);
        Assert.NotNull(b.GeneratedAssembly);
        Assert.All(b.Assembly.AddressToLine, line => Assert.InRange(line, 0, 6));
        // a linha do out(...) tem instruções, e o endereço de volta aponta para ela
        Assert.True(b.Assembly.LineToAddress.TryGetValue(4, out int address));
        Assert.Equal(4, b.Assembly.AddressToLine[address]);
    }

    [Fact]
    public void Errors_AreReportedOnSourceLines_AndNothingIsLoaded()
    {
        BuildOutput b = ProgramBuilder.Build("void main() {\n    x = 1;\n}\n", SourceLanguage.C, CpuVariant.Normal);
        Assert.False(b.Assembly.Success);
        Assert.Equal(2, b.Assembly.Errors[0].Line);
        Assert.Empty(b.Assembly.Words);
    }

    [Fact]
    public void AssemblerErrors_OnGeneratedCode_AreMappedBackToTheSource()
    {
        // Só o limite de 65.536 palavras sobrou: um erro do montador em código gerado tem de cair numa linha do código-fonte.
        const int lines = 65600;
        string src = "void main() {\n    u8 a = inp(1);\n" + string.Concat(Enumerable.Repeat("    out(1, a);\n", lines)) + "}\n";
        BuildOutput b = ProgramBuilder.Build(src, SourceLanguage.C, CpuVariant.Normal);
        Assert.False(b.Assembly.Success);
        AssemblyDiagnostic error = b.Assembly.Errors.First();
        Assert.Contains("65.536", error.Message);
        Assert.InRange(error.Line, 3, lines + 2); // uma das linhas out(...) do código-fonte
    }

    [Fact]
    public void Host_LoadAssembled_RunsTheCompiledProgram_AndKeepsTheGeneratedText()
    {
        SimulatorHost host = new SimulatorHost(CpuVariant.Normal);
        BuildOutput b = ProgramBuilder.Build(CProgram, SourceLanguage.C, CpuVariant.Normal);
        int assembled = 0;
        host.ProgramAssembled += _ => assembled++;

        host.LoadAssembled(b.Assembly, b.GeneratedAssembly);

        Assert.Equal(1, assembled);
        Assert.Equal(b.GeneratedAssembly, host.GeneratedAssembly);
        host.RunBatch(1000, stopOnBreakpoint: false, stopOnDebugMode: false);
        Assert.True(host.Cpu.Halted);
        Assert.Equal(new[] { 2, 1, 0 }, host.OutHistory.Where(o => o.Port == 1).Select(o => (int)o.Value).ToArray()); // o histórico começa pelo mais recente
    }

    [Fact]
    public void Host_LoadAssembled_WithErrors_KeepsThePreviousProgram()
    {
        SimulatorHost host = new SimulatorHost(CpuVariant.Normal);
        host.AssembleAndLoad("LDI R1, 9\nHLT");
        BuildOutput bad = ProgramBuilder.Build("void main() { y = 1; }", SourceLanguage.C, CpuVariant.Normal);

        host.LoadAssembled(bad.Assembly, bad.GeneratedAssembly);

        Assert.Equal(Isa.EncodeImmediate(Opcode.Ldi, 1, 9), host.Cpu.ReadProgramWord(0));
        Assert.False(host.LastAssembly!.Success);
    }

    [Fact]
    public void Host_PlainAssembly_ClearsTheGeneratedText()
    {
        SimulatorHost host = new SimulatorHost(CpuVariant.Normal);
        BuildOutput b = ProgramBuilder.Build(CProgram, SourceLanguage.C, CpuVariant.Normal);
        host.LoadAssembled(b.Assembly, b.GeneratedAssembly);
        host.AssembleAndLoad("HLT");
        Assert.Null(host.GeneratedAssembly);
    }

    [Fact]
    public void Breakpoint_OnASourceLine_StopsTheBatchOnThatLine()
    {
        SimulatorHost host = new SimulatorHost(CpuVariant.Normal);
        BuildOutput b = ProgramBuilder.Build(CProgram, SourceLanguage.C, CpuVariant.Normal);
        host.LoadAssembled(b.Assembly, b.GeneratedAssembly);
        host.ToggleBreakpoint((byte)b.Assembly.LineToAddress[4]);

        BatchResult run = host.RunBatch(1000, stopOnBreakpoint: true, stopOnDebugMode: false);

        Assert.Equal(StopReason.Breakpoint, run.Reason);
        Assert.Equal(4, host.GetCurrentPcLine1Based());
    }
}
