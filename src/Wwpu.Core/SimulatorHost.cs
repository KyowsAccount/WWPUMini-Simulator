using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Wwpu.Core;

public sealed record OutHistoryEntry(long Cycle, int Port, byte Value, int Pc);

/// <summary>Por que um lote de ciclos terminou. Prioridade: Halted, DebugMode, Breakpoint, CycleLimit.</summary>
public enum StopReason
{
    /// <summary>Executou todos os ciclos pedidos (fim normal de um lote por quadro).</summary>
    CycleLimit,
    Halted,
    DebugMode,
    Breakpoint
}

public sealed record BatchResult(IReadOnlyList<StepTrace> Traces, StopReason Reason);

/// <summary>
/// Sessão do simulador: CPU, programa montado, traces, histórico de OUT e breakpoints.
/// Sem dependência do Godot: a interface só consome esta classe e <see cref="StepTrace"/>.
/// </summary>
public sealed class SimulatorHost
{
    public const int GridSide = 16;
    public const int PixelCount = GridSide * GridSide;
    public const int MaxTraceLines = 1000;
    public const int MaxOutHistory = 64;

    private readonly List<StepTrace> _traces = new List<StepTrace>();
    private readonly List<OutHistoryEntry> _outHistory = new List<OutHistoryEntry>();
    private readonly HashSet<int> _breakpoints = new HashSet<int>();

    public SimulatorHost(CpuVariant initialVariant, GpuCommandTable? gpuCommands = null)
    {
        Cpu = new WwpuCpu(new SimulatorOptions { Variant = initialVariant });
        if (gpuCommands is not null)
        {
            Cpu.Gpu.CommandTable = gpuCommands;
        }

    }

    public WwpuCpu Cpu { get; }

    public AssemblyResult? LastAssembly { get; private set; }

    public HexLoadResult? LastHexLoad { get; private set; }

    public StepTrace? LastTrace { get; private set; }

    public StepTrace? LastAluTrace { get; private set; }

    public CpuSnapshot? PreviousSnapshot { get; private set; }

    public string? CurrentFilePath { get; set; }

    public IReadOnlyList<StepTrace> Traces => _traces;

    public IReadOnlyList<OutHistoryEntry> OutHistory => _outHistory;

    public IReadOnlySet<int> Breakpoints => _breakpoints;

    public ReadOnlySpan<bool> ScreenPixels => Cpu.Gpu.ScreenPixels;

    public ReadOnlySpan<bool> VideoBufferPixels => Cpu.Gpu.VideoBufferPixels;

    public event Action<StepTrace>? Stepped;

    public event Action? StateChanged;

    public event Action? DisplayChanged;

    public event Action<AssemblyResult>? ProgramAssembled;

    /// <summary>Monta o código sem alterar memória de programa, estado da CPU ou histórico.</summary>
    public AssemblyResult AssembleOnly(string source) =>
        Assembler.Assemble(source, Cpu.Options.Variant, Cpu.RamSize);

    public AssemblyResult AssembleAndLoad(string source, string? filePath = null) =>
        LoadAssembled(Assembler.Assemble(source, Cpu.Options.Variant, Cpu.RamSize), generatedAssembly: null, filePath);

    /// <summary>
    /// Carrega um programa já montado. As linhas do resultado são as do que o usuário vê no editor; para código gerado
    /// por um compilador, <paramref name="generatedAssembly"/> guarda o assembly resultante (para exibição).
    /// </summary>
    public AssemblyResult LoadAssembled(AssemblyResult result, string? generatedAssembly, string? filePath = null)
    {
        LastAssembly = result;
        LastHexLoad = null;
        GeneratedAssembly = generatedAssembly;
        if (filePath is not null)
        {
            CurrentFilePath = filePath;
        }

        if (result.Success)
        {
            Cpu.LoadProgram(result.Words);
            Cpu.Reset();
            ClearDisplaysAndTraces();
            StateChanged?.Invoke();
        }

        ProgramAssembled?.Invoke(result);
        return result;
    }

    /// <summary>Assembly gerado pelo compilador para o programa carregado (null quando o código-fonte já é assembly ou .hex).</summary>
    public string? GeneratedAssembly { get; private set; }

    public HexLoadResult LoadHex(string content, out string disassembledSource, string? filePath = null)
    {
        HexLoadResult result = HexLoader.Parse(content);
        if (result.Success)
        {
            LastHexLoad = result; // um .hex inválido não mexe no programa nem no mapa de linhas do que já está carregado
            if (filePath is not null)
            {
                CurrentFilePath = filePath;
            }

            LastAssembly = null;
            GeneratedAssembly = null;
            Cpu.LoadProgram(result.Words);
            Cpu.Reset();
            ClearDisplaysAndTraces();
            disassembledSource = string.Join("\n", Disassembler.DisassembleAll(result.Words, null, Cpu.RamSize));
            StateChanged?.Invoke();
        }
        else
        {
            disassembledSource = string.Empty;
        }

        return result;
    }

    public StepTrace Step()
    {
        CpuSnapshot before = Cpu.Snapshot(includeMemory: false); // sem RAM nem PM: uma cópia por passo tem de ser barata
        StepTrace trace = Cpu.Step();
        PreviousSnapshot = before;
        LastTrace = trace;
        if (trace.Executed)
        {
            RecordTrace(trace);
        }

        Stepped?.Invoke(trace);
        StateChanged?.Invoke();
        return trace;
    }

    /// <summary>
    /// Executa um lote de ciclos sem notificar a UI a cada passo. Um breakpoint no PC inicial não para o lote
    /// (dá para retomar parado nele). Devolve os últimos MaxTraceLines traces executados (o log não comporta mais) e o motivo da parada.
    /// </summary>
    public BatchResult RunBatch(int maxCycles, bool stopOnBreakpoint, bool stopOnDebugMode)
    {
        List<StepTrace> batch = new List<StepTrace>();
        for (int i = 0; i < maxCycles; i++)
        {
            // Debug ligado: o clock automático não avança (SPEC §4); só Step. Vale também para o primeiro ciclo do lote.
            if (Cpu.Halted || (stopOnDebugMode && Cpu.IsCfgOn(CfgMode.Debug)))
            {
                break;
            }

            if (i > 0 && stopOnBreakpoint && _breakpoints.Contains(Cpu.Pc))
            {
                break;
            }

            CpuSnapshot before = Cpu.Snapshot(includeMemory: false); // sem RAM nem PM: uma cópia por passo tem de ser barata
            StepTrace trace = Cpu.Step();
            PreviousSnapshot = before;
            LastTrace = trace;
            if (trace.Executed)
            {
                RecordTrace(trace);
                batch.Add(trace);
                if (batch.Count >= 2 * MaxTraceLines)
                {
                    batch.RemoveRange(0, batch.Count - MaxTraceLines); // só as últimas MaxTraceLines cabem no log: lotes de milhões de ciclos não guardam tudo
                }
            }
            else
            {
                break;
            }

            if (stopOnBreakpoint && _breakpoints.Contains(Cpu.Pc))
            {
                break;
            }
        }

        if (batch.Count > 0)
        {
            StateChanged?.Invoke();
        }

        if (batch.Count > MaxTraceLines)
        {
            batch.RemoveRange(0, batch.Count - MaxTraceLines);
        }

        StopReason reason =
            Cpu.Halted ? StopReason.Halted
            : stopOnDebugMode && Cpu.IsCfgOn(CfgMode.Debug) ? StopReason.DebugMode
            : stopOnBreakpoint && _breakpoints.Contains(Cpu.Pc) ? StopReason.Breakpoint
            : StopReason.CycleLimit;
        return new BatchResult(batch, reason);
    }

    public void Reset()
    {
        Cpu.Reset();
        ClearDisplaysAndTraces();
        StateChanged?.Invoke();
    }

    public void SetVariant(CpuVariant variant)
    {
        if (Cpu.Options.Variant == variant)
        {
            return;
        }

        Cpu.Options = Cpu.Options with { Variant = variant };
        StateChanged?.Invoke();
    }

    /// <summary>
    /// Escolhe o tamanho da RAM (128 padrão; 256, 1024, 4096 ou 65536). A RAM nova vem zerada e a CPU volta ao Reset
    /// (a memória de programa fica). Quem monta ou compila deve refazer o programa, porque os endereços dependem do tamanho.
    /// </summary>
    public void SetRamSize(int size)
    {
        if (Cpu.RamSize == size)
        {
            return;
        }

        Cpu.Options = Cpu.Options with { RamSize = size };
        Reset();
    }

    /// <summary>
    /// Tira o programa da memória (fica só NOP) e volta ao Reset. Usado quando o programa deixou de caber, por exemplo ao escolher uma
    /// RAM menor: o programa antigo foi feito para os endereços da RAM anterior e não deve continuar rodando na nova.
    /// </summary>
    public void UnloadProgram()
    {
        LastAssembly = null;
        LastHexLoad = null;
        GeneratedAssembly = null;
        Cpu.LoadProgram(System.Array.Empty<ushort>());
        Cpu.Reset();
        ClearDisplaysAndTraces();
        StateChanged?.Invoke();
    }

    public void SetIndirectMode(IndirectAddressMode mode)
    {
        if (Cpu.Options.IndirectMode == mode)
        {
            return;
        }

        Cpu.Options = Cpu.Options with { IndirectMode = mode };
        StateChanged?.Invoke();
    }

    public void SetBenchCfg(CfgMode mode, bool state)
    {
        Cpu.SetCfg(mode, state);
        StateChanged?.Invoke();
    }

    public void SetBenchRam(int address, byte value)
    {
        Cpu.WriteRam(address, value);
        StateChanged?.Invoke();
    }

    public void SetInputPort(int port, byte value)
    {
        Cpu.SetInput(port, value);
        StateChanged?.Invoke();
    }

    public void ClearTraces()
    {
        _traces.Clear();
        StateChanged?.Invoke();
    }

    public void ToggleBreakpoint(int address)
    {
        if (!_breakpoints.Add(address))
        {
            _breakpoints.Remove(address);
        }

        StateChanged?.Invoke();
    }

    public int? GetCurrentPcLine1Based() => GetSourceLine(Cpu.Pc);

    /// <summary>Linha (a partir de 1) do editor que gerou o endereço da PM. Para um .hex, o editor mostra a desmontagem: uma linha por palavra.</summary>
    public int? GetSourceLine(int address)
    {
        if (LastAssembly is { Success: true } asm)
        {
            return address >= 0 && address < asm.AddressToLine.Length ? asm.AddressToLine[address] : null;
        }

        return LastHexLoad is { } hex && address >= 0 && address < hex.Words.Length ? address + 1 : null;
    }

    /// <summary>Primeiro endereço da PM da linha (a partir de 1) do editor; null se a linha não tem instrução.</summary>
    public int? GetProgramAddress(int line)
    {
        if (LastAssembly is { Success: true } asm)
        {
            return asm.LineToAddress.TryGetValue(line, out int address) ? address : null;
        }

        return LastHexLoad is { } hex && line >= 1 && line <= hex.Words.Length ? line - 1 : null;
    }

    public IReadOnlyDictionary<int, string>? GetReverseLabels()
    {
        if (LastAssembly is null || !LastAssembly.Success || LastAssembly.Labels.Count == 0)
        {
            return null;
        }

        Dictionary<int, string> map = new Dictionary<int, string>();
        foreach (KeyValuePair<string, int> kv in LastAssembly.Labels)
        {
            map.TryAdd(kv.Value, kv.Key);
        }

        return map;
    }

    public static string FormatTraceChanges(StepTrace t)
    {
        List<string> changes = new List<string>();
        if (t.RegisterWrite is { Index: var wIdx, Value: var wVal, Applied: var wApplied, R0Latched: var r0Latched })
        {
            string latchTag = r0Latched ? "+R0" : string.Empty;
            changes.Add(wApplied
                ? $"R{wIdx}{latchTag}={wVal}(0x{wVal:X2})"
                : $"R{wIdx}<-{wVal}(ZeroReg)");
        }

        if (t.Alu is { FlagsUpdated: true })
        {
            changes.Add($"F[OF={(t.FlagsAfter.Of ? 1 : 0)},ZF={(t.FlagsAfter.Zf ? 1 : 0)},PF={(t.FlagsAfter.Pf ? 1 : 0)},NF={(t.FlagsAfter.Nf ? 1 : 0)}]");
        }

        if (t.Ram is { Kind: RamAccessKind.Write } ramW)
        {
            changes.Add(ramW.Applied
                ? $"RAM[{ramW.Address}]=0x{ramW.ValueOut:X2}"
                : $"RAM[{ramW.Address}](ROM)");
        }
        else if (t.Ram is { Kind: RamAccessKind.Read } ramR)
        {
            changes.Add($"RAM[{ramR.Address}]->0x{ramR.ValueOut:X2}");
        }

        if (t.Port is { Valid: true } port)
        {
            string dir = port.Direction == PortDirection.Input ? "IN" : "OUT";
            changes.Add($"{dir}{port.Port}=0x{port.Value:X2}");
        }

        if (t.Gpu is GpuEvent gpu)
        {
            string ret = gpu.ReturnValue.HasValue ? $"->{gpu.ReturnValue.Value}" : string.Empty;
            changes.Add($"GPU:{gpu.Name}{ret}");
        }

        if (t.BranchTaken)
        {
            changes.Add($"PC->{t.PcAfter}");
        }

        if (t.CfgBefore != t.CfgAfter)
        {
            changes.Add($"CFG=0x{t.CfgAfter:X2}");
        }

        if (t.HaltedAfter)
        {
            changes.Add("HLT");
        }

        foreach (string w in t.Warnings)
        {
            changes.Add($"AVISO:{w}");
        }

        return changes.Count > 0 ? string.Join(" ", changes) : "-";
    }

    public string ExportTracesCsv()
    {
        IReadOnlyDictionary<int, string>? labels = GetReverseLabels();
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("Ciclo,Instrucao,PC_Antes,PC_Depois,Palavra_Hex,Mnemonico,Desmontagem,Alteracoes,Avisos");
        foreach (StepTrace t in _traces)
        {
            string disasm = Disassembler.Disassemble(t.Decoded, labels);
            string changes = FormatTraceChanges(t);
            string warnings = t.Warnings.IsEmpty ? string.Empty : string.Join("; ", t.Warnings);
            sb.Append(t.Cycle).Append(',')
              .Append(t.InstructionCount).Append(',')
              .Append($"0x{t.PcBefore:X2}").Append(',')
              .Append($"0x{t.PcAfter:X2}").Append(',')
              .Append($"0x{t.Word:X4}").Append(',')
              .Append(EscapeCsv(t.Decoded.Mnemonic)).Append(',')
              .Append(EscapeCsv(disasm)).Append(',')
              .Append(EscapeCsv(changes)).Append(',')
              .Append(EscapeCsv(warnings)).AppendLine();
        }

        return sb.ToString();
    }

    private static string EscapeCsv(string field)
    {
        if (field.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0)
        {
            return $"\"{field.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
        }

        return field;
    }

    private void RecordTrace(StepTrace trace)
    {
        if (_traces.Count >= MaxTraceLines)
        {
            _traces.RemoveAt(0);
        }

        _traces.Add(trace);

        if (trace.Port is { Direction: PortDirection.Output, Valid: true } p)
        {
            if (_outHistory.Count >= MaxOutHistory)
            {
                _outHistory.RemoveAt(_outHistory.Count - 1);
            }

            _outHistory.Insert(0, new OutHistoryEntry(trace.Cycle, p.Port, p.Value, trace.PcBefore));
        }

        if (trace.Alu is not null)
        {
            LastAluTrace = trace;
        }

        if (trace.Gpu is not null)
        {
            DisplayChanged?.Invoke();
        }

    }

    private void ClearDisplaysAndTraces()
    {
        PreviousSnapshot = null;
        LastTrace = null;
        LastAluTrace = null;
        _traces.Clear();
        _outHistory.Clear();
        DisplayChanged?.Invoke();
    }
}
