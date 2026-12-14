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

    // ---------- contador 0 a 255 ----------

    [Fact]
    public void Counter_ShowsEveryValueFrom0To255InOrderOnTheNumberDisplay_ThenStops()
    {
        WwpuCpu cpu = Load("contador_0_255.c", CpuVariant.Gpu);
        List<int> shown = new();
        for (int i = 0; i < 100_000 && !cpu.Halted; i++)
        {
            StepTrace t = cpu.Step();
            if (t.Gpu is { Kind: GpuCommandKind.Nmb } g)
            {
                shown.Add((g.X1 << 4) | g.X0);
            }
        }

        Assert.True(cpu.Halted);
        Assert.Equal(Enumerable.Range(0, 256), shown);
        Assert.Equal(255, cpu.Gpu.NumberDisplayValue);
        Assert.Equal("Chegou em 255", cpu.Gpu.CharDisplayText);
    }

    // ---------- jogo da velha ----------

    /// <summary>Joga o jogo da velha como uma pessoa: segura a tecla por um tempo, solta, e espera o programa redesenhar.</summary>
    private sealed class TicTacToe
    {
        private const int Hold = 12_000;
        public readonly WwpuCpu Cpu = Load("jogo_da_velha.c", CpuVariant.Gpu);
        private int _cx = 1;
        private int _cy = 1;

        public TicTacToe() => Run(40_000);

        private void Run(int steps)
        {
            for (int i = 0; i < steps; i++)
            {
                Cpu.Step();
            }
        }

        public void Press(byte keys)
        {
            Cpu.SetInput(2, keys);
            Run(Hold);
            Cpu.SetInput(2, 0);
            Run(Hold);
        }

        /// <summary>Leva o cursor até a casa e joga.</summary>
        public void Play(int x, int y)
        {
            while (_cx < x) { Press(8); _cx++; }
            while (_cx > x) { Press(2); _cx--; }
            while (_cy < y) { Press(4); _cy++; }
            while (_cy > y) { Press(1); _cy--; }
            Press(16);
        }

        public void Restart()
        {
            Press(32);
            _cx = 1;
            _cy = 1;
        }

        public bool Lit(int x, int y) => Cpu.Gpu.GetScreenPixel(x, y);

        public string Text => Cpu.Gpu.CharDisplayText;
    }

    [Fact]
    public void TicTacToe_StartsWithTheEmptyBoardTheCursorInTheMiddleAndXToPlay()
    {
        TicTacToe g = new();
        Assert.Equal("Vez: X", g.Text);
        Assert.Equal(0, g.Cpu.Gpu.NumberDisplayValue);
        // casas vazias: um ponto no meio de cada uma (3, 7 e 11 nos dois eixos)
        foreach (int cx in new[] { 3, 7, 11 })
        {
            foreach (int cy in new[] { 3, 7, 11 })
            {
                Assert.True(g.Lit(cx, cy), $"ponto da casa ({cx},{cy})");
            }
        }

        // cursor da casa do meio: marcas nas quatro bordas e um "+" na casa vazia
        Assert.True(g.Lit(7, 0) && g.Lit(7, 14) && g.Lit(0, 7) && g.Lit(14, 7));
        Assert.True(g.Lit(7, 6) && g.Lit(7, 8) && g.Lit(6, 7) && g.Lit(8, 7));
        Assert.Equal(4 + 9 + 4, Enumerable.Range(0, 256).Count(i => g.Lit(i % 16, i / 16)));  // 4 marcas de borda + 9 pontos + 4 braços do "+"
        Assert.False(g.Lit(5, 7) || g.Lit(7, 5));                         // sem linhas de grade
    }

    [Fact]
    public void TicTacToe_CursorMovesWithWasd_AndStopsAtTheEdges()
    {
        TicTacToe g = new();
        g.Press(1);                                                      // W: casa de cima
        Assert.True(g.Lit(7, 0) && g.Lit(0, 3));
        g.Press(1);                                                      // já está em cima: não sai do tabuleiro
        Assert.True(g.Lit(0, 3));
        g.Press(2);                                                      // A
        Assert.True(g.Lit(3, 0) && g.Lit(3, 14));
        g.Press(2);
        Assert.True(g.Lit(3, 0));
        g.Press(8);                                                      // D, D, D
        g.Press(8);
        g.Press(8);
        Assert.True(g.Lit(11, 0) && g.Lit(14, 3) && !g.Lit(7, 0));
    }

    [Fact]
    public void TicTacToe_XWinsTheTopRow_DrawsTheMarks_UpdatesTheScore_AndTRestartsOnY()
    {
        TicTacToe g = new();
        g.Play(0, 0);                                                    // X
        Assert.Equal("Vez: O", g.Text);
        g.Play(0, 1);                                                    // O
        g.Play(1, 0);                                                    // X
        g.Play(1, 1);                                                    // O
        g.Play(2, 0);                                                    // X: três na linha de cima
        Assert.Equal("X venceu!", g.Text);
        Assert.Equal(10, g.Cpu.Gpu.NumberDisplayValue);                  // dezena = vitórias do X

        // X da casa (0,0): origem (2,2): cantos e centro
        Assert.True(g.Lit(2, 2) && g.Lit(4, 2) && g.Lit(3, 3) && g.Lit(2, 4) && g.Lit(4, 4));
        Assert.False(g.Lit(3, 2) || g.Lit(2, 3));
        // O da casa (0,1): origem (2,6): anel de 8, centro apagado
        Assert.True(g.Lit(2, 6) && g.Lit(3, 6) && g.Lit(4, 6) && g.Lit(2, 7) && g.Lit(4, 7) && g.Lit(2, 8) && g.Lit(3, 8) && g.Lit(4, 8));
        Assert.False(g.Lit(3, 7));
        Assert.False(g.Lit(11, 0) || g.Lit(7, 0));                       // fim de jogo: sem cursor

        g.Press(16);                                                     // depois do fim, jogar não faz nada
        Assert.Equal("X venceu!", g.Text);

        g.Restart();
        Assert.Equal("Vez: X", g.Text);
        Assert.Equal(10, g.Cpu.Gpu.NumberDisplayValue);                  // o placar fica
        Assert.False(g.Lit(2, 2) || g.Lit(3, 6));                        // tabuleiro limpo
        Assert.True(g.Lit(7, 0) && g.Lit(7, 7));                         // cursor de novo no meio
    }

    [Fact]
    public void TicTacToe_OWinsAndTheScoreShowsItInTheUnits()
    {
        TicTacToe g = new();
        g.Play(0, 0);                                                    // X
        g.Play(1, 1);                                                    // O
        g.Play(2, 0);                                                    // X
        g.Play(1, 0);                                                    // O
        g.Play(0, 2);                                                    // X
        g.Play(1, 2);                                                    // O: coluna do meio
        Assert.Equal("O venceu!", g.Text);
        Assert.Equal(1, g.Cpu.Gpu.NumberDisplayValue);
    }

    [Fact]
    public void TicTacToe_AFullBoardWithNoLineIsADraw_AndAnOccupiedSquareIsIgnored()
    {
        TicTacToe g = new();
        g.Play(0, 0);                                                    // X
        g.Play(1, 1);                                                    // O
        g.Play(1, 1);                                                    // casa ocupada: nada acontece
        Assert.Equal("Vez: X", g.Text);
        g.Play(2, 0);                                                    // X
        g.Play(1, 0);                                                    // O
        g.Play(1, 2);                                                    // X
        g.Play(0, 1);                                                    // O
        g.Play(2, 1);                                                    // X
        g.Play(2, 2);                                                    // O
        g.Play(0, 2);                                                    // X: tabuleiro cheio
        Assert.Equal("Empate!", g.Text);
        Assert.Equal(0, g.Cpu.Gpu.NumberDisplayValue);
    }
}
