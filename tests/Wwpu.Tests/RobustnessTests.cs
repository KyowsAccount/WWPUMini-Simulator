using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Wwpu.Compiler;
using Wwpu.Core;
using Xunit;

namespace Wwpu.Tests;

/// <summary>
/// Texto malformado nunca pode derrubar nem travar a interface: a cada F5 ela chama <see cref="ProgramBuilder.Build"/>.
/// Mutações determinísticas dos exemplos do repositório (semente fixa) devem sempre voltar um resultado, com ou sem erros.
/// </summary>
public sealed class RobustnessTests
{
    private static string ExamplesDir()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir is not null && !Directory.Exists(Path.Combine(dir, "examples")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        return Path.Combine(dir ?? throw new DirectoryNotFoundException("examples/"), "examples");
    }

    private const string Noise = "{}()[];:,.=+-*/%<>!&|^~\"'#\\\n\t 0123456789abcxyz_@$?";

    private static string Mutate(string text, Random rng)
    {
        StringBuilder sb = new StringBuilder(text);
        int edits = rng.Next(1, 6);
        for (int i = 0; i < edits && sb.Length > 0; i++)
        {
            int at = rng.Next(sb.Length);
            switch (rng.Next(5))
            {
                case 0: sb.Remove(at, Math.Min(rng.Next(1, 12), sb.Length - at)); break;
                case 1: sb.Insert(at, Noise[rng.Next(Noise.Length)]); break;
                case 2: sb[at] = Noise[rng.Next(Noise.Length)]; break;
                case 3: sb.Length = at; break; // trunca
                default: sb.Insert(at, sb.ToString(rng.Next(sb.Length), 1)); break;
            }
        }

        return sb.ToString();
    }

    [Theory]
    [InlineData("*.asm", SourceLanguage.Assembly)]
    [InlineData("*.c", SourceLanguage.C)]
    [InlineData("*.py", SourceLanguage.Python)]
    public void MutatedExamples_AlwaysReturnAResult_NeverThrowOrHang(string pattern, SourceLanguage language)
    {
        string[] sources = Directory.GetFiles(ExamplesDir(), pattern).Select(File.ReadAllText).ToArray();
        Assert.NotEmpty(sources);
        Random rng = new Random(2026);
        List<string> failures = new List<string>();

        for (int i = 0; i < 1500; i++)
        {
            string text = Mutate(sources[i % sources.Length], rng);
            CpuVariant variant = (CpuVariant)(i % 3);
            Task<BuildOutput> work = Task.Run(() => ProgramBuilder.Build(text, language, variant));
            try
            {
                if (!work.Wait(TimeSpan.FromSeconds(10)))
                {
                    failures.Add("TRAVOU (>10 s): " + Escape(text));
                    break; // a tarefa presa continua rodando; não vale seguir
                }

                BuildOutput result = work.Result;
                if (result.Assembly.Success && result.Assembly.Words.Length > WwpuCpu.ProgramSize)
                {
                    failures.Add("passou de 256 palavras sem erro: " + Escape(text));
                }
            }
            catch (AggregateException ex)
            {
                failures.Add($"{ex.InnerException?.GetType().Name}: {ex.InnerException?.Message} :: " + Escape(text));
            }

            if (failures.Count >= 3)
            {
                break;
            }
        }

        Assert.True(failures.Count == 0, string.Join("\n---\n", failures));
    }

    [Fact]
    public void RandomHexText_NeverThrows()
    {
        Random rng = new Random(7);
        const string alphabet = "0123456789abcdefABCDEFxX ;\n\r\t-ZG";
        for (int i = 0; i < 5000; i++)
        {
            string text = new string(Enumerable.Range(0, rng.Next(0, 80)).Select(_ => alphabet[rng.Next(alphabet.Length)]).ToArray());
            HexLoadResult result = HexLoader.Parse(text);
            if (result.Success)
            {
                Assert.True(result.Words.Length <= WwpuCpu.ProgramSize);
            }
        }
    }

    private static string Escape(string text) => text.Length > 400 ? text[..400].Replace("\n", "\\n") + "…" : text.Replace("\n", "\\n");
}
