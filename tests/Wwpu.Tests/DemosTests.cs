using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Wwpu.Compiler;
using Wwpu.Core;
using Xunit;

namespace Wwpu.Tests;

/// <summary>
/// As demos de <c>examples/demos</c> (assembly, C e Python na variante GPU) rodam no núcleo e a tela sai como o
/// modelo independente de cada uma prevê. As que nunca terminam são conferidas quadro a quadro (cada MBS é um quadro).
/// </summary>
public sealed class DemosTests
{
    private const int Side = 16;

    private static string Read(string name)
    {
        string dir = AppContext.BaseDirectory;
        for (int i = 0; i < 8; i++)
        {
            string candidate = Path.Combine(dir, "examples", "demos", name);
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            dir = Path.GetFullPath(Path.Combine(dir, ".."));
        }

        throw new FileNotFoundException(name);
    }

    private static WwpuCpu Load(string name)
    {
        BuildOutput build = ProgramBuilder.Build(Read(name), SourceCompiler.DetectLanguage(name), CpuVariant.Gpu);
        Assert.True(build.Assembly.Success, name + ": " + string.Join("; ", build.Assembly.Errors.Select(e => $"L{e.Line}: {e.Message}")));
        Assert.Empty(build.Assembly.Warnings);
        Assert.InRange(build.Assembly.Words.Length, 1, WwpuCpu.ProgramSize);
        WwpuCpu cpu = new WwpuCpu(new SimulatorOptions { Variant = CpuVariant.Gpu });
        cpu.LoadProgram(build.Assembly.Words);
        return cpu;
    }

    private static WwpuCpu RunToHalt(string name, int maxCycles = 200_000)
    {
        WwpuCpu cpu = Load(name);
        T.RunToHalt(cpu, maxCycles);
        Assert.True(cpu.Halted, $"{name} não terminou em {maxCycles} ciclos");
        return cpu;
    }

    private static bool[,] Screen(WwpuCpu cpu)
    {
        bool[,] screen = new bool[Side, Side];
        for (int y = 0; y < Side; y++)
        {
            for (int x = 0; x < Side; x++)
            {
                screen[x, y] = cpu.Gpu.GetScreenPixel(x, y);
            }
        }

        return screen;
    }

    /// <summary>Executa e devolve a tela de cada quadro (instante em que o programa manda MBS: OUT 6 com o comando 4).</summary>
    private static List<bool[,]> Frames(string name, int frames, int maxCycles = 400_000)
    {
        WwpuCpu cpu = Load(name);
        List<bool[,]> result = new List<bool[,]>();
        for (int i = 0; i < maxCycles && result.Count < frames && !cpu.Halted; i++)
        {
            StepTrace t = cpu.Step();
            if (t.Port is { Direction: PortDirection.Output, Valid: true, Port: 6, Value: 4 })
            {
                result.Add(Screen(cpu));
            }
        }

        Assert.Equal(frames, result.Count);
        return result;
    }

    private static int Lit(bool[,] screen) => screen.Cast<bool>().Count(p => p);

    private static string Draw(bool[,] screen)
    {
        List<string> rows = new List<string>();
        for (int y = 0; y < Side; y++)
        {
            rows.Add(string.Concat(Enumerable.Range(0, Side).Select(x => screen[x, y] ? '#' : '.')));
        }

        return string.Join("\n", rows);
    }

    // ---------- 01: Sierpinski ----------

    [Fact]
    public void Demo01_Sierpinski_LightsExactlyThePixelsWhereXAndYShareNoBit()
    {
        bool[,] screen = Screen(RunToHalt("01_sierpinski.asm"));
        for (int y = 0; y < Side; y++)
        {
            for (int x = 0; x < Side; x++)
            {
                Assert.Equal((x & y) == 0, screen[x, y]);
            }
        }

        Assert.Equal(81, Lit(screen)); // 3^4
    }

    // ---------- 02: bolinha quicando ----------

    [Fact]
    public void Demo02_Bouncing_FollowsTheModelFrameByFrame_AndCountsBounces()
    {
        const int frames = 120;
        List<bool[,]> shown = Frames("02_bolinha_quicando.asm", frames);

        int x = 2, y = 5, dx = 1, dy = 1;
        for (int f = 0; f < frames; f++)
        {
            Assert.Equal(1, Lit(shown[f]));
            Assert.True(shown[f][x, y], $"quadro {f}: a bolinha devia estar em ({x},{y})\n{Draw(shown[f])}");
            x += dx;
            if (x == 0 || x == 15) dx = -dx;
            y += dy;
            if (y == 0 || y == 15) dy = -dy;
        }
    }

    [Fact]
    public void Demo02_Bouncing_CountsEveryWallHitOnOut1()
    {
        WwpuCpu cpu = Load("02_bolinha_quicando.asm");
        int x = 2, y = 5, dx = 1, dy = 1, bounces = 0, frames = 0;
        for (int i = 0; i < 30_000 && frames < 400; i++)
        {
            StepTrace t = cpu.Step();
            if (t.Port is { Direction: PortDirection.Output, Valid: true, Port: 6, Value: 4 })
            {
                frames++;
                x += dx;
                if (x == 0 || x == 15) { dx = -dx; bounces++; }
                y += dy;
                if (y == 0 || y == 15) { dy = -dy; bounces++; }
            }
        }

        // O programa mexe a bolinha logo depois do MBS; no meio dessa conta OUT 1 pode estar uma batida atrás.
        Assert.InRange(bounces - cpu.GetOutput(1), 0, 2);
        Assert.True(bounces > 20);
    }

    // ---------- 03: espiral ----------

    [Fact]
    public void Demo03_Spiral_MatchesAnIndependentWalker_AndStops()
    {
        bool[,] lit = new bool[Side, Side];
        int x = 0, y = 0, dx = 1, dy = 0;
        lit[0, 0] = true;
        static bool Inside(int a, int b) => a is >= 0 and < Side && b is >= 0 and < Side;
        for (bool moved = true; moved;)
        {
            moved = false;
            for (int attempt = 0; attempt < 2 && !moved; attempt++)
            {
                int nx = x + dx, ny = y + dy;
                bool blocked = !Inside(nx, ny) || lit[nx, ny] || (Inside(nx + dx, ny + dy) && lit[nx + dx, ny + dy]);
                if (!blocked)
                {
                    (x, y) = (nx, ny);
                    lit[x, y] = true;
                    moved = true;
                }
                else if (attempt == 0)
                {
                    (dx, dy) = (-dy, dx); // vira à direita
                }
            }
        }

        bool[,] screen = Screen(RunToHalt("03_espiral.asm"));
        Assert.Equal(Draw(lit), Draw(screen));
        Assert.Equal(144, Lit(screen));
    }

    // ---------- 04: crivo (C) ----------

    [Fact]
    public void Demo04_Sieve_LightsEveryCompositeAndReportsFiftyFourPrimes()
    {
        WwpuCpu cpu = RunToHalt("04_crivo.c", 400_000);
        bool[,] screen = Screen(cpu);
        static bool IsPrime(int n) => n >= 2 && Enumerable.Range(2, Math.Max(0, (int)Math.Sqrt(n) - 1)).All(d => n % d != 0);

        for (int n = 0; n < 256; n++)
        {
            bool composite = n >= 4 && !IsPrime(n);
            Assert.True(composite == screen[n % 16, n / 16], $"número {n}: {(composite ? "composto devia estar aceso" : "devia estar apagado")}");
        }

        Assert.Equal(54, cpu.GetOutput(1));
    }

    // ---------- 05: pong (C) ----------

    [Fact]
    public void Demo05_Pong_EveryFrameHasTwoPaddlesAndOneBall_AndTheGameScores()
    {
        const int frames = 700;
        List<bool[,]> shown = Frames("05_pong.c", frames);
        for (int f = 0; f < frames; f++)
        {
            bool[,] s = shown[f];
            int left = Enumerable.Range(0, Side).Count(y => s[0, y]);
            int right = Enumerable.Range(0, Side).Count(y => s[15, y]);
            int middle = Enumerable.Range(1, 14).Sum(x => Enumerable.Range(0, Side).Count(y => s[x, y]));
            // raquete de 3 pixels em cada borda; a bola é 1 pixel: fora das bordas, na borda ao lado da raquete (gol)
            // ou em cima da raquete ao rebater (então ela se confunde com os 3 pixels da raquete)
            Assert.InRange(left, 3, 4);
            Assert.InRange(right, 3, 4);
            int extra = middle + (left - 3) + (right - 3);
            Assert.True(extra <= 1, $"quadro {f}: mais de uma bola\n{Draw(s)}");
            Assert.InRange(Lit(s), 6, 7);
        }

        // 700 quadros sobram para a 4ª defesa de cada lado errar de propósito: o placar (OUT 1) tem de ter saído do zero
        WwpuCpu cpu = Load("05_pong.c");
        for (int i = 0; i < 400_000 && cpu.GetOutput(1) == 0; i++)
        {
            cpu.Step();
        }

        Assert.NotEqual(0, cpu.GetOutput(1));
    }

    // ---------- 06: regra 30 (Python) ----------

    [Fact]
    public void Demo06_Rule30_MatchesTheNeighbourhoodDefinitionForAll16Rows()
    {
        bool[] row = new bool[Side];
        row[8] = true;
        bool[,] expected = new bool[Side, Side];
        for (int y = 0; y < Side; y++)
        {
            for (int x = 0; x < Side; x++)
            {
                expected[x, y] = row[x];
            }

            row = Enumerable.Range(0, Side)
                .Select(i => row[(i + Side - 1) % Side] ^ (row[i] | row[(i + 1) % Side]))
                .ToArray();
        }

        bool[,] screen = Screen(RunToHalt("06_regra30.py", 200_000));
        Assert.Equal(Draw(expected), Draw(screen));
    }

    // ---------- 07: hélice (Python) ----------

    [Fact]
    public void Demo07_Propeller_EveryFrameIsTwoCrossingLinesThroughTheCentre()
    {
        const int frames = 60;
        List<bool[,]> shown = Frames("07_helice.py", frames);
        HashSet<string> distinct = new HashSet<string>();
        foreach (bool[,] s in shown)
        {
            Assert.InRange(Lit(s), 24, 40);
            Assert.True(s[7, 7] || s[8, 7] || s[7, 8] || s[8, 8], "as linhas passam pelo centro\n" + Draw(s));
            distinct.Add(Draw(s));
        }

        Assert.Equal(15, distinct.Count); // 15 posições por quarto de volta; a figura se repete a cada 90 graus
    }

    [Fact]
    public void Demo07_Propeller_CountsQuarterTurnsOnOut1()
    {
        WwpuCpu cpu = Load("07_helice.py");
        int frames = 0;
        for (int i = 0; i < 100_000 && frames < 75; i++)
        {
            StepTrace t = cpu.Step();
            if (t.Port is { Direction: PortDirection.Output, Valid: true, Port: 6, Value: 4 })
            {
                frames++;
            }
        }

        Assert.InRange(cpu.GetOutput(1), 4, 5); // 75 quadros = 5 quartos de volta (o 5º conta ao fechar o 75º)
    }

    [Fact]
    public void AllDemos_FitInProgramMemory_WithoutWarnings()
    {
        foreach (string file in new[] { "01_sierpinski.asm", "02_bolinha_quicando.asm", "03_espiral.asm", "04_crivo.c", "05_pong.c", "06_regra30.py", "07_helice.py" })
        {
            Load(file);
        }
    }

    // ---------- 08: Hello, World! ----------

    [Fact]
    public void Demo08_HelloWorld_PrintsTextAndDrawsTheFrameAndDiagonals()
    {
        WwpuCpu cpu = RunToHalt("08_ola_mundo.py");
        Assert.Equal("Hello, World!", cpu.Gpu.CharDisplayText);
        Assert.Equal(49, cpu.Gpu.NumberDisplayValue);
        bool[,] screen = Screen(cpu);
        for (int y = 0; y < Side; y++)
        {
            for (int x = 0; x < Side; x++)
            {
                bool expected = x == 0 || x == 15 || y == 0 || y == 15 || x == y || x + y == 15;
                Assert.Equal(expected, screen[x, y]);
            }
        }
    }

    // ---------- 09: escada de luz ----------

    [Fact]
    public void Demo09_Staircase_CountsTheLitLampsWithReadPixel()
    {
        WwpuCpu cpu = RunToHalt("09_escada.c");
        Assert.Equal("Escada", cpu.Gpu.CharDisplayText);
        Assert.Equal(31, cpu.Gpu.NumberDisplayValue);
        bool[,] screen = Screen(cpu);
        Assert.Equal(31, Lit(screen));
        for (int x = 0; x < Side; x++)
        {
            Assert.True(screen[x, x]);
            Assert.Equal(x < 15, screen[Math.Min(x + 1, 15), x] && x < 15);
        }
    }
}
