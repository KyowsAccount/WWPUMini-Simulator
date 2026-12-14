using System;
using System.Linq;
using Wwpu.Core;
using Xunit;

namespace Wwpu.Tests;

/// <summary>
/// O modelo da GPU como o autor descreveu (14/12/2026): três operandos generalizados (Clear, Move Buffer e Display)
/// cujo alvo é definido pela própria instrução; só o display de número não tem buffer; as instruções sem prefixo C
/// (clear) ou M (move) escrevem no buffer; DRW é Bresenham e MBS puxa o buffer para a tela.
/// </summary>
public sealed class GpuCommandModelTests
{
    private static GpuExecutionResult Run(Gpu4Bagp gpu, string name, byte x0 = 0, byte y0 = 0, byte x1 = 0, byte y1 = 0)
    {
        byte code = (byte)Enum.Parse<GpuCommandKind>(name, ignoreCase: true);
        return gpu.Execute(code, x0, y0, x1, y1);
    }

    [Fact]
    public void Catalog_HasTheFourteenCommandsInTheAuthorsOrder_WithTheOperandNamedByThePrefix()
    {
        string[] order = { "DRW", "CHR", "NMB", "MBS", "MBC", "CSC", "CSB", "CCH", "CCB", "CNB", "PXD", "NMD", "CEV", "PND" };
        Assert.Equal(order, GpuCommandCatalog.All.Select(c => c.Name));

        foreach (GpuCommandInfo c in GpuCommandCatalog.All)
        {
            if (c.Name[0] == 'C' && c.Name != "CHR")  // CHR é o C de Character, não de Clear
            {
                Assert.Equal(GpuOperand.Clear, c.Operand);
            }
            else if (c.Name[0] == 'M')
            {
                Assert.Equal(GpuOperand.MoveBuffer, c.Operand);
            }
            else
            {
                Assert.NotEqual(GpuOperand.Clear, c.Operand);
                Assert.NotEqual(GpuOperand.MoveBuffer, c.Operand);
            }
        }

        // sem prefixo C nem M: escrevem no buffer (DRW, PND, CHR); NMB vai direto ao display (número não tem buffer)
        Assert.All(new[] { "DRW", "PND", "CHR" }, n => Assert.Equal(GpuOperand.WriteBuffer, GpuCommandCatalog.Find(n).Operand));
        Assert.Equal(GpuOperand.Display, GpuCommandCatalog.Find("NMB").Operand);
        Assert.All(new[] { "PXD", "NMD" }, n => Assert.Equal(GpuOperand.Read, GpuCommandCatalog.Find(n).Operand));
    }

    [Fact]
    public void Catalog_OnlyTheNumberDisplayHasNoBuffer()
    {
        Assert.Equal(GpuTarget.Number, GpuCommandCatalog.Find("NMB").Target);
        Assert.Equal(GpuTarget.Number, GpuCommandCatalog.Find("CNB").Target);
        Assert.Equal(GpuTarget.Number, GpuCommandCatalog.Find("NMD").Target);
        Assert.Equal(GpuTarget.Video, GpuCommandCatalog.Find("MBS").Target);
        Assert.Equal(GpuTarget.Char, GpuCommandCatalog.Find("MBC").Target);
        Assert.Equal(GpuTarget.Everything, GpuCommandCatalog.Find("CEV").Target);
    }

    [Theory]
    [InlineData("MBC")]
    [InlineData("CCH")]
    [InlineData("CCB")]
    [InlineData("CNB")]
    public void CommandsWithNoOperandFormatToDecide_AreNotStubsAndRaiseNoWarning(string name)
    {
        GpuExecutionResult r = Run(new Gpu4Bagp(), name);
        Assert.False(r.Event.IsStub);
        Assert.Null(r.Warning);
    }

    [Theory]
    [InlineData("CHR")]
    [InlineData("NMB")]
    [InlineData("NMD")]
    public void CommandsWhoseOperandFormatIsStillOpen_StayProvisional(string name)
    {
        GpuExecutionResult r = Run(new Gpu4Bagp(), name);
        Assert.True(r.Event.IsStub);
        Assert.NotNull(r.Warning);
    }

    [Fact]
    public void Chr_TakesTheAsciiCodeFromX1X0_ShowsQuestionMarkOutsideTheVisibleRange_AndScrollsAtSixteen()
    {
        Gpu4Bagp gpu = new Gpu4Bagp();
        Run(gpu, "CHR", x0: 0x8, x1: 0x4);                     // 0x48 = 'H'
        Run(gpu, "CHR", x0: 0x9, x1: 0x6);                     // 0x69 = 'i'
        Run(gpu, "CHR", x0: 0x7, x1: 0x0);                     // 0x07: não visível
        Assert.Equal("Hi?", gpu.CharBufferText);

        for (int i = 0; i < 20; i++)
        {
            Run(gpu, "CHR", x0: 0x1, x1: 0x4);                 // 'A'
        }

        Assert.Equal(16, gpu.CharBufferText.Length);
        Assert.Equal(new string('A', 16), gpu.CharBufferText);  // o mais antigo sai
    }

    [Fact]
    public void CharacterPath_BufferThenDisplay_AndEachClearTouchesOnlyItsTarget()
    {
        Gpu4Bagp gpu = new Gpu4Bagp();
        Run(gpu, "CHR", 4, 1);                                // escreve no buffer de caracteres...
        Assert.NotEqual(string.Empty, gpu.CharBufferText);
        Assert.Equal(string.Empty, gpu.CharDisplayText);       // ...e o display só muda com MBC

        Run(gpu, "MBC");
        string shown = gpu.CharDisplayText;
        Assert.Equal(gpu.CharBufferText, shown);
        Assert.NotEqual(string.Empty, gpu.CharBufferText);     // MBC copia: o buffer continua (o CCB existe para limpá-lo)

        Run(gpu, "CCB");                                      // limpa só o buffer
        Assert.Equal(string.Empty, gpu.CharBufferText);
        Assert.Equal(shown, gpu.CharDisplayText);

        Run(gpu, "CHR", 2, 1);
        Run(gpu, "CCH");                                      // limpa só o display
        Assert.Equal(string.Empty, gpu.CharDisplayText);
        Assert.NotEqual(string.Empty, gpu.CharBufferText);
    }

    [Fact]
    public void NumberDisplay_HasNoBuffer_NmbShowsAtOnce_CnbClears_NmdReads()
    {
        Gpu4Bagp gpu = new Gpu4Bagp();
        Run(gpu, "NMB", x0: 5, x1: 2);                         // sem MBC/MBS: aparece na hora
        Assert.Equal(0x25, gpu.NumberDisplayValue);
        Assert.Equal((byte)0x25, Run(gpu, "NMD").Event.ReturnValue);

        Run(gpu, "MBS");                                       // mover o vídeo não mexe no número
        Run(gpu, "MBC");                                       // nem mover o buffer de caracteres
        Assert.Equal(0x25, gpu.NumberDisplayValue);

        Run(gpu, "CSC");                                       // limpar a tela não limpa o número
        Run(gpu, "CCH");
        Assert.Equal(0x25, gpu.NumberDisplayValue);

        Run(gpu, "CNB");
        Assert.Null(gpu.NumberDisplayValue);
    }

    [Fact]
    public void VideoPath_DrawGoesToTheBuffer_MbsPullsItToTheScreen_AndTheBufferStays()
    {
        Gpu4Bagp gpu = new Gpu4Bagp();
        Run(gpu, "DRW", 1, 1, 5, 3);                           // Bresenham (1,1) -> (5,3)
        Assert.Equal(5, Enumerable.Range(0, 256).Count(i => gpu.GetVideoBufferPixel(i % 16, i / 16)));
        // pelo pseudocódigo da SPEC §7: dx=4, dy=-2, e=2 -> (1,1) (2,2) (3,2) (4,3) (5,3)
        int[,] line = { { 1, 1 }, { 2, 2 }, { 3, 2 }, { 4, 3 }, { 5, 3 } };
        for (int i = 0; i < line.GetLength(0); i++)
        {
            Assert.True(gpu.GetVideoBufferPixel(line[i, 0], line[i, 1]));
            Assert.False(gpu.GetScreenPixel(line[i, 0], line[i, 1]));
        }

        Run(gpu, "MBS");
        for (int i = 0; i < line.GetLength(0); i++)
        {
            Assert.True(gpu.GetScreenPixel(line[i, 0], line[i, 1]));
            Assert.True(gpu.GetVideoBufferPixel(line[i, 0], line[i, 1]));
        }
    }

    [Fact]
    public void Roles_AreDescribedForTheUser()
    {
        string mbs = GpuCommandCatalog.Describe(GpuCommandKind.Mbs);
        Assert.Contains("Move Buffer", mbs);
        Assert.Contains("vídeo", mbs);
        Assert.Contains("Clear", GpuCommandCatalog.Describe(GpuCommandKind.Ccb));
        Assert.Contains("buffer de caracteres", GpuCommandCatalog.Describe(GpuCommandKind.Ccb));
        Assert.Contains("sem buffer", GpuCommandCatalog.Describe(GpuCommandKind.Nmb));
        Assert.Contains("Bresenham", GpuCommandCatalog.Find("DRW").Summary);
    }
}
