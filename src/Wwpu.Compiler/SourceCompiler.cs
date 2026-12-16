using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Wwpu.Core;

namespace Wwpu.Compiler;

/// <summary>
/// Resultado da compilação. <see cref="AsmLineToSourceLine"/> tem uma entrada por linha do assembly (índice 0 = linha 1):
/// a linha do código-fonte de onde ela veio, ou 0.
/// </summary>
public sealed record CompileResult(
    bool Success,
    string Assembly,
    ImmutableArray<AssemblyDiagnostic> Diagnostics,
    ImmutableArray<int> AsmLineToSourceLine)
{
    public ImmutableArray<AssemblyDiagnostic> Errors => Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).ToImmutableArray();

    public ImmutableArray<AssemblyDiagnostic> Warnings => Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Warning).ToImmutableArray();
}

/// <summary>Compila C ou Python (subconjuntos de 8 bits) para o assembly da WWPU Mini.</summary>
public static class SourceCompiler
{
    public static SourceLanguage DetectLanguage(string? path)
    {
        string ext = Path.GetExtension(path ?? "").ToLowerInvariant();
        return ext switch
        {
            ".c" or ".h" => SourceLanguage.C,
            ".py" => SourceLanguage.Python,
            _ => SourceLanguage.Assembly
        };
    }

    /// <summary>Extensões que o simulador abre como programa (as mesmas dos filtros do diálogo Abrir).</summary>
    public static bool IsProgramFile(string? path) =>
        Path.GetExtension(path ?? "").ToLowerInvariant() is ".asm" or ".as" or ".c" or ".h" or ".py" or ".hex";

    public static string DefaultExtension(SourceLanguage language) => language switch
    {
        SourceLanguage.C => ".c",
        SourceLanguage.Python => ".py",
        _ => ".asm"
    };

    /// <summary>
    /// Compila C ou Python. <paramref name="ramSize"/> é o tamanho da RAM escolhido (128 padrão): com mais de 256 bytes as variáveis acima
    /// do endereço 255 são acessadas com BANK, e cada vetor fica inteiro dentro de um banco de 256 bytes. <paramref name="gpuCommands"/>
    /// é a tabela de códigos da GPU em uso (print, pixel, show...); sem ela valem os códigos padrão 1..14.
    /// </summary>
    public static CompileResult Compile(string source, SourceLanguage language, CpuVariant variant = CpuVariant.Normal, int ramSize = 128, GpuCommandTable? gpuCommands = null)
    {
        string[] sourceLines = source.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        if (language == SourceLanguage.Assembly)
        {
            return new CompileResult(true, source, ImmutableArray<AssemblyDiagnostic>.Empty,
                Enumerable.Range(1, sourceLines.Length).ToImmutableArray());
        }

        DiagnosticBag diag = new();
        ProgramNode program;
        try
        {
            program = language == SourceLanguage.C ? CParser.Parse(source, diag) : PyParser.Parse(source, diag);
        }
        catch (CompileException ex)
        {
            diag.Error(ex.Line, ex.Col, ex.Message);
            return Failure(diag);
        }

        Resolver resolver = Resolver.Run(program, diag, ramSize);
        if (diag.HasErrors)
        {
            return Failure(diag);
        }

        // 1ª passada: tudo na RAM, só para medir quantos temporários as expressões pedem
        DiagnosticBag scratch = new();
        CodeGen first = new(program, resolver, scratch, variant, sourceLines, promote: 0, ramSize, gpuCommands);
        first.Generate();
        if (scratch.HasErrors)
        {
            foreach (AssemblyDiagnostic d in scratch.Items)
            {
                diag.Error(d.Line, d.Column, d.Message);
            }

            return Failure(diag);
        }

        // 2ª passada: as variáveis mais usadas ocupam os registradores que sobram
        int maxPromote = Math.Min(7 - first.MaxTemps, CodeGen.PromotionOrder(resolver).Count);
        CodeGen best = first;
        for (int k = maxPromote; k >= 1; k--)
        {
            DiagnosticBag attempt = new();
            CodeGen gen = new(program, resolver, attempt, variant, sourceLines, promote: k, ramSize, gpuCommands);
            gen.Generate();
            if (!attempt.HasErrors)
            {
                best = gen;
                break;
            }
        }

        foreach (AssemblyDiagnostic d in scratch.Items)
        {
            if (d.Severity == DiagnosticSeverity.Warning)
            {
                diag.Warning(d.Line, d.Column, d.Message);
            }
        }

        string assembly = string.Join("\n", best.Lines.Select(l => l.Text)) + "\n";
        ImmutableArray<int> map = best.Lines.Select(l => l.SourceLine).ToImmutableArray();
        return new CompileResult(true, assembly, diag.Items.ToImmutableArray(), map);
    }

    private static CompileResult Failure(DiagnosticBag diag) =>
        new(false, string.Empty, diag.Items.ToImmutableArray(), ImmutableArray<int>.Empty);
}
