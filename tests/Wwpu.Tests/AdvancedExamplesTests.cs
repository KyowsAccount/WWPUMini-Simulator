using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Wwpu.Compiler;
using Wwpu.Core;
using Xunit;
using static Wwpu.Tests.CompilerHarness;

namespace Wwpu.Tests;

/// <summary>
/// Os programas de <c>examples/avancados</c>: CRC-32, SHA-1 e SHA-256 conferidos contra o .NET, o teste de Network
/// (RAM indireta, eco e relatório), o teste de teclado e o Tron (teclas injetadas em IN 2).
/// </summary>
public sealed class AdvancedExamplesTests
{
    private static string Read(string name)
    {
        string dir = AppContext.BaseDirectory;
        for (int i = 0; i < 8; i++)
        {
            string candidate = Path.Combine(dir, "examples", "avancados", name);
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            dir = Path.GetFullPath(Path.Combine(dir, ".."));
        }

        throw new FileNotFoundException(name);
    }

    private static SourceLanguage Lang(string name) => SourceCompiler.DetectLanguage(name);

    private static WwpuCpu Load(string name, CpuVariant variant, int ramSize = 128)
    {
        BuildOutput build = ProgramBuilder.Build(Read(name), Lang(name), variant, ramSize);
        Assert.True(build.Assembly.Success, name + ": " + string.Join("; ", build.Assembly.Errors.Select(e => $"L{e.Line}: {e.Message}")));
        Assert.Empty(build.Assembly.Warnings);
        WwpuCpu cpu = new WwpuCpu(new SimulatorOptions { Variant = variant, RamSize = ramSize });
        cpu.LoadProgram(build.Assembly.Words);
        return cpu;
    }

    private static bool Lit(WwpuCpu cpu, int x, int y) => cpu.Gpu.GetScreenPixel(x, y);

    // ---------- CRC-32, SHA-1, SHA-256 ----------

    [Fact]
    public void Crc32_Of123456789_IsTheOfficialCheckValue()
    {
        Outcome o = Run(Read("crc32.c"), SourceLanguage.C);
        Assert.Equal(new[] { 0xCB, 0xF4, 0x39, 0x26 }, o.Out1);
    }

    [Fact]
    public void Sha1_OfAbc_MatchesDotNet_WithTheStandard128ByteRam()
    {
        Outcome o = Run(Read("sha1.c"), SourceLanguage.C, CpuVariant.Network, maxSteps: 600_000);
        Assert.Equal(SHA1.HashData(Encoding.ASCII.GetBytes("abc")).Select(b => (int)b), o.Out1);
        Assert.True(o.Cpu.ProgramMemorySize > 256, "o SHA-1 também passa de 256 palavras");
    }

    [Theory]
    [InlineData(1024)]
    [InlineData(4096)]
    [InlineData(65536)]
    public void Sha256_OfAbc_MatchesDotNet_AndNeedsMoreThanOneProgramPage(int ramSize)
    {
        Outcome o = Run(Read("sha256.c"), SourceLanguage.C, CpuVariant.Network, maxSteps: 6_000_000, ramSize: ramSize);
        Assert.Equal(SHA256.HashData(Encoding.ASCII.GetBytes("abc")).Select(b => (int)b), o.Out1);
        Assert.True(o.Cpu.ProgramMemorySize > 256, "o SHA-256 só cabe porque a memória de programa passa de 256 palavras");
    }

    [Theory]
    [InlineData(128)]
    [InlineData(256)]
    public void Sha256_WithTooLittleRam_IsRefusedAndPointsToTheRamSelector(int ramSize)
    {
        CompileResult r = Compile(Read("sha256.c"), SourceLanguage.C, CpuVariant.Network, ramSize);
        Assert.False(r.Success);
        Assert.Contains(r.Diagnostics, d => d.Message.Contains("RAM", StringComparison.Ordinal));
    }

    // ---------- Network ----------

    /// <summary>Roda o teste de Network. Um byte novo só entra em IN 2 depois que o programa confirma o anterior (OUT 1 = 255).</summary>
    private static (List<(int Port, byte Value)> Writes, WwpuCpu Cpu) RunNetwork(IReadOnlyList<byte> bytes, byte userRequest, int maxSteps = 60_000)
    {
        WwpuCpu cpu = Load("teste_network.c", CpuVariant.Network);
        List<(int, byte)> writes = new();
        int next = 0;
        bool selfTestDone = false;
        for (int i = 0; i < maxSteps; i++)
        {
            StepTrace t = cpu.Step();
            if (t.Port is { Direction: PortDirection.Output, Valid: true } p)
            {
                writes.Add((p.Port, p.Value));
                if (p.Port == 5)
                {
                    selfTestDone = true;
                }
            }

            if (selfTestDone && cpu.GetInput(2) == 0 && next < bytes.Count)
            {
                cpu.SetInput(2, bytes[next++]);
            }

            if (selfTestDone && next == 0 && userRequest != 0 && cpu.GetInput(1) == 0)
            {
                cpu.SetInput(1, userRequest);
                userRequest = 0;
            }
        }

        return (writes, cpu);
    }

    [Fact]
    public void Network_SelfTest_ReportsNoErrorsAndTheSumOfTheTable()
    {
        (List<(int Port, byte Value)> writes, _) = RunNetwork(Array.Empty<byte>(), 0, 20_000);
        Assert.Equal(new byte[] { 0 }, writes.Where(w => w.Port == 4).Select(w => w.Value));
        Assert.Equal(new byte[] { 224 }, writes.Where(w => w.Port == 5).Select(w => w.Value)); // soma de 3i+1, i=0..63, módulo 256
    }

    [Fact]
    public void Network_Echo_ReturnsTheMessageBackwardsToIp1()
    {
        (List<(int Port, byte Value)> writes, _) = RunNetwork(new byte[] { 0x48, 0x69, 0x21, 250 }, 0);
        List<(int Port, byte Value)> after = writes.SkipWhile(w => w.Port != 3).ToList();
        Assert.Equal(1, after[0].Value);                                                          // IP de destino
        Assert.Equal(new byte[] { 0x21, 0x69, 0x48, 250 }, after.Where(w => w.Port == 2).Select(w => w.Value));
        Assert.Equal(new byte[] { 0, 3 }, writes.Where(w => w.Port == 4).Select(w => w.Value));  // autoteste e tamanho
        Assert.True(writes.Count(w => w.Port == 1 && w.Value == 255) >= 4, "cada byte recebido é confirmado com OUT 1 = 255");
    }

    [Fact]
    public void Network_UserRequest_SendsTheSelfTestReport()
    {
        (List<(int Port, byte Value)> writes, _) = RunNetwork(Array.Empty<byte>(), 1);
        List<(int Port, byte Value)> after = writes.SkipWhile(w => w.Port != 3).ToList();
        Assert.Equal(1, after[0].Value);
        Assert.Equal(new byte[] { 0, 224, 250 }, after.Where(w => w.Port == 2).Select(w => w.Value));
    }

    // ---------- Teclado ----------

    /// <summary>Roda o teste de teclado com as teclas dadas em IN 2 e devolve a tela do último quadro mostrado.</summary>
    private static WwpuCpu Keyboard(byte keys, int frames = 3)
    {
        WwpuCpu cpu = Load("teste_teclado.asm", CpuVariant.Gpu);
        cpu.SetInput(2, keys);
        int shown = 0;
        for (int i = 0; i < 20_000 && shown < frames; i++)
        {
            StepTrace t = cpu.Step();
            if (t.Port is { Direction: PortDirection.Output, Valid: true, Port: 6, Value: 4 })
            {
                shown++;
            }
        }

        Assert.Equal(frames, shown);
        return cpu;
    }

    public static IEnumerable<object[]> KeyPixels() => new[]
    {
        new object[] { 0, 4, 2 }, new object[] { 1, 3, 3 }, new object[] { 2, 4, 3 }, new object[] { 3, 5, 3 },
        new object[] { 4, 10, 2 }, new object[] { 5, 11, 2 }, new object[] { 6, 10, 3 }, new object[] { 7, 11, 3 },
    };

    [Theory]
    [MemberData(nameof(KeyPixels))]
    public void Keyboard_EachKeyLightsExactlyItsOwnLamp(int bit, int x, int y)
    {
        WwpuCpu cpu = Keyboard((byte)(1 << bit));
        for (int py = 0; py < 16; py++)
        {
            for (int px = 0; px < 16; px++)
            {
                Assert.Equal(px == x && py == y, Lit(cpu, px, py));
            }
        }

        Assert.Equal(1 << bit, cpu.GetOutput(1));
    }

    [Fact]
    public void Keyboard_AllKeysTogether_LightEightLamps_AndNoKeyLightsNone()
    {
        WwpuCpu all = Keyboard(255);
        Assert.Equal(8, Enumerable.Range(0, 256).Count(i => Lit(all, i % 16, i / 16)));
        WwpuCpu none = Keyboard(0);
        Assert.Equal(0, Enumerable.Range(0, 256).Count(i => Lit(none, i % 16, i / 16)));
    }

    // ---------- Tron ----------

    /// <summary>Roda o Tron até <paramref name="until"/> ser verdadeiro. <paramref name="keysAt"/> escolhe o valor de IN 2 a cada passo.</summary>
    private static WwpuCpu Tron(Func<long, byte> keysAt, Func<WwpuCpu, bool> until, int maxSteps = 200_000)
    {
        WwpuCpu cpu = Load("tron.py", CpuVariant.Gpu);
        for (int i = 0; i < maxSteps; i++)
        {
            cpu.SetInput(2, keysAt(i));
            cpu.Step();
            if (until(cpu))
            {
                return cpu;
            }
        }

        throw new Xunit.Sdk.XunitException("o Tron não chegou à condição esperada");
    }

    private static bool GameOverDrawn(WwpuCpu cpu) => Lit(cpu, 0, 0) && Lit(cpu, 15, 15) && Lit(cpu, 15, 0) && Lit(cpu, 0, 15);

    [Fact]
    public void Tron_GoingStraight_ScoresSevenAndEndsWithAnXOnTheWall()
    {
        WwpuCpu cpu = Tron(_ => 0, GameOverDrawn);
        Assert.Equal(7, cpu.GetOutput(1));                  // x = 9..15
        for (int x = 8; x <= 15; x++)
        {
            Assert.True(Lit(cpu, x, 8), $"o rastro devia passar por ({x},8)");
        }
    }

    [Fact]
    public void Tron_AKeyTurnsTheSnake_AndTheOppositeKeyIsIgnored()
    {
        // S (bit 2) logo no começo: desce 7 casas pela coluna 8 (y = 9..15). A tecla oposta (W, bit 0) depois não vira de volta.
        WwpuCpu down = Tron(_ => 4, GameOverDrawn);
        Assert.Equal(7, down.GetOutput(1));
        for (int y = 8; y <= 15; y++)
        {
            Assert.True(Lit(down, 8, y), $"o rastro devia passar por (8,{y})");
        }

        // A (esquerda) com a cobra indo para a direita é recusada: ela continua e bate na parede da direita.
        WwpuCpu reverse = Tron(_ => 2, GameOverDrawn);
        Assert.Equal(7, reverse.GetOutput(1));
        Assert.True(Lit(reverse, 15, 8));
    }

    [Fact]
    public void Tron_TOrYRestartsTheMatch()
    {
        long pressAt = -1;
        WwpuCpu cpu = Load("tron.py", CpuVariant.Gpu);
        int restarts = 0;
        for (int i = 0; i < 400_000 && restarts == 0; i++)
        {
            byte key = 0;
            if (GameOverDrawn(cpu))
            {
                if (pressAt < 0)
                {
                    pressAt = i;
                }

                key = 16;                                   // T (bit 4)
            }

            cpu.SetInput(2, key);
            StepTrace t = cpu.Step();
            if (pressAt >= 0 && t.Port is { Direction: PortDirection.Output, Valid: true, Port: 1, Value: 0 })
            {
                restarts++;
            }
        }

        Assert.True(pressAt > 0, "a primeira partida devia terminar");
        Assert.Equal(1, restarts);                          // OUT 1 voltou a 0: partida nova
    }
}
