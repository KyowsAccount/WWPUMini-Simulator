using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;

namespace Wwpu.Core;

public sealed record HexLoadResult(
    ImmutableArray<ushort> Words,
    ImmutableArray<AssemblyDiagnostic> Errors)
{
    public bool Success => Errors.IsEmpty;
}

/// <summary>Exportador e carregador de listas de palavras em hexadecimal (.hex).</summary>
public static class HexLoader
{
    public static string Export(IReadOnlyList<ushort> words)
    {
        if (words.Count == 0)
        {
            return string.Empty;
        }

        string[] lines = new string[words.Count];
        for (int i = 0; i < words.Count; i++)
        {
            lines[i] = words[i].ToString("X4", CultureInfo.InvariantCulture);
        }

        return string.Join("\n", lines);
    }

    public static HexLoadResult Parse(string content)
    {
        string normalized = (content ?? string.Empty).Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        string[] lines = normalized.Split('\n');

        List<ushort> words = new();
        List<AssemblyDiagnostic> errors = new();
        bool overflowReported = false;

        for (int i = 0; i < lines.Length; i++)
        {
            int lineNumber = i + 1;
            string line = lines[i];
            int commentIdx = line.IndexOf(';');
            if (commentIdx >= 0)
            {
                line = line[..commentIdx];
            }

            line = line.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            if (line.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                line = line[2..];
            }

            if (line.Length == 0 || line.Length > 4 || !IsAllHexDigits(line))
            {
                errors.Add(new AssemblyDiagnostic(
                    lineNumber,
                    $"Palavra hexadecimal inválida: '{lines[i].Trim()}' (esperado 1 a 4 dígitos hex).",
                    DiagnosticSeverity.Error));
                continue;
            }

            if (words.Count >= WwpuCpu.MaxProgramSize)
            {
                if (!overflowReported)
                {
                    errors.Add(new AssemblyDiagnostic(
                        lineNumber,
                        "Programa .hex excede o limite de 65.536 palavras da memória de programa.",
                        DiagnosticSeverity.Error));
                    overflowReported = true;
                }

                continue;
            }

            ushort word = ushort.Parse(line, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
            words.Add(word);
        }

        return new HexLoadResult(
            Words: errors.Count == 0 ? words.ToImmutableArray() : ImmutableArray<ushort>.Empty,
            Errors: errors.ToImmutableArray());
    }

    private static bool IsAllHexDigits(string s)
    {
        for (int i = 0; i < s.Length; i++)
        {
            if (!char.IsAsciiHexDigit(s[i]))
            {
                return false;
            }
        }

        return true;
    }
}
