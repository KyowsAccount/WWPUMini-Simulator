using System.Collections.Generic;
using System.Linq;
using Wwpu.Compiler;
using Wwpu.Core;
using Xunit;
using static Wwpu.Tests.CompilerHarness;

namespace Wwpu.Tests;

/// <summary>
/// O CFG é um imediato de 8 bits que SUBSTITUI o registrador de configuração: cada bit liga (1) ou desliga (0) um modo,
/// todos de uma vez (decisão do autor, 13/12/2026).
/// </summary>
public sealed class CfgImmediateTests
{
    private static AssemblyResult Asm(string source) => Assembler.Assemble(source, CpuVariant.Normal);

    private static ushort OnlyWord(string source)
    {
        AssemblyResult r = Asm(source);
        Assert.True(r.Success, string.Join("; ", r.Errors.Select(e => e.Message)));
        return r.Words[0];
    }

    private static WwpuCpu RunAsm(string source)
    {
        AssemblyResult r = Asm(source);
        Assert.True(r.Success, string.Join("; ", r.Errors.Select(e => e.Message)) + "\n" + source);
        WwpuCpu cpu = new();
        cpu.LoadProgram(r.Words);
        return T.RunToHalt(cpu);
    }

    // ---------------- codificação ----------------

    [Fact]
    public void EncodeCfg_PutsTheEightBitImmediateInBits15To8()
    {
        Assert.Equal((ushort)0x4114, Isa.EncodeCfg(0x41)); // opcode 10100 = 0x14, imediato 0x41 em [15:8]
        Assert.Equal((ushort)0x0014, Isa.EncodeCfg(0));
        Assert.Equal((ushort)0xFF14, Isa.EncodeCfg(255));
        Assert.Throws<System.ArgumentOutOfRangeException>(() => Isa.EncodeCfg(256));
        Assert.Throws<System.ArgumentOutOfRangeException>(() => Isa.EncodeCfg(-1));
    }

    [Fact]
    public void Decode_ReadsTheImmediate_AndTheFieldSpansCoverTheWholeWord()
    {
        DecodedInstruction d = Isa.Decode(0x4114);
        Assert.Equal(InstructionFormat.Cfg, d.Format);
        Assert.Equal(0x41, d.Imm8);

        IReadOnlyList<FieldSpan> spans = Isa.FieldSpans(InstructionFormat.Cfg);
        Assert.Contains(spans, s => s.Hi == 15 && s.Lo == 8 && s.Kind == FieldKind.Mode);
        Assert.Equal(16, spans.Sum(s => s.Hi - s.Lo + 1));
    }

    // ---------------- CPU ----------------

    [Fact]
    public void OneCfg_SetsEveryModeAtOnce_AndTheNextOneReplacesThemAll()
    {
        WwpuCpu cpu = T.RunToHalt(T.Cpu(Isa.EncodeCfg(0b0110_1001), T.Hlt()));
        Assert.Equal(0b0110_1001, cpu.Cfg);
        Assert.True(cpu.IsCfgOn(CfgMode.ZeroReg));
        Assert.True(cpu.IsCfgOn(CfgMode.RomMode));
        Assert.True(cpu.IsCfgOn(CfgMode.RcwCram));
        Assert.True(cpu.IsCfgOn(CfgMode.SafeMode));
        Assert.False(cpu.IsCfgOn(CfgMode.FlagsLock));

        // um segundo CFG não soma: o que não estiver ligado nele fica desligado
        cpu = T.RunToHalt(T.Cpu(Isa.EncodeCfg(0b0110_1001), Isa.EncodeCfg(0b0100_0000), T.Hlt()));
        Assert.Equal(0b0100_0000, cpu.Cfg);
        Assert.False(cpu.IsCfgOn(CfgMode.ZeroReg));
        Assert.True(cpu.IsCfgOn(CfgMode.SafeMode));
    }

    [Fact]
    public void CfgZero_TurnsEverythingOff_AndCfg255TurnsEverythingOn()
    {
        Assert.Equal(0, T.RunToHalt(T.Cpu(Isa.EncodeCfg(255), Isa.EncodeCfg(0), T.Hlt())).Cfg);
        Assert.Equal(255, T.RunToHalt(T.Cpu(Isa.EncodeCfg(255), T.Hlt())).Cfg);
    }

    [Fact]
    public void Bit7_IsStored_AndHasNoEffectYet()
    {
        WwpuCpu cpu = T.RunToHalt(T.Cpu(Isa.EncodeCfg(0x80), T.Ldi(1, 200), T.Ldi(2, 100), T.Add(1, 2, 3), T.Hlt()));
        Assert.Equal(0x80, cpu.Cfg);
        Assert.True(cpu.IsCfgOn(CfgMode.Reserved));
        Assert.Equal(44, cpu.GetRegister(3)); // nada mudou na ALU
    }

    [Fact]
    public void SeveralModesTogether_AllTakeEffect()
    {
        // RomMode + RCWCRAM juntos: a gravação é ignorada e a leitura devolve 0
        WwpuCpu cpu = RunAsm("LDI R1, 5\nSTR R1, [3]\nCFG RomMode|RCWCRAM\nLDI R1, 9\nSTR R1, [3]\nLOD R2, [3]\nHLT");
        Assert.Equal(0, cpu.GetRegister(2));
        Assert.Equal(5, cpu.ReadRam(3)); // a célula não foi apagada nem regravada

        // FlagsLock + IgnoreJMPs + ZeroReg juntos
        cpu = RunAsm("LDI R1, 255\nADI R1, 1\nCFG FlagsLock|IgnoreJMPs|ZeroReg\nLDI R2, 1\nADI R2, 1\nJMP fim\nLDI R3, 7\nfim: MOV R0, R4\nHLT");
        Assert.True(cpu.Flags.Zf);              // flags congeladas no 255 + 1
        Assert.Equal(7, cpu.GetRegister(3));    // o JMP não desviou
        Assert.Equal(0, cpu.GetRegister(4));    // R0 lê 0
    }

    // ---------------- montador ----------------

    [Theory]
    [InlineData("CFG 0x41")]
    [InlineData("CFG 65")]
    [InlineData("CFG 0b01000001")]
    [InlineData("CFG ZeroReg|SafeMode")]
    [InlineData("CFG zeroreg|SAFEMODE")]
    [InlineData("CFG ZeroReg, SafeMode")]
    [InlineData("CFG ZeroReg SafeMode")]
    [InlineData("CFG ZeroReg | SafeMode")]
    [InlineData("CFG ZeroReg|0x40")]
    [InlineData("cfg 0x01|0x40")]
    public void Assembler_AcceptsTheImmediate_InDecimalHexBinary_OrAsNames(string line)
    {
        Assert.Equal(Isa.EncodeCfg(0x41), OnlyWord(line));
    }

    [Fact]
    public void Assembler_AcceptsDefinesAndZeroAndAll()
    {
        Assert.Equal(Isa.EncodeCfg(0x41), OnlyWord(".define MODOS 0x41\nCFG MODOS"));
        Assert.Equal(Isa.EncodeCfg(0), OnlyWord("CFG 0"));
        Assert.Equal(Isa.EncodeCfg(255), OnlyWord("CFG 255"));
        Assert.Equal(Isa.EncodeCfg(0x80), OnlyWord("CFG Bit7"));
        Assert.Equal(Isa.EncodeCfg(0xFF), OnlyWord("CFG ZeroReg|FlagsLock|Debug|RomMode|IgnoreJMPs|RCWCRAM|SafeMode|Bit7"));
    }

    [Theory]
    [InlineData("CFG", "valor")]
    [InlineData("CFG 256", "0")]
    [InlineData("CFG -1", "")]
    [InlineData("CFG Invalido", "Invalido")]
    [InlineData("CFG ZeroReg, 5", "um único")]
    [InlineData("CFG 1, 2, 3", "um único")]
    public void Assembler_RejectsWhatIsNotAnImmediate(string line, string expectedPart)
    {
        AssemblyResult r = Asm(line);
        Assert.False(r.Success);
        Assert.Contains(expectedPart, r.Errors[0].Message);
    }

    [Theory]
    [InlineData("CFG SafeMode, 1")]
    [InlineData("CFG SafeMode, 0")]
    [InlineData("CFG 6, 1")]
    [InlineData("CFG FlagsLock 1")]
    public void Assembler_ExplainsTheOldTwoOperandForm(string line)
    {
        AssemblyResult r = Asm(line);
        Assert.False(r.Success);
        Assert.Contains("imediato", r.Errors[0].Message);
        Assert.Contains("CFG", r.Errors[0].Message);
    }

    // ---------------- desmontador ----------------

    [Theory]
    [InlineData(0, "CFG 0")]
    [InlineData(0x41, "CFG ZeroReg|SafeMode")]
    [InlineData(0x01, "CFG ZeroReg")]
    [InlineData(0x7F, "CFG ZeroReg|FlagsLock|Debug|RomMode|IgnoreJMPs|RCWCRAM|SafeMode")]
    [InlineData(0x80, "CFG Bit7")]
    [InlineData(0xC1, "CFG ZeroReg|SafeMode|Bit7")]
    public void Disassembler_ListsTheModesThatAreOn(int value, string expected)
    {
        Assert.Equal(expected, Disassembler.Disassemble(Isa.EncodeCfg(value)));
    }

    [Fact]
    public void AllTwoHundredFiftySixValues_SurviveDisassembleThenAssemble()
    {
        for (int v = 0; v < 256; v++)
        {
            ushort word = Isa.EncodeCfg(v);
            string text = Disassembler.Disassemble(word);
            Assert.True(OnlyWord(text) == word, $"{v}: '{text}'");
        }
    }

    // ---------------- catálogo ----------------

    [Fact]
    public void Catalog_ListsEightModes_EachOneBitAndAssemblableByName()
    {
        Assert.Equal(Enumerable.Range(0, 8), InstructionCatalog.Modes.Select(m => m.Bit));
        foreach (ModeInfo mode in InstructionCatalog.Modes)
        {
            Assert.Equal(1 << mode.Bit, Isa.Decode(OnlyWord($"CFG {mode.Name}")).Imm8);
        }
    }

    // ---------------- modo bancada ----------------

    [Fact]
    public void BenchMode_CanFlipAnySingleBit_IncludingBit7()
    {
        SimulatorHost host = new(CpuVariant.Normal);
        host.SetBenchCfg(CfgMode.Reserved, true);
        host.SetBenchCfg(CfgMode.SafeMode, true);
        Assert.Equal(0xC0, host.Cpu.Cfg);
        host.SetBenchCfg(CfgMode.Reserved, false);
        Assert.Equal(0x40, host.Cpu.Cfg);
    }

    // ---------------- C e Python ----------------

    [Fact]
    public void C_CfgTakesOneImmediate_WithNamedConstants()
    {
        CompileResult r = Compile("void main() { cfg(SafeMode | ZeroReg); out(1, 1); }", SourceLanguage.C);
        Assert.True(r.Success, Describe(r));
        Assert.Equal(Isa.EncodeCfg(0x41), Assembler.Assemble(r.Assembly).Words.First(w => Isa.Decode(w).Opcode == Opcode.Cfg));
        Assert.Contains("CFG ZeroReg|SafeMode", r.Assembly);
    }

    [Fact]
    public void Python_CfgTakesOneImmediate_NumberOrNames_AndZeroTurnsAllOff()
    {
        Outcome o = Run("""
            cfg(SafeMode)
            x = inp(1)
            out(1, x + 100)
            cfg(0)
            out(1, x + 100)
            cfg(0x40 | 0x01)
            out(1, x + 100)
            """, SourceLanguage.Python, inputs: new Dictionary<int, byte> { [1] = 200 });
        Assert.Equal(new[] { 255, 44, 255 }, o.Out1);
        Assert.Equal(0x41, o.Cpu.Cfg);
    }

    [Theory]
    [InlineData("cfg(255)")]
    [InlineData("cfg(RomMode)")]
    [InlineData("cfg(FlagsLock | SafeMode)")]
    [InlineData("cfg(0x20)")]
    [InlineData("cfg(IgnoreJMPs | ZeroReg)")]
    public void Compilers_RejectValuesThatTurnOnModesTheyDependOn(string call)
    {
        CompileResult c = Compile($"void main() {{ {call}; }}", SourceLanguage.C);
        CompileResult py = Compile($"{call}\n", SourceLanguage.Python);
        Assert.False(c.Success);
        Assert.False(py.Success);
        Assert.Contains("assembly", c.Errors[0].Message);
    }

    [Theory]
    [InlineData("cfg(0)")]
    [InlineData("cfg(ZeroReg)")]
    [InlineData("cfg(Debug | SafeMode | ZeroReg)")]
    [InlineData("cfg(0x80)")]
    public void Compilers_AcceptValuesWithOnlyTheSupportedModes(string call)
    {
        Assert.True(Compile($"void main() {{ {call}; }}", SourceLanguage.C).Success);
        Assert.True(Compile($"{call}\n", SourceLanguage.Python).Success);
    }

    [Theory]
    [InlineData("cfg(6, 1)")]
    [InlineData("cfg(SafeMode, 1)")]
    [InlineData("cfg()")]
    public void Compilers_ExplainTheOldTwoArgumentForm(string call)
    {
        CompileResult c = Compile($"void main() {{ {call}; }}", SourceLanguage.C);
        Assert.False(c.Success);
        Assert.Contains("cfg(", c.Errors[0].Message);
        Assert.Contains("um único", c.Errors[0].Message);
    }

    [Fact]
    public void ModeNamesCanBeShadowedByUserVariables()
    {
        Outcome o = Run("void main() { u8 Debug = 5; out(1, Debug); cfg(0); }", SourceLanguage.C);
        Assert.Equal(new[] { 5 }, o.Out1);
        Outcome p = Run("Debug = 7\nout(1, Debug)\n", SourceLanguage.Python);
        Assert.Equal(new[] { 7 }, p.Out1);
    }

    [Fact]
    public void ConstantsBuiltFromTheModeNames_WorkInUserDefines()
    {
        Outcome o = Run("#define MODOS (ZeroReg | SafeMode)\nvoid main() { cfg(MODOS); u8 x = inp(1); out(1, x + 100); }", SourceLanguage.C,
            inputs: new Dictionary<int, byte> { [1] = 200 });
        Assert.Equal(new[] { 255 }, o.Out1);
        Assert.Equal(0x41, o.Cpu.Cfg);
    }
}
