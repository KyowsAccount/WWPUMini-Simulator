using System;
using System.Collections.Generic;
using Wwpu.Core;

namespace Wwpu.Compiler;

/// <summary>Erro de sintaxe: interrompe a análise (um por compilação).</summary>
public sealed class CompileException : Exception
{
    public CompileException(int line, int col, string message) : base(message)
    {
        Line = line;
        Col = col;
    }

    public int Line { get; }

    public int Col { get; }
}

/// <summary>Coleta erros e avisos (mesmo formato do montador: linha, coluna, mensagem).</summary>
public sealed class DiagnosticBag
{
    private readonly List<AssemblyDiagnostic> _items = new();
    private readonly HashSet<string> _seen = new();

    public IReadOnlyList<AssemblyDiagnostic> Items => _items;

    public bool HasErrors { get; private set; }

    public void Error(int line, int col, string message) => Add(line, col, message, DiagnosticSeverity.Error);

    public void Warning(int line, int col, string message) => Add(line, col, message, DiagnosticSeverity.Warning);

    private void Add(int line, int col, string message, DiagnosticSeverity severity)
    {
        if (!_seen.Add($"{severity}|{line}|{col}|{message}"))
        {
            return;
        }

        if (severity == DiagnosticSeverity.Error)
        {
            HasErrors = true;
        }

        _items.Add(new AssemblyDiagnostic(line, message, severity, col));
    }
}
