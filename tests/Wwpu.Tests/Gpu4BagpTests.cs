using System;
using System.IO;
using Wwpu.Core;
using Xunit;

namespace Wwpu.Tests;

public sealed class Gpu4BagpTests
{
    [Fact]
    public void CommandTable_Default_Has14CommandsInOrderAndProvisionalFlag()
    {
        GpuCommandTable table = GpuCommandTable.Default;
        Assert.True(table.IsProvisional);

        string[] expectedNames =
        {
            "DRW", "CHR", "NMB", "MBS", "MBC", "CSC", "CSB",
            "CCH", "CCB", "CNB", "PXD", "NMD", "CEV", "PND"
        };

        for (int i = 0; i < expectedNames.Length; i++)
        {
            byte code = (byte)(i + 1);
            (GpuCommandKind kind, string name) = table.Resolve(code);
            Assert.Equal((GpuCommandKind)code, kind);
            Assert.Equal(expectedNames[i], name);
        }
    }

    [Fact]
    public void CommandTable_LoadsRepoGpuCommandsJson_AndSupportsCustomRemappingAndPntAlias()
    {
        string repoJsonPath = FindRepoFile("godot", "gpu_commands.json");
        GpuCommandTable fromRepo = GpuCommandTable.LoadFromJson(File.ReadAllText(repoJsonPath));
        Assert.True(fromRepo.IsProvisional);
        Assert.Equal((GpuCommandKind.Drw, "DRW"), fromRepo.Resolve(1));
        Assert.Equal((GpuCommandKind.Pnd, "PND"), fromRepo.Resolve(14));

        const string customJson = """
            {
              "provisional": false,
              "commands": [
                { "code": 2, "name": "PNT" },
                { "code": 5, "name": "DRW" }
              ]
            }
            """;
        GpuCommandTable custom = GpuCommandTable.LoadFromJson(customJson);
        Assert.False(custom.IsProvisional);
        Assert.Equal((GpuCommandKind.Pnd, "PNT"), custom.Resolve(2));
        Assert.Equal((GpuCommandKind.Drw, "DRW"), custom.Resolve(5));
        Assert.Equal(GpuCommandKind.Unknown, custom.Resolve(1).Kind);
    }

    [Fact]
    public void Pnd_And_Mbs_SeparateVideoBufferFromScreen()
    {
        Gpu4Bagp gpu = new Gpu4Bagp();
        gpu.Execute(14, rawX0: 3, rawY0: 5, rawX1: 0, rawY1: 0); // PND

        Assert.True(gpu.GetVideoBufferPixel(3, 5));
        Assert.False(gpu.GetScreenPixel(3, 5));

        gpu.Execute(4, 0, 0, 0, 0); // MBS
        Assert.True(gpu.GetScreenPixel(3, 5));
        Assert.True(gpu.GetVideoBufferPixel(3, 5));
    }

    [Fact]
    public void Drw_Bresenham_HorizontalVerticalDiagonalSteepAndSinglePoint()
    {
        Gpu4Bagp gpu = new Gpu4Bagp();

        // Horizontal (2,1) -> (6,1)
        gpu.Execute(1, rawX0: 2, rawY0: 1, rawX1: 6, rawY1: 1);
        for (int x = 2; x <= 6; x++)
        {
            Assert.True(gpu.GetVideoBufferPixel(x, 1));
        }

        // Vertical reversa (10,12) -> (10,8)
        gpu.Execute(7, 0, 0, 0, 0); // CSB
        gpu.Execute(1, rawX0: 10, rawY0: 12, rawX1: 10, rawY1: 8);
        for (int y = 8; y <= 12; y++)
        {
            Assert.True(gpu.GetVideoBufferPixel(10, y));
        }

        // Diagonal (0,0) -> (5,5)
        gpu.Execute(7, 0, 0, 0, 0);
        gpu.Execute(1, rawX0: 0, rawY0: 0, rawX1: 5, rawY1: 5);
        for (int i = 0; i <= 5; i++)
        {
            Assert.True(gpu.GetVideoBufferPixel(i, i));
        }

        // Inclinada reversa (15,2) -> (0,10) => deve acender exatamente max(15,8)+1 = 16 pixels incluindo pontas
        gpu.Execute(7, 0, 0, 0, 0);
        gpu.Execute(1, rawX0: 15, rawY0: 2, rawX1: 0, rawY1: 10);
        Assert.True(gpu.GetVideoBufferPixel(15, 2));
        Assert.True(gpu.GetVideoBufferPixel(0, 10));
        int lit = 0;
        foreach (bool p in gpu.VideoBufferPixels)
        {
            if (p) lit++;
        }

        Assert.Equal(16, lit);

        // Ponto único (7,7) -> (7,7)
        gpu.Execute(7, 0, 0, 0, 0);
        gpu.Execute(1, rawX0: 7, rawY0: 7, rawX1: 7, rawY1: 7);
        Assert.True(gpu.GetVideoBufferPixel(7, 7));
    }

    [Fact]
    public void Csc_Csb_Cev_ClearExpectedTargets()
    {
        Gpu4Bagp gpu = new Gpu4Bagp();
        gpu.Execute(14, 1, 1, 0, 0); // PND -> buffer(1,1)
        gpu.Execute(4, 0, 0, 0, 0);  // MBS -> screen(1,1)
        gpu.Execute(14, 2, 2, 0, 0); // PND -> buffer(2,2)

        // CSC limpa apenas a tela
        gpu.Execute(6, 0, 0, 0, 0);
        Assert.False(gpu.GetScreenPixel(1, 1));
        Assert.True(gpu.GetVideoBufferPixel(2, 2));

        // MBS + CSB limpa apenas o buffer
        gpu.Execute(4, 0, 0, 0, 0);
        gpu.Execute(7, 0, 0, 0, 0);
        Assert.True(gpu.GetScreenPixel(2, 2));
        Assert.False(gpu.GetVideoBufferPixel(2, 2));

        // CEV limpa tudo (incluindo stubs)
        gpu.Execute(2, 4, 5, 0, 0); // CHR stub
        gpu.Execute(5, 0, 0, 0, 0); // MBC stub
        gpu.Execute(3, 9, 0, 1, 0); // NMB stub
        gpu.Execute(13, 0, 0, 0, 0); // CEV
        Assert.False(gpu.GetScreenPixel(2, 2));
        Assert.Equal(string.Empty, gpu.CharBufferText);
        Assert.Equal(string.Empty, gpu.CharDisplayText);
        Assert.Null(gpu.NumberDisplayValue);
    }

    [Fact]
    public void Pxd_ReturnsPixelFromVideoBufferIntoIn1_AndMasksCoordinates()
    {
        const string source = """
            ; x0=3 (OUT3), y0=12 (OUT5), com bits altos que devem ser mascarados (& 0xF)
            LDI R1, 0xF3
            OUT R1, 3
            LDI R2, 0xAC
            OUT R2, 5
            LDI R3, 14      ; PND
            OUT R3, 6
            LDI R4, 11      ; PXD
            OUT R4, 6
            IN  R5, 1       ; deve ler 1
            LDI R1, 4       ; x0=4 (apagado)
            OUT R1, 3
            OUT R4, 6       ; PXD
            IN  R6, 1       ; deve ler 0
            HLT
            """;

        AssemblyResult asm = Assembler.Assemble(source, CpuVariant.Gpu);
        Assert.True(asm.Success);

        WwpuCpu cpu = new WwpuCpu(new SimulatorOptions { Variant = CpuVariant.Gpu });
        cpu.LoadProgram(asm.Words);
        T.RunToHalt(cpu);

        Assert.True(cpu.Gpu.GetVideoBufferPixel(3, 12));
        Assert.False(cpu.Gpu.GetScreenPixel(3, 12));
        Assert.Equal(1, cpu.GetRegister(5));
        Assert.Equal(0, cpu.GetRegister(6));
    }

    [Theory]
    [InlineData(2, "CHR")]
    [InlineData(3, "NMB")]
    [InlineData(5, "MBC")]
    [InlineData(8, "CCH")]
    [InlineData(9, "CCB")]
    [InlineData(10, "CNB")]
    [InlineData(12, "NMD")]
    public void StubCommands_FlagIsStubAndEmitWarning(int code, string expectedName)
    {
        WwpuCpu cpu = new WwpuCpu(new SimulatorOptions { Variant = CpuVariant.Gpu });
        cpu.LoadProgram(new[]
        {
            T.Ldi(1, code),
            T.Out(6, 1),
            T.Hlt()
        });

        cpu.Step();
        StepTrace trace = cpu.Step();

        Assert.NotNull(trace.Gpu);
        Assert.True(trace.Gpu!.IsStub);
        Assert.Equal(expectedName, trace.Gpu.Name);
        Assert.Contains(trace.Warnings, w => w.Contains("stub", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(CpuVariant.Normal)]
    [InlineData(CpuVariant.Network)]
    public void Out6_OutsideGpuVariant_DoesNotTriggerGpuOrOverwriteIn1(CpuVariant variant)
    {
        WwpuCpu cpu = new WwpuCpu(new SimulatorOptions { Variant = variant });
        cpu.SetInput(1, 0x5A);
        cpu.LoadProgram(new[]
        {
            T.Ldi(1, 3), T.Out(3, 1),
            T.Ldi(2, 4), T.Out(5, 2),
            T.Ldi(3, 14), T.Out(6, 3), // PND se fosse GPU
            T.Ldi(4, 11), T.Out(6, 4), // PXD se fosse GPU
            T.Hlt()
        });

        StepTrace? pndTrace = null;
        while (!cpu.Halted)
        {
            StepTrace t = cpu.Step();
            if (t.Port is { Direction: PortDirection.Output, Port: 6 })
            {
                pndTrace = t;
            }
        }

        Assert.NotNull(pndTrace);
        Assert.Null(pndTrace!.Gpu);
        Assert.False(cpu.Gpu.GetVideoBufferPixel(3, 4));
        Assert.Equal(0x5A, cpu.GetInput(1));
    }

    [Fact]
    public void Reset_ClearsGpuBuffersAndState()
    {
        WwpuCpu cpu = new WwpuCpu(new SimulatorOptions { Variant = CpuVariant.Gpu });
        cpu.LoadProgram(new[]
        {
            T.Ldi(1, 5), T.Out(3, 1),
            T.Ldi(2, 6), T.Out(5, 2),
            T.Ldi(3, 14), T.Out(6, 3), // PND
            T.Ldi(4, 4), T.Out(6, 4),  // MBS
            T.Hlt()
        });

        T.RunToHalt(cpu);
        Assert.True(cpu.Gpu.GetScreenPixel(5, 6));

        cpu.Reset();
        Assert.False(cpu.Gpu.GetScreenPixel(5, 6));
        Assert.False(cpu.Gpu.GetVideoBufferPixel(5, 6));
        Assert.Null(cpu.Gpu.LastEvent);
    }

    private static string FindRepoFile(params string[] relativeParts)
    {
        DirectoryInfo? dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "WwpuMiniSimulator.sln")))
            {
                return Path.Combine(new[] { dir.FullName }.Concat(relativeParts));
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Não foi possível localizar a raiz do repositório (WwpuMiniSimulator.sln).");
    }
}

internal static class PathArrayExtensions
{
    public static string[] Concat(this string[] head, string[] tail)
    {
        string[] combined = new string[head.Length + tail.Length];
        head.CopyTo(combined, 0);
        tail.CopyTo(combined, head.Length);
        return combined;
    }
}
