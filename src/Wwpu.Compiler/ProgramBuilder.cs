using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Wwpu.Core;

namespace Wwpu.Compiler;

/// <summary>Programa montado (linhas sempre do código-fonte do usuário) e, se houve compilação, o assembly gerado.</summary>
public sealed record BuildOutput(AssemblyResult Assembly, string? GeneratedAssembly);

/// <summary>Do texto do editor (assembly, C ou Python) até as palavras de 16 bits, com as linhas do código-fonte.</summary>
public static class ProgramBuilder
{
    public static BuildOutput Build(string source, SourceLanguage language, CpuVariant variant, int ramSize = 128, GpuCommandTable? gpuCommands = null)
    {
        if (language == SourceLanguage.Assembly)
        {
            return new BuildOutput(Assembler.Assemble(source, variant, ramSize), null);
        }

        CompileResult compiled = SourceCompiler.Compile(source, language, variant, ramSize, gpuCommands);
        if (!compiled.Success)
        {
            return new BuildOutput(Empty(compiled.Errors, compiled.Warnings), null);
        }

        AssemblyResult assembled = Assembler.Assemble(compiled.Assembly, variant, ramSize);
        ImmutableArray<int> map = compiled.AsmLineToSourceLine;

        int SourceLine(int asmLine) => asmLine >= 1 && asmLine <= map.Length && map[asmLine - 1] > 0 ? map[asmLine - 1] : 1;

        ImmutableArray<AssemblyDiagnostic> warnings = compiled.Warnings
            .Concat(assembled.Warnings.Select(w => w with { Line = SourceLine(w.Line), Column = 0 }))
            .ToImmutableArray();

        if (!assembled.Success)
        {
            ImmutableArray<AssemblyDiagnostic> errors = assembled.Errors
                .Select(e => e with { Line = SourceLine(e.Line), Column = 0, Message = e.Message + " (no código gerado)" })
                .ToImmutableArray();
            return new BuildOutput(Empty(errors, warnings), compiled.Assembly);
        }

        ImmutableArray<int>.Builder addressToLine = ImmutableArray.CreateBuilder<int>(assembled.AddressToLine.Length);
        Dictionary<int, int> lineToAddress = new();
        for (int address = 0; address < assembled.AddressToLine.Length; address++)
        {
            int asmLine = assembled.AddressToLine[address];
            int line = asmLine >= 1 && asmLine <= map.Length ? map[asmLine - 1] : 0;
            addressToLine.Add(line);
            if (line > 0)
            {
                lineToAddress.TryAdd(line, address);
            }
        }

        AssemblyResult result = assembled with
        {
            AddressToLine = addressToLine.MoveToImmutable(),
            LineToAddress = lineToAddress.ToImmutableDictionary(),
            Warnings = warnings
        };
        return new BuildOutput(result, compiled.Assembly);
    }

    private static AssemblyResult Empty(IEnumerable<AssemblyDiagnostic> errors, IEnumerable<AssemblyDiagnostic> warnings) =>
        new(ImmutableArray<ushort>.Empty,
            ImmutableArray<int>.Empty,
            ImmutableDictionary<int, int>.Empty,
            ImmutableDictionary<string, int>.Empty,
            ImmutableDictionary<string, int>.Empty,
            errors.ToImmutableArray(),
            warnings.ToImmutableArray());
}
