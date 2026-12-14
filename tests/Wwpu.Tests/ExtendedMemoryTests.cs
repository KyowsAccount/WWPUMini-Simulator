using System;
using System.Collections.Generic;
using System.Linq;
using Wwpu.Core;
using Xunit;

namespace Wwpu.Tests;

/// <summary>
/// Decisões do autor de 14/12/2026: a memória de programa deixa de ter o limite de 256 palavras (PAGE guarda o byte alto
/// dos alvos de JMP/BRC) e a RAM tem tamanho escolhido (BANK escolhe a janela de 256 bytes). O padrão não muda.
/// </summary>
public sealed class ExtendedMemoryTests
{
    private static WwpuCpu Cpu(IReadOnlyList<ushort> program, SimulatorOptions? options = null)
    {
        WwpuCpu cpu = new WwpuCpu(options);
        cpu.LoadProgram(program);
        return cpu;
    }

    private static ushort[] Padded(int length, params (int At, ushort Word)[] words)
    {
        ushort[] program = new ushort[length]; // zeros = NOP
        foreach ((int at, ushort word) in words)
        {
            program[at] = word;
        }

        return program;
    }

    // ---------- PAGE: memória de programa sem limite ----------

    [Fact]
    public void Jmp_WithPage_ReachesAddressesBeyond255()
    {
        ushort[] program = Padded(400,
            (0, Isa.EncodePage(1)), (1, Isa.EncodeJmp(44)),   // 0x100 + 44 = 300
            (300, T.Ldi(1, 7)), (301, T.Hlt()));
        WwpuCpu cpu = T.RunToHalt(Cpu(program));
        Assert.Equal((7, 301), (cpu.GetRegister(1), cpu.Pc));
        Assert.Equal(512, cpu.ProgramMemorySize); // o programa de 400 palavras arredonda para 2 páginas
    }

    [Fact]
    public void Brc_WithPage_BranchesAcrossPages_OnlyWhenTaken()
    {
        ushort[] program = Padded(520,
            (0, T.Ldi(1, 0)), (1, T.Adi(1, 0)),                // ZF = 1
            (2, Isa.EncodePage(2)), (3, T.Brc(BrcCondition.Zf, 4)),   // 0x200 + 4 = 516
            (4, T.Ldi(2, 99)), (5, T.Hlt()),                   // só roda se o desvio não ocorrer
            (516, T.Ldi(3, 55)), (517, T.Hlt()));
        WwpuCpu cpu = T.RunToHalt(Cpu(program));
        Assert.Equal((0, 55), (cpu.GetRegister(2), cpu.GetRegister(3)));
    }

    [Fact]
    public void PageRegister_StaysUntilChanged_AndResetClearsIt()
    {
        ushort[] program = Padded(300,
            (0, Isa.EncodePage(1)), (1, T.Jmp(0)),             // vai para 0x100 = 256
            (256, T.Jmp(5)),                                   // sem PAGE: continua na página 1 -> 261
            (261, T.Hlt()));
        WwpuCpu cpu = T.RunToHalt(Cpu(program));
        Assert.Equal(261, cpu.Pc);
        Assert.Equal(1, cpu.Snapshot().Page);
        cpu.Reset();
        Assert.Equal(0, cpu.Snapshot().Page);
    }

    [Fact]
    public void Page_DoesNotChangeFlags_NorIsAffectedByIgnoreJmps()
    {
        ushort[] program = { T.Ldi(1, 255), T.Adi(1, 1), T.Cfg(CfgMode.IgnoreJmps), Isa.EncodePage(3), T.Hlt() };
        WwpuCpu cpu = T.RunToHalt(Cpu(program));
        Assert.Equal(3, cpu.Snapshot().Page);
        Assert.True(cpu.Flags.Of);
        Assert.True(cpu.Flags.Zf);
    }

    [Fact]
    public void StandardProgram_IsUnchanged_PageIsMaskedAndPcWrapsAt256()
    {
        ushort[] program = Padded(256, (0, Isa.EncodePage(1)), (1, T.Jmp(9)), (9, T.Hlt()));
        WwpuCpu cpu = T.RunToHalt(Cpu(program));
        Assert.Equal((9, 256), (cpu.Pc, cpu.ProgramMemorySize)); // memória de 256 palavras: o byte alto se perde

        WwpuCpu wrap = Cpu(Enumerable.Repeat(T.Nop(), 256).ToArray());
        for (int i = 0; i < 256; i++)
        {
            wrap.Step();
        }

        Assert.Equal(0, wrap.Pc);
    }

    [Fact]
    public void ProgramMemory_GrowsInPagesOf256_AndWrapsAtItsSize()
    {
        WwpuCpu cpu = Cpu(Enumerable.Repeat(T.Nop(), 600).ToArray());
        Assert.Equal(768, cpu.ProgramMemorySize);
        for (int i = 0; i < 768; i++)
        {
            cpu.Step();
        }

        Assert.Equal(0, cpu.Pc);
        Assert.Equal(T.Nop(), cpu.ReadProgramWord(599));
    }

    [Fact]
    public void ProgramMemory_Allows65536Words_AndRejectsMore()
    {
        Assert.Equal(65536, Cpu(new ushort[65536]).ProgramMemorySize);
        Assert.Throws<ArgumentException>(() => Cpu(new ushort[65537]));
    }

    // ---------- BANK: RAM com tamanho escolhido ----------

    [Fact]
    public void Ram_DefaultsTo128Bytes_AndTheBankIsMaskedAway()
    {
        WwpuCpu cpu = Cpu(new[] { Isa.EncodeBank(3), T.Ldi(1, 66), T.Str(1, 5), T.Hlt() });
        Assert.Equal(128, cpu.RamSize);
        T.RunToHalt(cpu);
        Assert.Equal(66, cpu.ReadRam(5)); // com 128 bytes o banco não tem efeito
        Assert.Equal(3, cpu.Snapshot().Bank);
    }

    [Fact]
    public void Ram_WithBanks_SelectsAWindowOf256Bytes()
    {
        WwpuCpu cpu = Cpu(new[]
        {
            Isa.EncodeBank(2), T.Ldi(1, 77), T.Str(1, 5),     // RAM[2 * 256 + 5] = 77
            Isa.EncodeBank(0), T.Lod(2, 5),                   // RAM[5] = 0
            Isa.EncodeBank(2), T.Lod(3, 5),                   // 77
            T.Hlt()
        }, new SimulatorOptions { RamSize = 1024 });
        T.RunToHalt(cpu);
        Assert.Equal((0, 77, 77), (cpu.GetRegister(2), cpu.GetRegister(3), cpu.ReadRam(517)));
    }

    [Fact]
    public void Ram_256Bytes_UsesTheFullDirectAddressField()
    {
        WwpuCpu cpu = Cpu(new[] { T.Ldi(1, 88), T.Str(1, 200), T.Hlt() }, new SimulatorOptions { RamSize = 256 });
        T.RunToHalt(cpu);
        Assert.Equal(88, cpu.ReadRam(200));
    }

    [Fact]
    public void Ram_128Bytes_IgnoresBit15OfTheDirectAddress_LikeBefore()
    {
        ushort word = (ushort)(T.Str(1, 72) | 0x8000); // bit 15 ligado: ignorado com 128 bytes
        WwpuCpu cpu = Cpu(new[] { T.Ldi(1, 5), word, T.Hlt() });
        T.RunToHalt(cpu);
        Assert.Equal(5, cpu.ReadRam(72));
    }

    [Fact]
    public void Ram_IndirectInNetwork_ComposesBankAndOut6()
    {
        WwpuCpu cpu = Cpu(new[]
        {
            T.Ldi(1, 9), T.Out(6, 1), Isa.EncodeBank(3), T.Ldi(2, 123), Isa.EncodeIndirect(Opcode.Strx, 2, 0),
            Isa.EncodeBank(0), Isa.EncodeIndirect(Opcode.Lodx, 4, 0),   // banco 0: outra célula
            T.Hlt()
        }, new SimulatorOptions { Variant = CpuVariant.Network, RamSize = 4096 });
        T.RunToHalt(cpu);
        Assert.Equal((123, 0), (cpu.ReadRam(3 * 256 + 9), cpu.GetRegister(4)));
    }

    [Fact]
    public void Ram_AddressesWrapAtTheRamSize()
    {
        WwpuCpu cpu = Cpu(new[] { Isa.EncodeBank(255), T.Ldi(1, 4), T.Str(1, 1), T.Hlt() }, new SimulatorOptions { RamSize = 1024 });
        T.RunToHalt(cpu);
        Assert.Equal(4, cpu.ReadRam(((255 << 8) | 1) & 1023)); // banco 255 com 1 KB: 255 % 4 = banco 3
    }

    [Fact]
    public void Ram_ChangingTheSizeThroughOptions_ReallocatesAndClears()
    {
        WwpuCpu cpu = new WwpuCpu();
        cpu.WriteRam(5, 9);
        cpu.Options = cpu.Options with { RamSize = 512 };
        Assert.Equal(512, cpu.RamSize);
        Assert.Equal(0, cpu.ReadRam(5));
        cpu.WriteRam(511, 3);
        Assert.Equal(3, cpu.ReadRam(511));
    }

    [Theory]
    [InlineData(100)]
    [InlineData(64)]
    [InlineData(131072)]
    [InlineData(300)]
    public void Ram_RejectsSizesThatAreNotPowersOfTwoBetween128And65536(int size)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new WwpuCpu(new SimulatorOptions { RamSize = size }));
    }

    [Fact]
    public void Snapshot_CanSkipTheMemoryArrays_ForCheapPerStepSnapshots()
    {
        WwpuCpu cpu = Cpu(new[] { T.Ldi(1, 1), T.Hlt() }, new SimulatorOptions { RamSize = 65536 });
        CpuSnapshot light = cpu.Snapshot(includeMemory: false);
        Assert.True(light.Ram.IsEmpty && light.ProgramMemory.IsEmpty);
        CpuSnapshot full = cpu.Snapshot();
        Assert.Equal((65536, 256), (full.Ram.Length, full.ProgramMemory.Length));
    }

    // ---------- Codificação ----------

    [Fact]
    public void PageAndBank_EncodeDecodeAsImmediateInstructions()
    {
        DecodedInstruction page = Isa.Decode(Isa.EncodePage(200));
        DecodedInstruction bank = Isa.Decode(Isa.EncodeBank(7));
        Assert.Equal((Opcode.Page, InstructionFormat.Imm8, (byte)200), (page.Opcode, page.Format, page.Imm8));
        Assert.Equal((Opcode.Bank, InstructionFormat.Imm8, (byte)7), (bank.Opcode, bank.Format, bank.Imm8));
        Assert.True(page.IsDefined && bank.IsDefined);
        Assert.False(Isa.Decode((ushort)25).IsDefined); // 25..31 continuam indefinidos (NOP com aviso)
    }
}
