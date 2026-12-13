using System;
using System.Linq;
using Wwpu.Core;
using Xunit;

namespace Wwpu.Tests;

/// <summary>
/// Matriz de conformidade com a especificação do autor: um teste por instrução, por flag e por modo.
/// Os programas passam pelo montador, então também exercitam a sintaxe (ordem dos campos).
/// </summary>
public sealed class SpecMatrixTests
{
    private static WwpuCpu Run(string source, CpuVariant variant = CpuVariant.Normal, Action<WwpuCpu>? setup = null)
    {
        AssemblyResult res = Assembler.Assemble(source, variant);
        Assert.True(res.Success, string.Join("; ", res.Errors.Select(e => $"L{e.Line}: {e.Message}")));
        WwpuCpu cpu = new WwpuCpu(new SimulatorOptions { Variant = variant });
        cpu.LoadProgram(res.Words);
        setup?.Invoke(cpu);
        return T.RunToHalt(cpu);
    }

    // ---------- Uma instrução por teste (NOP + 20 principais + STRX/LODX) ----------

    [Fact]
    public void Instruction_Nop_ChangesNothingButPc()
    {
        WwpuCpu cpu = Run("LDI R1, 5\nNOP\nHLT");
        Assert.Equal((5, 0, 2), (cpu.GetRegister(1), cpu.GetRegister(2), (int)cpu.Pc));
        Assert.Equal(default, cpu.Flags);
    }

    [Fact]
    public void Instruction_Add() => Assert.Equal(7, Run("LDI R1, 3\nLDI R2, 4\nADD R1, R2, R3\nHLT").GetRegister(3));

    [Fact]
    public void Instruction_Sub() => Assert.Equal(7, Run("LDI R1, 10\nLDI R2, 3\nSUB R1, R2, R3\nHLT").GetRegister(3));

    [Fact]
    public void Instruction_And() => Assert.Equal(0x30, Run("LDI R1, 0xF0\nLDI R2, 0x3C\nAND R1, R2, R3\nHLT").GetRegister(3));

    [Fact]
    public void Instruction_Or() => Assert.Equal(0xFF, Run("LDI R1, 0xF0\nLDI R2, 0x0F\nOR R1, R2, R3\nHLT").GetRegister(3));

    [Fact]
    public void Instruction_Xor() => Assert.Equal(0xF0, Run("LDI R1, 0xFF\nLDI R2, 0x0F\nXOR R1, R2, R3\nHLT").GetRegister(3));

    [Fact]
    public void Instruction_Adi() => Assert.Equal(15, Run("LDI R1, 10\nADI R1, 5\nHLT").GetRegister(1));

    [Fact]
    public void Instruction_Sui() => Assert.Equal(7, Run("LDI R1, 10\nSUI R1, 3\nHLT").GetRegister(1));

    [Fact]
    public void Instruction_Nand() => Assert.Equal(0x00, Run("LDI R1, 0xFF\nLDI R2, 0xFF\nNAND R1, R2, R3\nHLT").GetRegister(3));

    [Fact]
    public void Instruction_Nor() => Assert.Equal(0xFF, Run("LDI R1, 0\nLDI R2, 0\nNOR R1, R2, R3\nHLT").GetRegister(3));

    [Fact]
    public void Instruction_Xnor() => Assert.Equal(0xFF, Run("LDI R1, 0x55\nLDI R2, 0x55\nXNOR R1, R2, R3\nHLT").GetRegister(3));

    [Fact]
    public void Instruction_Str_WritesRam() => Assert.Equal(42, Run("LDI R1, 42\nSTR R1, [5]\nHLT").ReadRam(5));

    [Fact]
    public void Instruction_Lod_ReadsRam() =>
        Assert.Equal(42, Run("LOD R2, [5]\nHLT", setup: c => c.WriteRam(5, 42)).GetRegister(2));

    [Fact]
    public void Instruction_In_ReadsInputPortIntoWriteRegister() =>
        Assert.Equal(77, Run("IN 2, R3\nHLT", setup: c => c.SetInput(2, 77)).GetRegister(3));

    [Fact]
    public void Instruction_Out_WritesRegisterBToOutputPort() =>
        Assert.Equal(9, Run("LDI R5, 9\nOUT 4, R5\nHLT").GetOutput(4));

    [Fact]
    public void Instruction_Jmp_SkipsCode() =>
        Assert.Equal(1, Run("LDI R1, 1\nJMP fim\nLDI R1, 2\nfim: HLT").GetRegister(1));

    [Fact]
    public void Instruction_Brc_TakenAndNotTaken()
    {
        const string program = "LDI R1, {0}\nADI R1, 0\nBRC ZF, fim\nLDI R2, 9\nfim: HLT";
        Assert.Equal(0, Run(string.Format(program, 0)).GetRegister(2));
        Assert.Equal(9, Run(string.Format(program, 1)).GetRegister(2));
    }

    [Fact]
    public void Instruction_Ldi() => Assert.Equal(200, Run("LDI R4, 200\nHLT").GetRegister(4));

    [Fact]
    public void Instruction_Mov() => Assert.Equal(9, Run("LDI R1, 9\nMOV R1, R5\nHLT").GetRegister(5));

    [Fact]
    public void Instruction_Hlt_StopsAndKeepsPc()
    {
        WwpuCpu cpu = Run("HLT\nLDI R1, 5");
        Assert.True(cpu.Halted);
        Assert.Equal((0, 0), ((int)cpu.Pc, (int)cpu.GetRegister(1)));
    }

    [Fact]
    public void Instruction_Cfg_SetsAndClearsModeBits()
    {
        WwpuCpu cpu = Run("CFG ZeroReg|SafeMode\nCFG FlagsLock|Debug\nHLT");
        Assert.Equal(CfgBits.Mask(CfgMode.FlagsLock, CfgMode.Debug), cpu.Cfg); // o segundo CFG substitui o primeiro
        Assert.Equal(0, Run("CFG 255\nCFG 0\nHLT").Cfg);                    // CFG 0 desliga todos
    }

    [Fact]
    public void Instruction_Strx_And_Lodx_UseIndexFromOut6_InNetworkVariant()
    {
        WwpuCpu cpu = Run(
            "LDI R1, 10\nOUT 6, R1\nLDI R2, 33\nSTRX R2, [R0]\nLDI R3, 0\nLODX R3, [R0]\nHLT",
            CpuVariant.Network);
        Assert.Equal((33, 33), ((int)cpu.ReadRam(10), (int)cpu.GetRegister(3)));
    }

    // ---------- Uma flag por teste (liga e desliga) ----------

    private static CpuFlags FlagsAfterAdd(int a, int b) => Run($"LDI R1, {a}\nLDI R2, {b}\nADD R1, R2, R3\nHLT").Flags;

    [Fact]
    public void Flag_Of_IsTheNinthBit()
    {
        Assert.True(FlagsAfterAdd(255, 1).Of);
        Assert.False(FlagsAfterAdd(127, 1).Of);
    }

    [Fact]
    public void Flag_Zf_IsResultEqualZero()
    {
        Assert.True(FlagsAfterAdd(255, 1).Zf);
        Assert.False(FlagsAfterAdd(1, 1).Zf);
    }

    [Fact]
    public void Flag_Pf_IsBitSeven()
    {
        Assert.True(FlagsAfterAdd(127, 1).Pf);
        Assert.False(FlagsAfterAdd(1, 1).Pf);
    }

    [Fact]
    public void Flag_Nf_IsBitSevenAndNotNinthBit()
    {
        Assert.True(FlagsAfterAdd(127, 1).Nf);
        Assert.False(FlagsAfterAdd(255, 1).Nf);
        Assert.False(FlagsAfterAdd(1, 1).Nf);
    }

    [Theory]
    [InlineData("PF", 127, 1, 1, 1)]
    [InlineData("NF", 127, 1, 255, 1)]
    [InlineData("ZF", 255, 1, 1, 1)]
    [InlineData("NZF", 1, 1, 255, 1)]
    [InlineData("NOF", 127, 1, 255, 1)]
    [InlineData("OF", 255, 1, 127, 1)]
    public void Flag_BrcSelectsItsFlag(string flag, int aTrue, int bTrue, int aFalse, int bFalse)
    {
        static int Taken(string flag, int a, int b) => Run(
            $"LDI R1, {a}\nLDI R2, {b}\nADD R1, R2, R3\nBRC {flag}, taken\nLDI R4, 1\nHLT\ntaken: LDI R4, 2\nHLT").GetRegister(4);

        Assert.Equal(2, Taken(flag, aTrue, bTrue));
        Assert.Equal(1, Taken(flag, aFalse, bFalse));
    }

    // ---------- Um modo por teste ----------

    [Fact]
    public void Mode_ZeroReg_R0IsHardWired()
    {
        WwpuCpu cpu = Run("LDI R0, 9\nCFG ZeroReg\nMOV R0, R2\nLDI R0, 5\nCFG 0\nMOV R0, R3\nHLT");
        Assert.Equal((0, 9), ((int)cpu.GetRegister(2), (int)cpu.GetRegister(3)));
    }

    [Fact]
    public void Mode_FlagsLock_KeepsStoredFlags()
    {
        WwpuCpu cpu = Run("LDI R1, 255\nADI R1, 1\nCFG FlagsLock\nLDI R2, 1\nADI R2, 1\nHLT");
        Assert.Equal(2, cpu.GetRegister(2));
        Assert.True(cpu.Flags.Of && cpu.Flags.Zf);
    }

    [Fact]
    public void Mode_Debug_SetsTheBit_AndCoreKeepsStepping()
    {
        // A pausa do clock automático é da interface; o núcleo só guarda o bit e continua executando por Step.
        WwpuCpu cpu = Run("CFG Debug\nLDI R1, 7\nHLT");
        Assert.True(cpu.IsCfgOn(CfgMode.Debug));
        Assert.Equal(7, cpu.GetRegister(1));
    }

    [Fact]
    public void Mode_RomMode_RamIsReadOnly()
    {
        WwpuCpu cpu = Run("LDI R1, 5\nSTR R1, [3]\nCFG RomMode\nLDI R1, 9\nSTR R1, [3]\nLOD R2, [3]\nHLT");
        Assert.Equal((5, 5), ((int)cpu.ReadRam(3), (int)cpu.GetRegister(2)));
    }

    [Fact]
    public void Mode_IgnoreJmps_NeitherJmpNorBrcBranch()
    {
        // ADI R3,0 deixa ZF=1: sem o modo o BRC desviaria e o LDI R2 não rodaria.
        WwpuCpu cpu = Run("CFG IgnoreJMPs\nJMP a\nLDI R1, 7\na: ADI R3, 0\nBRC ZF, b\nLDI R2, 8\nb: HLT");
        Assert.Equal((7, 8), ((int)cpu.GetRegister(1), (int)cpu.GetRegister(2)));
    }

    [Fact]
    public void Mode_RcwCram_ReadsZeroAndWritesZero()
    {
        WwpuCpu cpu = Run("LDI R1, 5\nSTR R1, [3]\nCFG RCWCRAM\nLOD R2, [3]\nLDI R3, 9\nSTR R3, [3]\nHLT");
        Assert.Equal((0, 0), ((int)cpu.GetRegister(2), (int)cpu.ReadRam(3)));
    }

    [Fact]
    public void Mode_SafeMode_SaturatesAdditionCarryAt255()
    {
        Assert.Equal(255, Run("CFG SafeMode\nLDI R1, 250\nADI R1, 10\nHLT").GetRegister(1));
        Assert.Equal(4, Run("LDI R1, 250\nADI R1, 10\nHLT").GetRegister(1));
    }

    [Fact]
    public void Mode_Bit7_IsStoredWithoutEffectAndWithoutWarning()
    {
        WwpuCpu cpu = T.Cpu(T.Cfg(CfgMode.Reserved), T.Hlt());
        StepTrace trace = cpu.Step();
        Assert.Equal(0x80, cpu.Cfg);
        Assert.Empty(trace.Warnings);
    }
}
