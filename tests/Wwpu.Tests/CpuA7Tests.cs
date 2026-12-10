using System.Linq;
using Wwpu.Core;
using Xunit;

namespace Wwpu.Tests;

/// <summary>Testes obrigatórios do Anexo A7 (SPEC §9).</summary>
public sealed class CpuA7Tests
{
    [Theory] // casos 1 a 4
    [InlineData(127, 1, 128, false, true, false)]
    [InlineData(255, 1, 0, true, false, true)]
    [InlineData(250, 10, 4, true, false, false)]
    [InlineData(200, 0, 200, false, true, false)]
    public void A7_Addition_ResultAndFlags(int a, int b, int r, bool of, bool pf, bool zf)
    {
        WwpuCpu cpu = T.RunAdd(a, b);
        Assert.Equal(r, cpu.GetRegister(3));
        Assert.Equal(of, cpu.Flags.Of);
        Assert.Equal(pf, cpu.Flags.Pf);
        Assert.Equal(zf, cpu.Flags.Zf);
    }

    [Fact] // caso 5
    public void A7_SafeMode_Saturates250Plus10()
    {
        WwpuCpu cpu = T.Cpu(
            T.Cfg(CfgMode.SafeMode, true), T.Ldi(1, 250), T.Ldi(2, 10), T.Add(1, 2, 3), T.Hlt());
        cpu.Step(); // CFG SafeMode, 1
        cpu.Step(); // LDI R1, 250
        cpu.Step(); // LDI R2, 10
        StepTrace addTrace = cpu.Step(); // ADD R1, R2, R3
        cpu.Step(); // HLT

        Assert.True(cpu.Halted);
        Assert.Equal(255, cpu.GetRegister(3));
        Assert.True(cpu.Flags.Of);   // flags do resultado bruto (4): OF=1, PF=0, ZF=0
        Assert.False(cpu.Flags.Pf);
        Assert.False(cpu.Flags.Zf);

        Assert.NotNull(addTrace.Alu);
        Assert.Equal(260, addTrace.Alu.RawResult);
        Assert.Equal(4, addTrace.Alu.ByteResult);
        Assert.Equal(255, addTrace.Alu.WrittenByte);
        Assert.True(addTrace.Alu.Saturated);
        Assert.True(addTrace.Alu.FlagsUpdated);
    }

    [Fact] // caso 6
    public void A7_FlagsLock_KeepsStoredFlags()
    {
        WwpuCpu cpu = T.RunToHalt(T.Cpu(
            T.Ldi(1, 255), T.Ldi(2, 1), T.Add(1, 2, 3),   // OF=1, ZF=1
            T.Cfg(CfgMode.FlagsLock, true),
            T.Ldi(4, 100), T.Ldi(5, 20), T.Add(4, 5, 6),  // 120: OF=0, ZF=0, PF=0 se atualizasse
            T.Hlt()));
        Assert.Equal(120, cpu.GetRegister(6));
        Assert.True(cpu.Flags.Of);
        Assert.True(cpu.Flags.Zf);
        Assert.False(cpu.Flags.Pf);
    }

    [Fact] // caso 7
    public void A7_RomMode_PreservesRamContent()
    {
        WwpuCpu cpu = T.RunToHalt(T.Cpu(
            T.Ldi(1, 5), T.Str(1, 10),
            T.Cfg(CfgMode.RomMode, true),
            T.Ldi(1, 9), T.Str(1, 10), T.Lod(2, 10), T.Hlt()));
        Assert.Equal(5, cpu.ReadRam(10));
        Assert.Equal(5, cpu.GetRegister(2));
    }

    [Fact] // caso 8
    public void A7_RcwCram_ReadsZeroAndWritesZero()
    {
        WwpuCpu cpu = T.Cpu(
            T.Cfg(CfgMode.RcwCram, true),
            T.Lod(1, 10),
            T.Ldi(2, 3), T.Str(2, 11),
            T.Hlt());
        cpu.WriteRam(10, 7);
        cpu.WriteRam(11, 9);
        T.RunToHalt(cpu);
        Assert.Equal(0, cpu.GetRegister(1));  // leitura devolve 0
        Assert.Equal(0, cpu.ReadRam(11));     // gravou 0
        Assert.Equal(7, cpu.ReadRam(10));     // leitura não apaga a célula
    }

    [Fact] // caso 9
    public void A7_ZeroReg_ReadsZeroButKeepsStoredByte()
    {
        WwpuCpu cpu = T.RunToHalt(T.Cpu(
            T.Ldi(0, 9),
            T.Cfg(CfgMode.ZeroReg, true), T.Mov(0, 1),
            T.Cfg(CfgMode.ZeroReg, false), T.Mov(0, 2),
            T.Hlt()));
        Assert.Equal(0, cpu.GetRegister(1));
        Assert.Equal(9, cpu.GetRegister(2));
    }

    [Fact] // caso 10
    public void A7_IgnoreJmps_NoBranchHappens()
    {
        ushort[] body =
        {
            T.Ldi(1, 0),
            T.Adi(1, 0),                   // ZF=1
            T.Brc(BrcCondition.Zf, 10),
            T.Jmp(10),
            T.Hlt(),                        // 4: fall-through
        };
        ushort[] withIgnore = new ushort[] { T.Cfg(CfgMode.IgnoreJmps, true) }.Concat(body).ToArray().PadWithHltAt(10);
        WwpuCpu ignored = T.RunToHalt(T.Cpu(withIgnore));
        Assert.Equal(5, ignored.Pc); // HLT em 5 (após o CFG)

        WwpuCpu normal = T.RunToHalt(T.Cpu(body.PadWithHltAt(10)));
        Assert.Equal(10, normal.Pc); // sem a trava, BRC desvia para o HLT em 10
    }

    [Fact] // caso 11
    public void A7_InAndOut_WithSameSelectorUseDifferentBanks()
    {
        WwpuCpu cpu = T.Cpu(T.In(3, 1), T.Ldi(2, 55), T.Out(3, 2), T.Hlt());
        cpu.SetInput(3, 77);
        T.RunToHalt(cpu);
        Assert.Equal(77, cpu.GetRegister(1)); // IN leu o banco de entrada
        Assert.Equal(55, cpu.GetOutput(3));   // OUT escreveu o banco de saída
        Assert.Equal(77, cpu.GetInput(3));    // entrada intacta
    }

    [Theory] // caso 12
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(200)]
    public void A7_PortComesFromSelectorField_NotRegisterContent(int contentOfR3)
    {
        WwpuCpu cpu = T.Cpu(T.Ldi(3, contentOfR3), T.Ldi(2, 55), T.Out(3, 2), T.In(3, 4), T.Hlt());
        cpu.SetInput(3, 88);
        cpu.SetInput(5, 99);
        T.RunToHalt(cpu);
        Assert.Equal(55, cpu.GetOutput(3));
        Assert.Equal(88, cpu.GetRegister(4));
        for (int port = 1; port <= 6; port++)
        {
            if (port != 3)
            {
                Assert.Equal(0, cpu.GetOutput(port));
            }
        }
    }

    [Fact] // caso 13
    public void A7_NandNorXnor_AreEightBit()
    {
        WwpuCpu cpu = T.RunToHalt(T.Cpu(
            T.Ldi(1, 0xFF), T.Ldi(2, 0x00),
            T.Alu(Opcode.Nand, 1, 1, 3),   // 0xFF,0xFF -> 0x00
            T.Alu(Opcode.Nor, 2, 2, 4),    // 0,0 -> 0xFF
            T.Alu(Opcode.Xnor, 1, 1, 5),   // 0xFF,0xFF -> 0xFF
            T.Hlt()));
        Assert.Equal(0x00, cpu.GetRegister(3));
        Assert.Equal(0xFF, cpu.GetRegister(4));
        Assert.Equal(0xFF, cpu.GetRegister(5));
    }

    [Fact] // caso 14
    public void A7_LdiThenAdi_GivesEleven()
    {
        WwpuCpu cpu = T.RunToHalt(T.Cpu(T.Ldi(1, 10), T.Adi(1, 1), T.Hlt()));
        Assert.Equal(11, cpu.GetRegister(1));
    }

    [Fact] // caso 15
    public void A7_ReportExampleProgram()
    {
        WwpuCpu cpu = T.RunAdd(127, 1);
        Assert.True(cpu.Halted);
        Assert.Equal(128, cpu.GetRegister(3));
        Assert.False(cpu.Flags.Of);
        Assert.True(cpu.Flags.Pf);
        Assert.False(cpu.Flags.Zf);
    }
}

internal static class ProgramExtensions
{
    /// <summary>Preenche com NOP até <paramref name="hltAt"/> e coloca HLT nesse endereço (para testes de desvio).</summary>
    public static ushort[] PadWithHltAt(this ushort[] program, int hltAt)
    {
        ushort[] result = new ushort[hltAt + 1];
        for (int i = 0; i < program.Length; i++)
        {
            result[i] = program[i];
        }

        result[hltAt] = T.Hlt();
        return result;
    }
}
