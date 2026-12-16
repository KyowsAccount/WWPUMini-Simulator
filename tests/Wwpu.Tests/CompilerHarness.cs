using System;
using System.Collections.Generic;
using System.Linq;
using Wwpu.Compiler;
using Wwpu.Core;
using Xunit;

namespace Wwpu.Tests;

/// <summary>Compila, monta e executa um programa-fonte na CPU simulada, devolvendo o que saiu pelas portas.</summary>
internal static class CompilerHarness
{
    public sealed record Outcome(WwpuCpu Cpu, IReadOnlyList<(int Port, byte Value)> Writes, string Assembly)
    {
        /// <summary>Valores escritos na porta, na ordem.</summary>
        public IReadOnlyList<int> Port(int port) => Writes.Where(w => w.Port == port).Select(w => (int)w.Value).ToList();

        public IReadOnlyList<int> Out1 => Port(1);
    }

    public static CompileResult Compile(string source, SourceLanguage language, CpuVariant variant = CpuVariant.Normal, int ramSize = 128,
        GpuCommandTable? gpuCommands = null) =>
        SourceCompiler.Compile(source, language, variant, ramSize, gpuCommands);

    public static Outcome Run(string source, SourceLanguage language, CpuVariant variant = CpuVariant.Normal,
        int maxSteps = 400_000, IReadOnlyDictionary<int, byte>? inputs = null, int ramSize = 128)
    {
        CompileResult compiled = Compile(source, language, variant, ramSize);
        Assert.True(compiled.Success, "Compilação falhou:\n" + Describe(compiled) + "\n--- fonte ---\n" + source);

        AssemblyResult assembled = Assembler.Assemble(compiled.Assembly, variant, ramSize);
        Assert.True(assembled.Success,
            "Montagem falhou:\n" + string.Join("\n", assembled.Errors.Select(e => $"L{e.Line}: {e.Message}"))
            + "\n--- assembly ---\n" + compiled.Assembly);

        WwpuCpu cpu = new WwpuCpu(new SimulatorOptions { Variant = variant, RamSize = ramSize });
        cpu.LoadProgram(assembled.Words);
        if (inputs is not null)
        {
            foreach ((int port, byte value) in inputs)
            {
                cpu.SetInput(port, value);
            }
        }

        List<(int, byte)> writes = new();
        for (int i = 0; i < maxSteps && !cpu.Halted; i++)
        {
            StepTrace trace = cpu.Step();
            if (trace.Port is { Direction: PortDirection.Output, Valid: true } port)
            {
                writes.Add((port.Port, port.Value));
            }
        }

        Assert.True(cpu.Halted, "O programa não terminou em " + maxSteps + " passos.\n--- assembly ---\n" + compiled.Assembly);
        return new Outcome(cpu, writes, compiled.Assembly);
    }

    public static string Describe(CompileResult result) =>
        string.Join("\n", result.Diagnostics.Select(d => $"[{d.Severity} L{d.Line}:C{d.Column}] {d.Message}"));
}
