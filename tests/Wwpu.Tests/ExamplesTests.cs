using System;
using System.IO;
using System.Linq;
using Wwpu.Core;
using Xunit;

namespace Wwpu.Tests;

/// <summary>Executa todos os programas da pasta examples/ e valida regressões de D1–D3.</summary>
public sealed class ExamplesTests
{
    [Fact]
    public void Example01_Contador_CountsTo10AndOutputsToPort1()
    {
        WwpuCpu cpu = AssembleAndRun("01_contador.asm");
        Assert.True(cpu.Halted);
        Assert.Equal(10, cpu.GetRegister(1));
        Assert.Equal(10, cpu.GetOutput(1));
    }

    [Fact]
    public void Example02_SomaComOverflow_CoversWrapAndSafeMode()
    {
        WwpuCpu cpu = AssembleAndRun("02_soma_com_overflow.asm");
        Assert.True(cpu.Halted);
        Assert.Equal(128, cpu.GetRegister(3));
        Assert.Equal(0, cpu.GetRegister(4));
        Assert.Equal(4, cpu.GetRegister(5));
        Assert.Equal(255, cpu.GetRegister(6));
        Assert.Equal(128, cpu.ReadRam(0));
        Assert.Equal(0, cpu.ReadRam(1));
        Assert.Equal(4, cpu.ReadRam(2));
        Assert.Equal(255, cpu.ReadRam(3));
        Assert.True(cpu.Flags.Of);
    }

    [Fact]
    public void Example03_LoopComBrc_Sums1To10Equals55()
    {
        WwpuCpu cpu = AssembleAndRun("03_loop_com_brc.asm");
        Assert.True(cpu.Halted);
        Assert.Equal(0, cpu.GetRegister(1));
        Assert.Equal(55, cpu.GetRegister(2));
        Assert.Equal(55, cpu.ReadRam(0));
        Assert.Equal(55, cpu.GetOutput(1));
    }

    [Fact]
    public void Example04_UsoDeCfg_VerifiesZeroRegFlagsLockRomModeIgnoreJmps()
    {
        WwpuCpu cpu = AssembleAndRun("04_uso_de_cfg.asm");
        Assert.True(cpu.Halted);
        Assert.Equal(0, cpu.GetRegister(1));
        Assert.Equal(9, cpu.GetRegister(2));
        Assert.Equal(30, cpu.GetRegister(4));
        Assert.Equal(77, cpu.GetRegister(6));
        Assert.Equal(42, cpu.GetRegister(7));
        Assert.Equal(77, cpu.ReadRam(5));
        Assert.Equal(255, cpu.ReadRam(9)); // ZeroReg|SafeMode num único CFG
        Assert.Equal(0, cpu.Cfg);          // o último CFG 0 desligou tudo
        Assert.True(cpu.Flags.Of);
        Assert.True(cpu.Flags.Zf);
    }

    [Fact]
    public void Example05_TesteDePortas_ReadsInputsAndWritesOutputs()
    {
        WwpuCpu cpu = new WwpuCpu();
        AssemblyResult res = Assembler.Assemble(ReadExample("05_teste_de_portas.asm"), CpuVariant.Normal);
        Assert.True(res.Success);
        cpu.LoadProgram(res.Words);
        cpu.SetInput(1, 20);
        cpu.SetInput(2, 7);
        T.RunToHalt(cpu);

        Assert.True(cpu.Halted);
        Assert.Equal(20, cpu.GetOutput(1));
        Assert.Equal(27, cpu.GetOutput(2));
        Assert.Equal(20 ^ 7, cpu.GetOutput(3));
    }

    [Fact]
    public void Example06_Gpu4BagpDemo_DrawsDiagonalPointAndReadsPxd()
    {
        WwpuCpu cpu = AssembleAndRun("06_gpu_4bagp_demo.asm", CpuVariant.Gpu);
        Assert.True(cpu.Halted);
        Assert.True(cpu.Gpu.GetScreenPixel(0, 0));
        Assert.True(cpu.Gpu.GetScreenPixel(15, 15));
        Assert.True(cpu.Gpu.GetScreenPixel(2, 10));
        Assert.Equal(1, cpu.GetRegister(6));
    }

    [Fact]
    public void Example07_NetworkIndireto_TransfersViaPort6StrxLodx()
    {
        WwpuCpu cpu = AssembleAndRun("07_network_indireto.asm", CpuVariant.Network);
        Assert.True(cpu.Halted);
        Assert.Equal(21, cpu.ReadRam(10));
        Assert.Equal(34, cpu.ReadRam(11));
        Assert.Equal(55, cpu.GetRegister(5));
    }

    [Theory]
    [InlineData(3, 0)]
    [InlineData(31, 5)]
    [InlineData(58, 9)]
    [InlineData(100, 15)]
    [InlineData(0, 255)]     // menor que todos
    [InlineData(4, 255)]     // entre dois valores
    [InlineData(101, 255)]   // maior que todos
    [InlineData(127, 255)]
    public void Example08_BinarySearch_FindsIndexOrReports255(int target, int expectedOutput)
    {
        AssemblyResult res = Assembler.Assemble(ReadExample("08_busca_binaria.asm"), CpuVariant.Network);
        Assert.True(res.Success, string.Join("; ", res.Errors.Select(e => $"L{e.Line}: {e.Message}")));

        WwpuCpu cpu = new WwpuCpu(new SimulatorOptions { Variant = CpuVariant.Network });
        cpu.LoadProgram(res.Words);
        cpu.SetInput(1, (byte)target);
        T.RunToHalt(cpu, maxSteps: 2000);

        Assert.True(cpu.Halted);
        Assert.Equal(expectedOutput, cpu.GetOutput(1));
    }

    [Fact]
    public void Regressions_AuditoriaM2_D1_D2_D3()
    {
        // D1: UndefinedOpcodeActsAsNop=false mantém PC na instrução indefinida
        WwpuCpu cpuD1 = T.Cpu(new SimulatorOptions { UndefinedOpcodeActsAsNop = false }, T.Nop(), 0xFFFF);
        cpuD1.Step();
        StepTrace haltTrace = cpuD1.Step();
        Assert.True(cpuD1.Halted);
        Assert.Equal(1, cpuD1.Pc);
        Assert.Equal(1, haltTrace.PcAfter);

        // D2: a captura em R0 aparece como R0Latched = true no StepTrace
        WwpuCpu cpuD2 = T.Cpu(T.Ldi(2, 42));
        StepTrace traceD2 = cpuD2.Step();
        Assert.True(traceD2.RegisterWrite!.R0Latched);
        Assert.Equal(42, cpuD2.GetRegister(0));

        // D3: .define com 0x80000000..0xFFFFFFFF é rejeitado por ser negativo/estouro em int32
        AssemblyResult badDefine = Assembler.Assemble(".define NEG 0xFFFFFFFF\nHLT");
        Assert.False(badDefine.Success);
        Assert.Contains(badDefine.Errors, e => e.Line == 1);
    }

    [Fact]
    public void Integration_CollatzSequence_ProducesExpectedOutputs()
    {
        const string source = """
            IN  1, R1
            LDI R7, 1
        loop:
            OUT 1, R1
            SUB R1, R7, R2
            BRC ZF, fim
            AND R1, R7, R2
            BRC ZF, par
            ADD R1, R1, R2
            ADD R2, R1, R1
            ADI R1, 1
            JMP loop
        par:
            LDI R2, 0
        div2:
            SUI R1, 2
            ADI R2, 1
            AND R1, R1, R1
            BRC NZF, div2
            MOV R2, R1
            JMP loop
        fim:
            HLT
        """;

        AssemblyResult res = Assembler.Assemble(source, CpuVariant.Normal);
        Assert.True(res.Success);
        Assert.Empty(res.Warnings);

        WwpuCpu cpu = new WwpuCpu();
        cpu.LoadProgram(res.Words);
        cpu.SetInput(1, 6);

        System.Collections.Generic.List<byte> outputs = new System.Collections.Generic.List<byte>();
        for (int i = 0; i < 500 && !cpu.Halted; i++)
        {
            StepTrace trace = cpu.Step();
            if (trace.Port is { Direction: PortDirection.Output, Port: 1, Valid: true } p)
            {
                outputs.Add(p.Value);
            }
        }

        Assert.True(cpu.Halted);
        Assert.Equal(new byte[] { 6, 3, 10, 5, 16, 8, 4, 2, 1 }, outputs);
    }

    [Theory]
    [InlineData("01_multiplicacao.asm", CpuVariant.Normal, 42, 0)]
    [InlineData("02_overflow.asm", CpuVariant.Normal, 44, 255)]
    [InlineData("03_fibonacci.asm", CpuVariant.Normal, 55, 89)]
    [InlineData("04_entradas.asm", CpuVariant.Normal, 27, 19, 20, 7)]
    [InlineData("04_entradas.asm", CpuVariant.Normal, 0, 254, 255, 1)]
    [InlineData("05_debug.asm", CpuVariant.Normal, 41, 42)]
    [InlineData("06_gpu_x.asm", CpuVariant.Gpu, 32, 224)]
    [InlineData("07_network.asm", CpuVariant.Network, 165, 90)]
    public void Kit_ConfereSaidas(string fileName, CpuVariant variant, int out1, int out2,
        byte in1 = 0, byte in2 = 0)
    {
        AssemblyResult program = Assembler.Assemble(ReadExample(Path.Combine("kit", fileName)), variant);
        Assert.True(program.Success, string.Join("; ", program.Errors));
        Assert.Empty(program.Warnings);
        WwpuCpu cpu = new WwpuCpu(new SimulatorOptions { Variant = variant });
        cpu.LoadProgram(program.Words);
        cpu.SetInput(1, in1);
        cpu.SetInput(2, in2);
        T.RunToHalt(cpu, maxSteps: 4000);

        Assert.True(cpu.Halted);
        Assert.Equal(out1, cpu.GetOutput(1));
        Assert.Equal(out2, cpu.GetOutput(2));
        if (variant == CpuVariant.Gpu)
        {
            for (int y = 0; y < 16; y++)
            {
                for (int x = 0; x < 16; x++)
                {
                    Assert.Equal(x == y || x + y == 15, cpu.Gpu.GetScreenPixel(x, y));
                }
            }
        }
        if (variant == CpuVariant.Network)
        {
            Assert.Equal(165, cpu.ReadRam(5));
        }
    }

    private static WwpuCpu AssembleAndRun(string fileName, CpuVariant variant = CpuVariant.Normal)
    {
        AssemblyResult res = Assembler.Assemble(ReadExample(fileName), variant);
        Assert.True(res.Success, $"Falha ao montar {fileName}: {string.Join("; ", res.Errors)}");
        Assert.Empty(res.Warnings);

        WwpuCpu cpu = new WwpuCpu(new SimulatorOptions { Variant = variant });
        cpu.LoadProgram(res.Words);
        T.RunToHalt(cpu);
        return cpu;
    }

    private static string ReadExample(string fileName)
    {
        DirectoryInfo? dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "WwpuMiniSimulator.sln")))
            {
                return File.ReadAllText(Path.Combine(dir.FullName, "examples", fileName));
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Raiz do repositório não encontrada.");
    }
}
