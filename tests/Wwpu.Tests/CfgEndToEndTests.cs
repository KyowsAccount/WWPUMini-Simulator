using System.Collections.Generic;
using System.Linq;
using Wwpu.Compiler;
using Wwpu.Core;
using Xunit;
using static Wwpu.Tests.CompilerHarness;

namespace Wwpu.Tests;

/// <summary>
/// O CFG pelas três portas de entrada (assembly, C e Python): a mesma instrução sai, o valor faz efeito na CPU e o que o
/// compilador não consegue garantir é recusado. (O comportamento do imediato em si está em <see cref="CfgImmediateTests"/>.)
/// </summary>
public sealed class CfgEndToEndTests
{
    /// <summary>Modos que o compilador aceita ligar: ZeroReg, Debug, SafeMode e o bit 7.</summary>
    private const int AllowedMask = 0b1100_0101;

    private static ushort CfgWord(string assembly)
    {
        AssemblyResult r = Assembler.Assemble(assembly, CpuVariant.Normal);
        Assert.True(r.Success, string.Join("; ", r.Errors.Select(e => e.Message)) + "\n" + assembly);
        return r.Words.First(w => Isa.Decode(w).Opcode == Opcode.Cfg);
    }

    public static IEnumerable<object[]> Values() =>
        new[] { 0, 1, 2, 4, 8, 16, 32, 64, 128, 0x41, 0x44, 0x45, 0xC5, 0x7F, 0xFF, 0x0A, 0x30 }.Select(v => new object[] { v });

    [Theory]
    [MemberData(nameof(Values))]
    public void SameInstruction_FromAssemblyAndFromCAndPython(int value)
    {
        ushort expected = Isa.EncodeCfg(value);
        Assert.Equal(expected, CfgWord($"CFG {value}\nHLT\n"));
        Assert.Equal(expected, CfgWord($"CFG {CfgBits.Format(value)}\nHLT\n"));

        bool compilerAccepts = (value & ~AllowedMask) == 0;
        CompileResult c = Compile($"void main() {{ cfg({value}); }}", SourceLanguage.C);
        CompileResult py = Compile($"cfg({value})\n", SourceLanguage.Python);
        Assert.Equal(compilerAccepts, c.Success);
        Assert.Equal(compilerAccepts, py.Success);
        if (compilerAccepts)
        {
            Assert.Equal(expected, CfgWord(c.Assembly));
            Assert.Equal(expected, CfgWord(py.Assembly));
        }
    }

    [Theory]
    [InlineData("C")]
    [InlineData("Python")]
    public void CfgInTheMiddleOfTheProgram_RunsAtThatPoint_NotBefore(string language)
    {
        // SafeMode só vale depois do cfg: a primeira soma dá a volta, a segunda satura, a terceira volta a dar a volta
        string c = "void main() { u8 x = inp(1); out(1, x + 100); cfg(SafeMode); out(1, x + 100); cfg(0); out(1, x + 100); }";
        string py = "x = inp(1)\nout(1, x + 100)\ncfg(SafeMode)\nout(1, x + 100)\ncfg(0)\nout(1, x + 100)\n";
        Outcome o = language == "C"
            ? Run(c, SourceLanguage.C, inputs: new Dictionary<int, byte> { [1] = 200 })
            : Run(py, SourceLanguage.Python, inputs: new Dictionary<int, byte> { [1] = 200 });
        Assert.Equal(new[] { 44, 255, 44 }, o.Out1);
    }

    [Fact]
    public void SafeMode_KeepsComparisonsCorrect_BecauseTheCarryFlagIsRaw()
    {
        string c = """
            void main() {
                cfg(SafeMode);
                u8 a = inp(1);
                u8 b = inp(2);
                out(1, a > b);
                out(1, a >= b);
                out(1, a < b);
                out(1, a <= b);
                out(1, a == b);
            }
            """;
        foreach (int a in new[] { 0, 1, 100, 127, 128, 200, 254, 255 })
        {
            foreach (int b in new[] { 0, 1, 100, 127, 128, 200, 254, 255 })
            {
                Outcome o = Run(c, SourceLanguage.C, inputs: new Dictionary<int, byte> { [1] = (byte)a, [2] = (byte)b });
                int[] expected = { a > b ? 1 : 0, a >= b ? 1 : 0, a < b ? 1 : 0, a <= b ? 1 : 0, a == b ? 1 : 0 };
                Assert.True(expected.SequenceEqual(o.Out1), $"a={a} b={b}: esperado {string.Join(",", expected)}, veio {string.Join(",", o.Out1)}");
            }
        }
    }

    [Theory]
    [InlineData("C")]
    [InlineData("Python")]
    public void ZeroRegOn_DoesNotChangeWhatCompiledProgramsDo(string language)
    {
        string body = language == "C"
            ? "u8 v[4] = {5, 1, 4, 2}; void main() { %CFG% u8 i, j, t; for (i = 0; i < 3; i++) { for (j = 0; j < 3 - i; j++) { if (v[j] > v[j + 1]) { t = v[j]; v[j] = v[j + 1]; v[j + 1] = t; } } } for (i = 0; i < 4; i++) { out(1, v[i]); } }"
            : "%CFG%\nv = [5, 1, 4, 2]\nfor i in range(3):\n    for j in range(3 - i):\n        if v[j] > v[j + 1]:\n            t = v[j]\n            v[j] = v[j + 1]\n            v[j + 1] = t\nfor i in range(4):\n    out(1, v[i])\n";
        SourceLanguage lang = language == "C" ? SourceLanguage.C : SourceLanguage.Python;
        string cfgLine = language == "C" ? "cfg(ZeroReg);" : "cfg(ZeroReg)";
        foreach (CpuVariant variant in new[] { CpuVariant.Normal, CpuVariant.Network })
        {
            Outcome without = Run(body.Replace("%CFG%", ""), lang, variant);
            Outcome with = Run(body.Replace("%CFG%", cfgLine), lang, variant);
            Assert.Equal(new[] { 1, 2, 4, 5 }, without.Out1);
            Assert.Equal(without.Out1, with.Out1);
            Assert.True(with.Cpu.IsCfgOn(CfgMode.ZeroReg));
        }
    }

    [Theory]
    [InlineData("assembly")]
    [InlineData("C")]
    [InlineData("Python")]
    public void DebugMode_StopsAutomaticExecution_ButStepsStillRun(string language)
    {
        SimulatorHost host = new(CpuVariant.Normal);
        AssemblyResult build = language switch
        {
            "assembly" => ProgramBuilder.Build("CFG Debug\nLDI R1, 5\nOUT 1, R1\nHLT\n", SourceLanguage.Assembly, CpuVariant.Normal).Assembly,
            "C" => ProgramBuilder.Build("void main() { cfg(Debug); out(1, 5); }", SourceLanguage.C, CpuVariant.Normal).Assembly,
            _ => ProgramBuilder.Build("cfg(Debug)\nout(1, 5)\n", SourceLanguage.Python, CpuVariant.Normal).Assembly
        };
        Assert.True(build.Success);
        host.LoadAssembled(build, null);

        BatchResult run = host.RunBatch(1000, stopOnBreakpoint: false, stopOnDebugMode: true);
        Assert.Equal(StopReason.DebugMode, run.Reason);
        Assert.False(host.Cpu.Halted);

        // o botão Passo continua funcionando e o programa chega ao fim
        for (int i = 0; i < 20 && !host.Cpu.Halted; i++)
        {
            host.Step();
        }

        Assert.True(host.Cpu.Halted);
        Assert.Equal(5, host.Cpu.GetOutput(1));
    }

    [Fact]
    public void ModesTheCompilerRejects_StillWorkWhenWrittenInAssembly()
    {
        // RomMode: a segunda gravação é ignorada; IgnoreJMPs: o JMP não desvia; RCWCRAM: a leitura devolve 0; FlagsLock: flags congeladas
        Assert.Equal(5, RunAsm("LDI R1, 5\nSTR R1, [3]\nCFG RomMode\nLDI R1, 9\nSTR R1, [3]\nLOD R2, [3]\nHLT").GetRegister(2));
        Assert.Equal(7, RunAsm("CFG IgnoreJMPs\nJMP fim\nLDI R1, 7\nfim: HLT").GetRegister(1));
        Assert.Equal(0, RunAsm("LDI R1, 5\nSTR R1, [3]\nCFG RCWCRAM\nLOD R2, [3]\nHLT").GetRegister(2));
        Assert.True(RunAsm("LDI R1, 255\nADI R1, 1\nCFG FlagsLock\nLDI R2, 1\nADI R2, 1\nHLT").Flags.Zf);
    }

    [Fact]
    public void InvalidValue_IsRejectedEverywhere()
    {
        Assert.False(Assembler.Assemble("CFG 256\nHLT\n", CpuVariant.Normal).Success);
        Assert.False(Compile("void main() { cfg(256); }", SourceLanguage.C).Success);
        Assert.False(Compile("cfg(-1)\n", SourceLanguage.Python).Success); // -1 vira 255: liga todos, inclusive os que o compilador recusa
        Assert.False(Compile("m = inp(1)\ncfg(m)\n", SourceLanguage.Python).Success); // o valor vem escrito na instrução
    }

    private static WwpuCpu RunAsm(string source)
    {
        AssemblyResult r = Assembler.Assemble(source, CpuVariant.Normal);
        Assert.True(r.Success, string.Join("; ", r.Errors.Select(e => e.Message)));
        WwpuCpu cpu = new();
        cpu.LoadProgram(r.Words);
        return T.RunToHalt(cpu);
    }

    [Fact]
    public void ModesTheCompilerRejects_CanBeUsedByEditingTheGeneratedAssembly()
    {
        // o caminho que a mensagem de erro indica: compilar sem o cfg e acrescentar a linha em assembly
        CompileResult c = Compile("u8 v[2]; void main() { v[0] = 7; out(1, v[0]); }", SourceLanguage.C);
        Assert.True(c.Success);
        string edited = "    CFG RomMode\n" + c.Assembly;
        AssemblyResult asm = Assembler.Assemble(edited, CpuVariant.Normal);
        Assert.True(asm.Success);
        WwpuCpu cpu = new();
        cpu.LoadProgram(asm.Words);
        T.RunToHalt(cpu);
        Assert.True(cpu.IsCfgOn(CfgMode.RomMode));
        Assert.Equal(0, cpu.GetOutput(1)); // com RomMode a gravação de v[0] foi ignorada: o programa lê 0
    }
}
