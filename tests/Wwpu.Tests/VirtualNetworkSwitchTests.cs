using Wwpu.Core;
using Xunit;

namespace Wwpu.Tests;

public sealed class VirtualNetworkSwitchTests
{
    [Fact]
    public void TwoCpus_ExchangeIndirectRamBytesOverSwitch_AndEchoPlusOne()
    {
        // Nó 0: lê RAM[10] com OUT6+LODX, envia para Nó 1 (OUT2=1, OUT1=valor), aguarda resposta e grava em RAM[11]
        const string node0Source = """
            LDI R1, 10
            OUT R1, 6
            LODX R2, [R0]       ; R2 = 30
            LDI R3, 1
            OUT R3, 2           ; destino = Nó 1
            OUT R2, 1           ; TX = 30
        wait_echo:
            IN  R4, 2
            AND R4, R4, R4
            BRC ZF, wait_echo
            IN  R5, 1           ; lê resposta (31)
            LDI R1, 11
            OUT R1, 6
            STRX R5, [R0]       ; RAM[11] = 31
            HLT
        """;

        // Nó 1: aguarda pacote em IN2/IN1, guarda na própria RAM[4], soma 1 e devolve para Nó 0
        const string node1Source = """
        wait_rx:
            IN  R1, 2
            AND R1, R1, R1
            BRC ZF, wait_rx
            IN  R2, 1           ; R2 = 30
            LDI R3, 4
            OUT R3, 6
            STRX R2, [R0]       ; RAM_nó1[4] = 30
            ADI R2, 1           ; 31
            LDI R4, 0
            OUT R4, 2           ; destino = Nó 0
            OUT R2, 1           ; TX = 31
            HLT
        """;

        AssemblyResult asm0 = Assembler.Assemble(node0Source, CpuVariant.Network);
        AssemblyResult asm1 = Assembler.Assemble(node1Source, CpuVariant.Network);
        Assert.True(asm0.Success);
        Assert.True(asm1.Success);

        WwpuCpu cpu0 = new WwpuCpu(new SimulatorOptions { Variant = CpuVariant.Network });
        WwpuCpu cpu1 = new WwpuCpu(new SimulatorOptions { Variant = CpuVariant.Network });
        cpu0.LoadProgram(asm0.Words);
        cpu1.LoadProgram(asm1.Words);
        cpu0.WriteRam(10, 30);

        VirtualNetworkSwitch sw = new VirtualNetworkSwitch(nodeCount: 2);
        sw.AttachCpu(0, cpu0);
        sw.AttachCpu(1, cpu1);

        for (int step = 0; step < 50 && (!cpu0.Halted || !cpu1.Halted); step++)
        {
            if (!cpu0.Halted)
            {
                sw.ProcessTrace(0, cpu0.Step());
            }

            if (!cpu1.Halted)
            {
                sw.ProcessTrace(1, cpu1.Step());
            }
        }

        Assert.True(cpu0.Halted);
        Assert.True(cpu1.Halted);
        Assert.Equal(30, cpu1.ReadRam(4));
        Assert.Equal(31, cpu0.ReadRam(11));
        Assert.Equal(2, sw.Packets.Count);
        Assert.All(sw.Packets, p => Assert.False(p.Dropped));
    }

    [Fact]
    public void FifoQueue_DeliversMultiplePacketsInOrder_AndUpdatesIn2Count()
    {
        WwpuCpu cpu0 = new WwpuCpu(new SimulatorOptions { Variant = CpuVariant.Network });
        VirtualNetworkSwitch sw = new VirtualNetworkSwitch(nodeCount: 2);
        sw.AttachCpu(0, cpu0);

        sw.InjectPacket(1, 0, 0xA1, cycle: 1);
        sw.InjectPacket(1, 0, 0xB2, cycle: 2);

        Assert.Equal(2, sw.GetRxQueueCount(0));
        Assert.Equal(0xA1, cpu0.GetInput(1));
        Assert.Equal(0b0010_0011, cpu0.GetInput(2)); // count=2 (bits 7..4), from=1 (bits 2..1), ready=1 (bit 0)

        cpu0.LoadProgram(new[] { T.In(1, 1), T.In(1, 2), T.Hlt() });
        sw.ProcessTrace(0, cpu0.Step()); // lê 0xA1 e consome cabeça
        Assert.Equal(0xA1, cpu0.GetRegister(1));
        Assert.Equal(0xB2, cpu0.GetInput(1));
        Assert.Equal(0b0001_0011, cpu0.GetInput(2)); // count=1

        sw.ProcessTrace(0, cpu0.Step()); // lê 0xB2 e esvazia fila
        Assert.Equal(0xB2, cpu0.GetRegister(2));
        Assert.Equal(0, cpu0.GetInput(1));
        Assert.Equal(0, cpu0.GetInput(2));
    }

    [Fact]
    public void Broadcast_DeliversToAllOtherNodes_AndLoopbackRoutesToSelf()
    {
        WwpuCpu cpu0 = new WwpuCpu(new SimulatorOptions { Variant = CpuVariant.Network });
        WwpuCpu cpu1 = new WwpuCpu(new SimulatorOptions { Variant = CpuVariant.Network });
        WwpuCpu cpu2 = new WwpuCpu(new SimulatorOptions { Variant = CpuVariant.Network });

        VirtualNetworkSwitch sw = new VirtualNetworkSwitch(nodeCount: 3);
        sw.AttachCpu(0, cpu0);
        sw.AttachCpu(1, cpu1);
        sw.AttachCpu(2, cpu2);

        sw.InjectPacket(0, VirtualNetworkSwitch.BroadcastAddress, 0x77, cycle: 5);
        Assert.Equal(0, sw.GetRxQueueCount(0));
        Assert.Equal(0x77, cpu1.GetInput(1));
        Assert.Equal(0x77, cpu2.GetInput(1));

        sw.LoopbackEnabled = true;
        cpu0.LoadProgram(new[] { T.Ldi(1, 0), T.Out(2, 1), T.Ldi(2, 0x55), T.Out(1, 2), T.Hlt() });
        while (!cpu0.Halted)
        {
            sw.ProcessTrace(0, cpu0.Step());
        }

        Assert.Equal(0x55, cpu0.GetInput(1));
    }

    [Fact]
    public void AutoEchoPeer_EchoesReceivedPacketBackToSender()
    {
        WwpuCpu cpu0 = new WwpuCpu(new SimulatorOptions { Variant = CpuVariant.Network });
        VirtualNetworkSwitch sw = new VirtualNetworkSwitch(nodeCount: 2) { AutoEchoPeer = true };
        sw.AttachCpu(0, cpu0);

        cpu0.LoadProgram(new[] { T.Ldi(1, 1), T.Out(2, 1), T.Ldi(2, 99), T.Out(1, 2), T.Hlt() });
        while (!cpu0.Halted)
        {
            StepTrace trace = cpu0.Step();
            sw.ProcessTrace(0, trace);
            sw.PumpAutoEcho(1, trace.Cycle);
        }

        Assert.Equal(99, cpu0.GetInput(1));
        Assert.Equal(0, sw.GetRxQueueCount(1));
    }

    [Fact]
    public void AutoEchoPeer_ConsumesItsOwnLoopbackOnceAndEchoesOtherSenders()
    {
        VirtualNetworkSwitch sw = new VirtualNetworkSwitch { AutoEchoPeer = true, LoopbackEnabled = true };
        sw.InjectPacket(1, 1, 0x33);
        sw.InjectPacket(0, 1, 0x42);

        sw.PumpAutoEcho(1);

        Assert.Equal(0, sw.GetRxQueueCount(1));
        Assert.Equal(1, sw.GetRxQueueCount(0));
        Assert.Equal(3, sw.Packets.Count);
        Assert.Equal(0x42, sw.Packets[^1].Payload);
    }

    [Theory]
    [InlineData(CpuVariant.Normal)]
    [InlineData(CpuVariant.Gpu)]
    public void Switch_DoesNotOverwriteInputsOutsideNetwork(CpuVariant variant)
    {
        WwpuCpu cpu = new WwpuCpu(new SimulatorOptions { Variant = variant });
        cpu.SetInput(1, 0x11);
        cpu.SetInput(2, 0x22);
        VirtualNetworkSwitch sw = new VirtualNetworkSwitch();
        sw.AttachCpu(0, cpu);
        sw.InjectPacket(1, 0, 0xAA);
        cpu.LoadProgram(new[] { T.In(1, 3), T.In(2, 4) });
        cpu.Step();
        cpu.Step();

        Assert.Equal(0x11, cpu.GetRegister(3));
        Assert.Equal(0x22, cpu.GetRegister(4));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(256)]
    public void InjectPacket_OutOfRangeTargetCannotBecomeBroadcastOrNodeZero(int target)
    {
        VirtualNetworkSwitch sw = new VirtualNetworkSwitch();
        sw.InjectPacket(1, target, 0x55);
        Assert.Equal(0, sw.GetRxQueueCount(0));
        NetworkPacket packet = Assert.Single(sw.Packets);
        Assert.True(packet.Dropped);
        Assert.Equal(target, packet.ToNode);
    }

    [Fact]
    public void OverflowQueue_And_DisabledSwitch_AreHandledSafely()
    {
        VirtualNetworkSwitch sw = new VirtualNetworkSwitch(nodeCount: 2);
        for (int i = 0; i < VirtualNetworkSwitch.MaxQueuePerNode + 2; i++)
        {
            sw.InjectPacket(1, 0, (byte)i);
        }

        Assert.Equal(VirtualNetworkSwitch.MaxQueuePerNode, sw.GetRxQueueCount(0));
        Assert.True(sw.Packets[^1].Dropped);
        Assert.True(sw.Packets[^2].Dropped);

        sw.Reset();
        Assert.Empty(sw.Packets);
        Assert.Equal(0, sw.GetRxQueueCount(0));

        // Switch desligado não sobrescreve IN 1 nem registra pacotes
        WwpuCpu cpu = new WwpuCpu(new SimulatorOptions { Variant = CpuVariant.Network });
        cpu.SetInput(1, 0x33);
        sw.Enabled = false;
        sw.AttachCpu(0, cpu);
        sw.InjectPacket(1, 0, 0xAA);
        Assert.Equal(0, sw.GetRxQueueCount(0));
        cpu.LoadProgram(new[] { T.Ldi(1, 1), T.Out(2, 1), T.Ldi(2, 0x99), T.Out(1, 2), T.Hlt() });
        while (!cpu.Halted)
        {
            sw.ProcessTrace(0, cpu.Step());
        }

        Assert.Equal(0x33, cpu.GetInput(1));
        Assert.Empty(sw.Packets);
    }

    [Fact]
    public void RegisterIndirectMode_WithOut6Switch_WorksWithoutConflict()
    {
        WwpuCpu cpu = new WwpuCpu(new SimulatorOptions
        {
            Variant = CpuVariant.Network,
            IndirectMode = IndirectAddressMode.Register
        });
        VirtualNetworkSwitch sw = new VirtualNetworkSwitch(nodeCount: 2);
        sw.AttachCpu(0, cpu);

        cpu.LoadProgram(new[]
        {
            T.Ldi(1, 15),
            T.Ldi(2, 88),
            Isa.EncodeIndirect(Opcode.Strx, 2, 1), // RAM[R1=15] = 88
            T.Ldi(3, 1),
            T.Out(2, 3),
            T.Out(1, 2), // envia R2 (88) para Nó 1
            Isa.EncodeIndirect(Opcode.Lodx, 4, 1),
            T.Hlt()
        });

        while (!cpu.Halted)
        {
            sw.ProcessTrace(0, cpu.Step());
        }

        Assert.Equal(88, cpu.ReadRam(15));
        Assert.Equal(88, cpu.GetRegister(4));
        Assert.Equal(1, sw.GetRxQueueCount(1));
    }
}
