using System.Linq;
using Wwpu.Compiler;
using Wwpu.Core;
using Xunit;
using static Wwpu.Tests.CompilerHarness;

namespace Wwpu.Tests;

/// <summary>print/puts/printf, number, pixel, line, show, clear e read_pixel: os comandos da GPU como funções de C e Python.</summary>
public sealed class CompilerGpuTests
{
    private static Outcome Gpu(string source, SourceLanguage language) => Run(source, language, CpuVariant.Gpu);

    private static string FirstError(string source, SourceLanguage language, CpuVariant variant = CpuVariant.Gpu)
    {
        CompileResult r = Compile(source, language, variant);
        Assert.False(r.Success, "devia dar erro");
        return r.Diagnostics.First(d => d.Severity == DiagnosticSeverity.Error).Message;
    }

    // ---------- texto ----------

    [Fact]
    public void Python_PrintHelloWorld_ShowsTheTextOnTheCharacterDisplay()
    {
        Outcome o = Gpu("print(\"Hello, World!\")\n", SourceLanguage.Python);
        Assert.Equal("Hello, World!", o.Cpu.Gpu.CharDisplayText);
        Assert.Equal("Hello, World!", o.Cpu.Gpu.CharBufferText);
    }

    [Fact]
    public void C_PutsAndPrintf_ShowText_AndEachNewPrintReplacesTheLine()
    {
        Outcome o = Gpu("void main() {\n    puts(\"Oi!\");\n    printf(\"Tchau\\n\");\n}\n", SourceLanguage.C);
        Assert.Equal("Tchau", o.Cpu.Gpu.CharDisplayText);   // o \\n final não aparece; o print novo troca a linha
    }

    [Fact]
    public void Print_AllowsExactlySixteenCharacters_AndSpacesAndPunctuation()
    {
        Outcome o = Gpu("print(\"0123456789ABCDEF\")\n", SourceLanguage.Python);
        Assert.Equal("0123456789ABCDEF", o.Cpu.Gpu.CharDisplayText);
        Outcome p = Gpu("print(\" ~!@#$%^&*()_+{}\")\n".Replace("{}", "[]"), SourceLanguage.Python);
        Assert.Equal(" ~!@#$%^&*()_+[]", p.Cpu.Gpu.CharDisplayText);
    }

    [Fact]
    public void Print_TooLongOrNonAscii_IsACompileError()
    {
        Assert.Contains("16", FirstError("print(\"0123456789ABCDEFG\")\n", SourceLanguage.Python));
        Assert.Contains("ASCII", FirstError("print(\"café\")\n", SourceLanguage.Python));
    }

    // ---------- número ----------

    [Theory]
    [InlineData(0)]
    [InlineData(9)]
    [InlineData(15)]
    [InlineData(16)]
    [InlineData(37)]
    [InlineData(200)]
    [InlineData(255)]
    public void Print_OfANumber_ShowsItOnTheNumberDisplay_WhetherConstantOrVariable(int value)
    {
        Outcome constant = Gpu($"print({value})\n", SourceLanguage.Python);
        Assert.Equal(value, constant.Cpu.Gpu.NumberDisplayValue);
        Outcome variable = Gpu($"x = {value}\nx = x + 0\nprint(x)\n", SourceLanguage.Python);
        Assert.Equal(value, variable.Cpu.Gpu.NumberDisplayValue);
        Outcome c = Gpu($"void main() {{\n    u8 x = {value};\n    printf(\"%d\", x);\n    number(x);\n}}\n", SourceLanguage.C);
        Assert.Equal(value, c.Cpu.Gpu.NumberDisplayValue);
    }

    [Fact]
    public void Print_OfANumberInsideALoop_ShowsTheLastValue()
    {
        Outcome o = Gpu("for i in range(1, 6):\n    print(i * 3)\n", SourceLanguage.Python);
        Assert.Equal(15, o.Cpu.Gpu.NumberDisplayValue);
    }

    [Fact]
    public void Print_OfAnExpressionWithACall_AsksForAVariableFirst()
    {
        Assert.Contains("variável", FirstError("print(inp(2))\n", SourceLanguage.Python));
    }

    // ---------- desenho ----------

    [Fact]
    public void LineShowPixelClear_DriveTheVideoBufferAndTheScreen()
    {
        Outcome o = Gpu("line(1, 1, 5, 3)\nshow()\npixel(10, 12)\n", SourceLanguage.Python);
        Gpu4Bagp g = o.Cpu.Gpu;
        // Bresenham (SPEC §7): (1,1) (2,2) (3,2) (4,3) (5,3)
        foreach ((int x, int y) in new[] { (1, 1), (2, 2), (3, 2), (4, 3), (5, 3) })
        {
            Assert.True(g.GetScreenPixel(x, y), $"tela ({x},{y})");
        }

        Assert.True(g.GetVideoBufferPixel(10, 12));        // pixel() só escreve no buffer
        Assert.False(g.GetScreenPixel(10, 12));            // até o próximo show()

        Outcome cleared = Gpu("line(0, 0, 15, 15)\nshow()\nclear()\n", SourceLanguage.Python);
        Assert.Equal(0, Enumerable.Range(0, 256).Count(i => cleared.Cpu.Gpu.GetScreenPixel(i % 16, i / 16)));
        Assert.Equal(0, Enumerable.Range(0, 256).Count(i => cleared.Cpu.Gpu.GetVideoBufferPixel(i % 16, i / 16)));
    }

    [Fact]
    public void ClearBuffer_ErasesTheDrawingButKeepsTheScreenUntilShow()
    {
        Outcome o = Gpu("pixel(3, 3)\nshow()\nclear_buffer()\npixel(4, 4)\nprint(\"oi\")\nprint(7)\n", SourceLanguage.Python);
        Gpu4Bagp g = o.Cpu.Gpu;
        Assert.True(g.GetScreenPixel(3, 3));              // a tela continua com o quadro anterior
        Assert.False(g.GetVideoBufferPixel(3, 3));        // o buffer foi limpo...
        Assert.True(g.GetVideoBufferPixel(4, 4));         // ...e já tem o desenho novo
        Assert.False(g.GetScreenPixel(4, 4));
        Assert.Equal("oi", g.CharDisplayText);            // os displays de texto e de número não são tocados
        Assert.Equal(7, g.NumberDisplayValue);
    }

    [Fact]
    public void ReadPixel_ReturnsTheBufferBit_AndCoordinatesCanBeExpressions()
    {
        const string source = "pixel(3, 4)\nx = 2\nout(1, read_pixel(x + 1, 4))\nout(1, read_pixel(x, 4))\n";
        Outcome o = Gpu(source, SourceLanguage.Python);
        Assert.Equal(new[] { 1, 0 }, o.Out1);
    }

    [Fact]
    public void C_DrawingWithVariablesAndLoops()
    {
        const string source = """
            void main() {
                u8 i;
                for (i = 0; i < 16; i++) {
                    pixel(i, i);
                }
                show();
            }
            """;
        Outcome o = Gpu(source, SourceLanguage.C);
        for (int i = 0; i < 16; i++)
        {
            Assert.True(o.Cpu.Gpu.GetScreenPixel(i, i));
        }

        Assert.Equal(16, Enumerable.Range(0, 256).Count(i => o.Cpu.Gpu.GetScreenPixel(i % 16, i / 16)));
    }

    [Fact]
    public void Arguments_ThatTouchTheGpuThemselves_DoNotOverwriteTheEarlierCoordinates()
    {
        // f() desenha em (9,9); o x=2 de pixel(2, f(5)) não pode ser trocado por 9
        const string nested = "def f(a):\n    pixel(9, 9)\n    return a\n\npixel(2, f(5))\nshow()\n";
        Gpu4Bagp g = Gpu(nested, SourceLanguage.Python).Cpu.Gpu;
        Assert.True(g.GetScreenPixel(2, 5));
        Assert.True(g.GetScreenPixel(9, 9));
        Assert.False(g.GetScreenPixel(9, 5));

        // read_pixel() usa as mesmas portas: pixel(x, read_pixel(a, b)) deve ligar (4, 1) e não (a, 1)
        const string readInside = "pixel(6, 6)\nshow()\npixel(4, read_pixel(6, 6))\nshow()\n";
        Gpu4Bagp r = Gpu(readInside, SourceLanguage.Python).Cpu.Gpu;
        Assert.True(r.GetScreenPixel(4, 1));
        Assert.False(r.GetScreenPixel(6, 1));

        // line com uma chamada em cada argumento
        const string lineArgs = "def a(v):\n    pixel(15, 15)\n    return v\n\nline(a(1), a(2), a(7), a(2))\nshow()\n";
        Gpu4Bagp l = Gpu(lineArgs, SourceLanguage.Python).Cpu.Gpu;
        for (int x = 1; x <= 7; x++)
        {
            Assert.True(l.GetScreenPixel(x, 2), $"linha em ({x},2)");
        }
    }

    private const string SwappedTable = """
        { "provisional": true, "commands": [
          { "code": 1, "name": "DRW" }, { "code": 2, "name": "CHR" }, { "code": 3, "name": "NMB" }, { "code": 14, "name": "MBS" },
          { "code": 5, "name": "MBC" }, { "code": 6, "name": "CSC" }, { "code": 7, "name": "CSB" }, { "code": 8, "name": "CCH" },
          { "code": 9, "name": "CCB" }, { "code": 10, "name": "CNB" }, { "code": 11, "name": "PXD" }, { "code": 12, "name": "NMD" },
          { "code": 13, "name": "CEV" }, { "code": 4, "name": "PND" } ] }
        """;

    [Fact]
    public void TheCompilerUsesTheCodesOfTheActiveGpuCommandTable_NotTheDefaultOnes()
    {
        GpuCommandTable table = GpuCommandTable.LoadFromJson(SwappedTable);      // MBS = 14 e PND = 4 (trocados)
        const string source = "pixel(3, 3)\nshow()\nprint(\"Oi\")\nprint(5)\n";
        CompileResult compiled = Compile(source, SourceLanguage.Python, CpuVariant.Gpu, 128, table);
        Assert.True(compiled.Success, Describe(compiled));
        AssemblyResult assembled = Assembler.Assemble(compiled.Assembly, CpuVariant.Gpu);
        Assert.True(assembled.Success);

        WwpuCpu cpu = new WwpuCpu(new SimulatorOptions { Variant = CpuVariant.Gpu });
        cpu.Gpu.CommandTable = table;
        cpu.LoadProgram(assembled.Words);
        T.RunToHalt(cpu);
        Assert.True(cpu.Gpu.GetScreenPixel(3, 3));
        Assert.Equal("Oi", cpu.Gpu.CharDisplayText);
        Assert.Equal(5, cpu.Gpu.NumberDisplayValue);
    }

    [Fact]
    public void ACommandMissingFromTheGpuTable_IsACompileErrorThatNamesIt()
    {
        GpuCommandTable table = GpuCommandTable.LoadFromJson("{ \"commands\": [ { \"code\": 1, \"name\": \"DRW\" } ] }");
        CompileResult r = Compile("show()\n", SourceLanguage.Python, CpuVariant.Gpu, 128, table);
        Assert.False(r.Success);
        Assert.Contains(r.Diagnostics, d => d.Message.Contains("MBS") && d.Message.Contains("gpu_commands.json"));
    }

    [Fact]
    public void Coordinates_AboveFifteen_AreAnErrorWhenConstant()
    {
        Assert.Contains("0 a 15", FirstError("pixel(16, 0)\n", SourceLanguage.Python));
    }

    // ---------- variantes e nomes ----------

    [Theory]
    [InlineData(CpuVariant.Normal)]
    [InlineData(CpuVariant.Network)]
    public void GpuFunctions_OutsideTheGpuVariant_SayWhichVariantToChoose(CpuVariant variant)
    {
        string message = FirstError("print(\"oi\")\n", SourceLanguage.Python, variant);
        Assert.Contains("variante GPU", message);
        Assert.Contains("out(porta, valor)", message);
        Assert.Contains("variante GPU", FirstError("pixel(1, 1)\n", SourceLanguage.Python, variant));
    }

    [Fact]
    public void AUserFunctionWithTheSameName_StillWins()
    {
        const string source = "def show(v):\n    out(1, v)\n\ndef line(a, b):\n    return a + b\n\nshow(line(3, 4))\n";
        Assert.Equal(new[] { 7 }, Gpu(source, SourceLanguage.Python).Out1);
    }

    [Fact]
    public void AUserFunctionNamedLikeAGpuPrint_CannotTakeText_AndTheErrorSaysWhy()
    {
        string message = FirstError("def print(s):\n    out(1, s)\n\nprint(\"a\")\n", SourceLanguage.Python);
        Assert.Contains("texto", message);
        Assert.Contains("print", message);
        Assert.DoesNotContain("não suportada", message);
        // com números a função do programa continua valendo
        Assert.Equal(new[] { 7 }, Gpu("def print(v):\n    out(1, v)\n\nprint(7)\n", SourceLanguage.Python).Out1);
    }

    [Fact]
    public void PrintfWithOtherFormats_IsRefusedWithTheWayOut()
    {
        Assert.Contains("%d", FirstError("void main() {\n    u8 x = 1;\n    printf(\"valor %d\", x);\n}\n", SourceLanguage.C));
    }
}
