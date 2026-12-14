using Wwpu.Compiler;
using Xunit;

namespace Wwpu.Tests;

/// <summary>Que arquivos o simulador abre como programa (arrastar, Abrir): os mesmos dos filtros do diálogo.</summary>
public sealed class ProgramFileTests
{
    [Theory]
    [InlineData("programa.asm")]
    [InlineData("programa.AS")]
    [InlineData("/tmp/x/fibonacci.c")]
    [InlineData("cabecalho.h")]
    [InlineData("primos.py")]
    [InlineData("C:\\pasta\\saida.HEX")]
    public void SupportedExtensions_AreProgramFiles(string path) => Assert.True(SourceCompiler.IsProgramFile(path));

    [Theory]
    [InlineData("notas.txt")]
    [InlineData("imagem.png")]
    [InlineData("WWPUMiniSimulator.exe")]
    [InlineData("sem_extensao")]
    [InlineData("")]
    [InlineData(null)]
    public void OtherFiles_AreNotProgramFiles(string? path) => Assert.False(SourceCompiler.IsProgramFile(path));
}
