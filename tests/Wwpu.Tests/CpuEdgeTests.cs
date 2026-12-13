using System.Linq;
using Wwpu.Core;
using Xunit;

namespace Wwpu.Tests;

/// <summary>Bordas das hipóteses B2–B10 (docs/DECISOES.md) e do contrato de StepTrace.</summary>
public sealed class CpuEdgeTests
{
    // ---------- B2/B3: PC, HLT, Reset ----------

    [Fact]
    public void Pc_WrapsFrom255To0()
    {
        WwpuCpu cpu = new WwpuCpu();
        for (int i = 0; i < 256; i++)
        {
            cpu.Step();
        }

        Assert.Equal(0, cpu.Pc);
        Assert.Equal(256, cpu.Instructions);
    }

    [Fact]
    public void Hlt_StopsCpuKeepsPcAndStepIsNoOp()
    {
        WwpuCpu cpu = T.Cpu(T.Nop(), T.Hlt(), T.Ldi(1, 9));
        cpu.Step();
        StepTrace hlt = cpu.Step();
        Assert.True(cpu.Halted);
        Assert.True(hlt.HaltedAfter);
        Assert.Equal(1, cpu.Pc);

        long cycles = cpu.Cycles;
        StepTrace after = cpu.Step();
        Assert.False(after.Executed);
        Assert.NotEmpty(after.Warnings);
        Assert.Equal(cycles, cpu.Cycles);
        Assert.Equal(1, cpu.Pc);
        Assert.Equal(0, cpu.GetRegister(1));
    }

    [Fact]
    public void Reset_ClearsStateButKeepsProgram()
    {
        WwpuCpu cpu = T.Cpu(T.Ldi(1, 9), T.Cfg(CfgMode.SafeMode, true), T.Hlt());
        cpu.SetInput(1, 5);
        cpu.WriteRam(3, 3);
        T.RunToHalt(cpu);
        cpu.Reset();

        Assert.False(cpu.Halted);
        Assert.Equal(0, cpu.Pc);
        Assert.Equal(0, cpu.GetRegister(1));
        Assert.Equal(0, cpu.Cfg);
        Assert.Equal(0, cpu.ReadRam(3));
        Assert.Equal(0, cpu.GetInput(1));
        Assert.Equal(default, cpu.Flags);
        Assert.Equal(0, cpu.Cycles);
        Assert.Equal(T.Ldi(1, 9), cpu.ReadProgramWord(0));
    }

    [Fact]
    public void LoadProgram_RejectsMoreThan256Words()
    {
        WwpuCpu cpu = new WwpuCpu();
        Assert.Throws<System.ArgumentException>(() => cpu.LoadProgram(new ushort[257]));
    }

    [Fact]
    public void UnusedInstructionBits_AreIgnoredByEveryFormat()
    {
        // Autor: "cada instrução lê a parte desejada". Bits fora dos campos usados não podem mudar o resultado.
        (ushort Clean, ushort Dirty)[] pairs =
        {
            (T.Add(1, 2, 3), (ushort)(T.Add(1, 2, 3) | 0xC000)),
            (T.Str(1, 5), (ushort)(T.Str(1, 5) | 0x8000)),
            (T.Lod(4, 5), (ushort)(T.Lod(4, 5) | 0x8000)),
            (T.Out(1, 2), (ushort)(T.Out(1, 2) | 0xF800)),
            (T.In(1, 3), (ushort)(T.In(1, 3) | 0xC700)),
            (T.Mov(1, 3), (ushort)(T.Mov(1, 3) | 0xC700)),
            (T.Jmp(9), (ushort)(T.Jmp(9) | 0x00E0)),
            (T.Cfg(CfgMode.SafeMode, true), (ushort)(T.Cfg(CfgMode.SafeMode, true) | 0xFE00)),
            (T.Hlt(), (ushort)(T.Hlt() | 0xFFE0)),
            (T.Nop(), (ushort)(T.Nop() | 0xFFE0)),
        };

        static string Run(ushort word)
        {
            WwpuCpu cpu = T.Cpu(T.Ldi(1, 5), T.Ldi(2, 6), word, T.Hlt());
            cpu.SetInput(1, 77);
            cpu.WriteRam(5, 33);
            for (int i = 0; i < 3; i++)
            {
                cpu.Step();
            }

            CpuSnapshot s = cpu.Snapshot();
            return $"{s.Pc}|{string.Join(',', s.Registers)}|{string.Join(',', s.Ram.Take(8))}|{string.Join(',', s.Outputs)}|{s.Cfg}|{s.Halted}|{s.Flags}";
        }

        foreach ((ushort clean, ushort dirty) in pairs)
        {
            Assert.Equal(Run(clean), Run(dirty));
        }
    }

    [Fact]
    public void Network_Out1With255_ClearsNetworkInputs_OnlyInNetworkVariant()
    {
        // Autor (12/12/2026): na rede, escrever 255 na saída 1 limpa as entradas (1 = usuário, 2 = rede).
        ushort[] program = { T.Ldi(1, 255), T.Out(1, 1), T.Hlt() };

        WwpuCpu net = T.Cpu(new SimulatorOptions { Variant = CpuVariant.Network }, program);
        net.SetInput(1, 5);
        net.SetInput(2, 6);
        net.SetInput(3, 7);
        T.RunToHalt(net);
        Assert.Equal((0, 0, 7), (net.GetInput(1), net.GetInput(2), net.GetInput(3)));

        WwpuCpu normal = T.Cpu(program);
        normal.SetInput(1, 5);
        normal.SetInput(2, 6);
        T.RunToHalt(normal);
        Assert.Equal((5, 6), (normal.GetInput(1), normal.GetInput(2)));

        WwpuCpu other = T.Cpu(new SimulatorOptions { Variant = CpuVariant.Network }, T.Ldi(1, 254), T.Out(1, 1), T.Hlt());
        other.SetInput(1, 5);
        T.RunToHalt(other);
        Assert.Equal(5, other.GetInput(1));
    }

    // ---------- B2: BRC / JMP ----------

    [Fact]
    public void Brc_TakenAndNotTaken()
    {
        WwpuCpu taken = T.RunToHalt(T.Cpu(T.Ldi(1, 0), T.Adi(1, 0), T.Brc(BrcCondition.Zf, 4), T.Ldi(2, 1), T.Hlt()));
        Assert.Equal(0, taken.GetRegister(2));

        WwpuCpu notTaken = T.RunToHalt(T.Cpu(T.Ldi(1, 1), T.Adi(1, 0), T.Brc(BrcCondition.Zf, 4), T.Ldi(2, 1), T.Hlt()));
        Assert.Equal(1, notTaken.GetRegister(2));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    public void Brc_ReservedConditionNeverBranches(int selector)
    {
        WwpuCpu cpu = T.RunToHalt(T.Cpu(Isa.EncodeBrc(selector, 3), T.Ldi(1, 1), T.Hlt(), T.Hlt()));
        Assert.Equal(1, cpu.GetRegister(1));
    }

    [Fact]
    public void Jmp_TraceReportsBranchTaken()
    {
        WwpuCpu cpu = T.Cpu(T.Jmp(9));
        StepTrace trace = cpu.Step();
        Assert.True(trace.BranchTaken);
        Assert.Equal(0, trace.PcBefore);
        Assert.Equal(9, trace.PcAfter);
    }

    // ---------- B4: flags e SafeMode ----------

    [Fact]
    public void NonAluInstructions_PreserveFlags()
    {
        WwpuCpu cpu = T.Cpu(
            T.Ldi(1, 255), T.Ldi(2, 1), T.Add(1, 2, 3),        // OF=1, ZF=1
            T.Ldi(4, 7), T.Mov(4, 5), T.Str(4, 1), T.Lod(6, 1),
            T.In(1, 7), T.Out(2, 4), T.Cfg(CfgMode.Debug, true), T.Nop(), T.Hlt());
        T.RunToHalt(cpu);
        Assert.True(cpu.Flags.Of);
        Assert.True(cpu.Flags.Zf);
    }

    [Fact]
    public void SafeMode_SaturatesOnlyAdditionCarry_NotSubtractionNorInvertingLogic()
    {
        // O 9º bit fica sempre ligado em SUB/SUI/NAND/NOR/XNOR; a saturação só vale para ADD/ADI com carry real.
        WwpuCpu cpu = T.RunToHalt(T.Cpu(
            T.Cfg(CfgMode.SafeMode, true), T.Ldi(1, 3), T.Ldi(2, 10), T.Sub(1, 2, 3),
            T.Alu(Opcode.Nand, 2, 2, 4), T.Sui(1, 1), T.Hlt()));
        Assert.Equal(249, cpu.GetRegister(3));
        Assert.Equal(245, cpu.GetRegister(4));
        Assert.Equal(2, cpu.GetRegister(1));
        Assert.True(cpu.Flags.Of);
    }

    [Fact]
    public void SafeMode_FlagsCanObserveSaturatedValue()
    {
        SimulatorOptions options = new SimulatorOptions { SafeModeFlagsUseRawResult = false };
        WwpuCpu cpu = T.RunToHalt(T.Cpu(options,
            T.Cfg(CfgMode.SafeMode, true), T.Ldi(1, 255), T.Ldi(2, 1), T.Add(1, 2, 3), T.Hlt()));
        Assert.Equal(255, cpu.GetRegister(3));
        Assert.False(cpu.Flags.Zf); // bruto seria ZF=1
        Assert.True(cpu.Flags.Pf);
    }

    [Fact]
    public void SafeMode_WithFlagsLock_StillSaturatesButKeepsFlags()
    {
        WwpuCpu cpu = T.RunToHalt(T.Cpu(
            T.Cfg(CfgMode.SafeMode, true), T.Cfg(CfgMode.FlagsLock, true),
            T.Ldi(1, 250), T.Ldi(2, 10), T.Add(1, 2, 3), T.Hlt()));
        Assert.Equal(255, cpu.GetRegister(3));
        Assert.Equal(default, cpu.Flags);
    }

    // ---------- B5: ZeroReg e R0 ----------

    [Fact]
    public void ZeroReg_IgnoresWritesToR0_AndTraceMarksIt()
    {
        WwpuCpu cpu = T.Cpu(T.Cfg(CfgMode.ZeroReg, true), T.Ldi(0, 9), T.Hlt());
        cpu.Step();
        StepTrace ldi = cpu.Step();
        Assert.False(ldi.RegisterWrite!.Applied);
        Assert.Equal(0, cpu.GetRegister(0));
    }

    [Fact]
    public void ZeroReg_ForcedZeroReadIsReportedInTrace()
    {
        WwpuCpu cpu = T.Cpu(T.Ldi(0, 9), T.Cfg(CfgMode.ZeroReg, true), T.Mov(0, 1));
        cpu.Step();
        cpu.Step();
        StepTrace mov = cpu.Step();
        RegisterRead read = Assert.Single(mov.RegisterReads);
        Assert.True(read.ForcedZero);
        Assert.Equal(0, read.Value);
    }

    [Fact]
    public void R0_WithZeroRegOff_CapturesEveryRegisterFileWrite()
    {
        // Autor (12/12/2026): com ZeroReg desligado, toda escrita no banco de registradores também vai para R0.
        WwpuCpu cpu = T.Cpu(
            T.Ldi(1, 42), T.Add(1, 1, 2), T.Adi(2, 1), T.Mov(1, 4), T.Lod(5, 3), T.In(1, 6), T.Hlt());
        cpu.WriteRam(3, 7);
        cpu.SetInput(1, 9);
        byte[] expectedR0 = { 42, 84, 85, 42, 7, 9 };
        foreach (byte expected in expectedR0)
        {
            cpu.Step();
            Assert.Equal(expected, cpu.GetRegister(0));
        }
    }

    [Fact]
    public void R0_WithZeroRegOn_IsHardWired_NeitherCapturesNorReadsNorWrites()
    {
        WwpuCpu cpu = T.RunToHalt(T.Cpu(
            T.Ldi(0, 9), T.Cfg(CfgMode.ZeroReg, true),
            T.Ldi(1, 42), T.Ldi(0, 5), T.Mov(0, 2),
            T.Cfg(CfgMode.ZeroReg, false), T.Mov(0, 3), T.Hlt()));
        Assert.Equal(0, cpu.GetRegister(2)); // leitura forçada a 0 enquanto bloqueado
        Assert.Equal(9, cpu.GetRegister(3)); // byte guardado em R0 permaneceu (nada o capturou nem o escreveu)
    }

    // ---------- B6: RAM modes ----------

    [Fact]
    public void RomMode_PlusRcwCram_BlocksWriteAndReadsZero()
    {
        WwpuCpu cpu = T.Cpu(
            T.Cfg(CfgMode.RomMode, true), T.Cfg(CfgMode.RcwCram, true),
            T.Ldi(1, 9), T.Str(1, 4), T.Lod(2, 4), T.Hlt());
        cpu.WriteRam(4, 6);
        T.RunToHalt(cpu);
        Assert.Equal(6, cpu.ReadRam(4)); // escrita bloqueada (não gravou 0)
        Assert.Equal(0, cpu.GetRegister(2));
    }

    [Fact]
    public void RomMode_PlusRcwCram_CanBeConfiguredToWriteZero()
    {
        SimulatorOptions options = new SimulatorOptions { RomModeOverridesRcwCramWrite = false };
        WwpuCpu cpu = T.Cpu(options,
            T.Cfg(CfgMode.RomMode, true), T.Cfg(CfgMode.RcwCram, true), T.Ldi(1, 9), T.Str(1, 4), T.Hlt());
        cpu.WriteRam(4, 6);
        T.RunToHalt(cpu);
        Assert.Equal(0, cpu.ReadRam(4));
    }

    [Fact]
    public void RcwCram_ReadClearOptionClearsCell()
    {
        SimulatorOptions options = new SimulatorOptions { RcwCramReadClearsCell = true };
        WwpuCpu cpu = T.Cpu(options, T.Cfg(CfgMode.RcwCram, true), T.Lod(1, 4), T.Hlt());
        cpu.WriteRam(4, 6);
        T.RunToHalt(cpu);
        Assert.Equal(0, cpu.ReadRam(4));
    }

    // ---------- B7: portas inválidas ----------

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    [InlineData(7)]
    public void In_InvalidPort_ReadsZeroWithWarning(int port)
    {
        WwpuCpu cpu = T.Cpu(T.Ldi(1, 5), T.In(port, 1), T.Hlt());
        cpu.Step();
        StepTrace trace = cpu.Step();
        Assert.Equal(0, cpu.GetRegister(1));
        Assert.NotEmpty(trace.Warnings);
        Assert.False(trace.Port!.Valid);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    public void Out_InvalidPort_IsIgnoredWithWarning(int port)
    {
        WwpuCpu cpu = T.Cpu(T.Ldi(1, 5), T.Out(port, 1), T.Hlt());
        cpu.Step();
        StepTrace trace = cpu.Step();
        Assert.NotEmpty(trace.Warnings);
        for (int p = 1; p <= 6; p++)
        {
            Assert.Equal(0, cpu.GetOutput(p));
        }
    }

    // ---------- B10: Network ----------

    [Fact]
    public void Strx_Lodx_Port6Mode_UsesLastValueWrittenToOut6()
    {
        SimulatorOptions options = new SimulatorOptions { Variant = CpuVariant.Network };
        WwpuCpu cpu = T.RunToHalt(T.Cpu(options,
            T.Ldi(1, 20), T.Out(6, 1),                      // OUT 6 = 20 (índice de RAM)
            T.Ldi(2, 99), Isa.EncodeIndirect(Opcode.Strx, 2, 0),
            Isa.EncodeIndirect(Opcode.Lodx, 3, 0), T.Hlt()));
        Assert.Equal(99, cpu.ReadRam(20));
        Assert.Equal(99, cpu.GetRegister(3));
    }

    [Fact]
    public void Strx_Lodx_RegisterMode_UsesRj_AndMasksHighAddresses()
    {
        SimulatorOptions options = new SimulatorOptions
        {
            Variant = CpuVariant.Network,
            IndirectMode = IndirectAddressMode.Register
        };
        WwpuCpu cpu = T.RunToHalt(T.Cpu(options,
            T.Ldi(1, 128 + 5), T.Ldi(2, 77),
            Isa.EncodeIndirect(Opcode.Strx, 2, 1),          // RAM[(133) & 0x7F = 5] = 77
            Isa.EncodeIndirect(Opcode.Lodx, 3, 1), T.Hlt()));
        Assert.Equal(77, cpu.ReadRam(5));
        Assert.Equal(77, cpu.GetRegister(3));
    }

    [Fact]
    public void Strx_RespectsRomMode()
    {
        SimulatorOptions options = new SimulatorOptions
        {
            Variant = CpuVariant.Network,
            IndirectMode = IndirectAddressMode.Register
        };
        WwpuCpu cpu = T.Cpu(options,
            T.Cfg(CfgMode.RomMode, true), T.Ldi(1, 3), T.Ldi(2, 8), Isa.EncodeIndirect(Opcode.Strx, 2, 1), T.Hlt());
        T.RunToHalt(cpu);
        Assert.Equal(0, cpu.ReadRam(3));
    }

    [Theory]
    [InlineData(CpuVariant.Normal)]
    [InlineData(CpuVariant.Gpu)]
    public void StrxLodx_OutsideNetworkVariant_ActAsNopWithWarning(CpuVariant variant)
    {
        SimulatorOptions options = new SimulatorOptions { Variant = variant };
        WwpuCpu cpu = T.Cpu(options, Isa.EncodeIndirect(Opcode.Strx, 1, 2));
        StepTrace trace = cpu.Step();
        Assert.NotEmpty(trace.Warnings);
        Assert.Equal(1, cpu.Pc);
        Assert.Null(trace.Ram);
    }

    // ---------- Opcodes indefinidos / CFG reservado ----------

    [Fact]
    public void UndefinedOpcode_ActsAsNopWithWarning()
    {
        WwpuCpu cpu = T.Cpu(0xFFFF, T.Hlt());
        StepTrace trace = cpu.Step();
        Assert.Equal(1, cpu.Pc);
        Assert.False(cpu.Halted);
        Assert.NotEmpty(trace.Warnings);
        Assert.Equal("???", trace.Decoded.Mnemonic);
    }

    [Fact]
    public void UndefinedOpcode_CanHaltWhenOptionDisabled()
    {
        SimulatorOptions options = new SimulatorOptions { UndefinedOpcodeActsAsNop = false };
        WwpuCpu cpu = T.Cpu(options, 0xFFFF);
        cpu.Step();
        Assert.True(cpu.Halted);
    }

    [Fact]
    public void Cfg_ReservedBitSevenHasNoEffect()
    {
        WwpuCpu cpu = T.Cpu(Isa.EncodeCfg(7, true));
        StepTrace trace = cpu.Step();
        Assert.Equal(0, cpu.Cfg);
        Assert.NotEmpty(trace.Warnings);
    }

    [Fact]
    public void Cfg_TogglesIndividualBits()
    {
        WwpuCpu cpu = T.RunToHalt(T.Cpu(
            T.Cfg(CfgMode.ZeroReg, true), T.Cfg(CfgMode.SafeMode, true), T.Cfg(CfgMode.ZeroReg, false), T.Hlt()));
        Assert.False(cpu.IsCfgOn(CfgMode.ZeroReg));
        Assert.True(cpu.IsCfgOn(CfgMode.SafeMode));
        Assert.Equal(0b0100_0000, cpu.Cfg);
    }

    // ---------- StepTrace ----------

    [Fact]
    public void StepTrace_CapturesAluDetails()
    {
        WwpuCpu cpu = T.Cpu(T.Ldi(1, 250), T.Ldi(2, 10), T.Add(1, 2, 3));
        cpu.Step();
        cpu.Step();
        StepTrace trace = cpu.Step();

        Assert.Equal(3, trace.Cycle);
        Assert.Equal(2, trace.PcBefore);
        Assert.Equal(3, trace.PcAfter);
        Assert.Equal(T.Add(1, 2, 3), trace.Word);
        Assert.Equal(Opcode.Add, trace.Decoded.Opcode);
        Assert.Equal(new AluTrace(Opcode.Add, 250, 10, 260, 4, 4, false, true), trace.Alu);
        Assert.Equal(new RegisterWrite(3, 4, true, R0Latched: true), trace.RegisterWrite);
        Assert.Equal(new[] { 1, 2 }, trace.RegisterReads.Select(r => r.Index).ToArray());
        Assert.Equal(default, trace.FlagsBefore);
        Assert.True(trace.FlagsAfter.Of);
    }

    [Fact]
    public void StepTrace_CapturesRamAndPortAccess()
    {
        WwpuCpu cpu = T.Cpu(T.Ldi(1, 7), T.Str(1, 12), T.Lod(2, 12), T.Out(4, 2));
        cpu.Step();
        StepTrace str = cpu.Step();
        StepTrace lod = cpu.Step();
        StepTrace output = cpu.Step();

        Assert.Equal(new RamAccess(RamAccessKind.Write, 12, 7, 7, true, false), str.Ram);
        Assert.Equal(new RamAccess(RamAccessKind.Read, 12, 7, 7, false, false), lod.Ram);
        Assert.Equal(new PortAccess(PortDirection.Output, 4, 7, true), output.Port);
    }

    [Fact]
    public void Snapshot_IsACopy()
    {
        WwpuCpu cpu = T.Cpu(T.Ldi(1, 5), T.Hlt());
        cpu.Step();
        CpuSnapshot snapshot = cpu.Snapshot();
        cpu.Step();
        cpu.SetRegister(1, 99);

        Assert.Equal(5, snapshot.Registers[1]);
        Assert.Equal(1, snapshot.Pc);
        Assert.False(snapshot.Halted);
        Assert.Equal(256, snapshot.ProgramMemory.Length);
        Assert.Equal(128, snapshot.Ram.Length);
    }
}
