using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Godot;
using Wwpu.Core;

namespace Wwpu.GodotApp;

public sealed record OutHistoryEntry(long Cycle, int Port, byte Value, byte Pc);

/// <summary>
/// Ponte entre a interface Godot e <see cref="WwpuCpu"/>.
/// Não contém nenhuma lógica da CPU; consome apenas APIs públicas e <see cref="StepTrace"/>.
/// </summary>
public sealed class SimulatorHost
{
    public const int GridSide = 16;
    public const int PixelCount = GridSide * GridSide;
    public const int MaxTraceLines = 1000;
    public const int MaxOutHistory = 64;

    private readonly List<StepTrace> _traces = new List<StepTrace>();
    private readonly List<OutHistoryEntry> _outHistory = new List<OutHistoryEntry>();
    private readonly HashSet<byte> _breakpoints = new HashSet<byte>();

    public SimulatorHost(CpuVariant initialVariant)
    {
        Cpu = new WwpuCpu(new SimulatorOptions { Variant = initialVariant });
        Cpu.Gpu.CommandTable = LoadGpuCommandTable();
        NetworkSwitch = new VirtualNetworkSwitch(nodeCount: 2) { Enabled = false };
        NetworkSwitch.AttachCpu(0, Cpu);
    }

    public WwpuCpu Cpu { get; }

    public VirtualNetworkSwitch NetworkSwitch { get; }

    public bool NetworkActive => Cpu.Options.Variant == CpuVariant.Network && NetworkSwitch.Enabled;

    public bool IsNetworkInput(int port) => NetworkActive && port is 1 or 2;

    public AssemblyResult? LastAssembly { get; private set; }

    public HexLoadResult? LastHexLoad { get; private set; }

    public StepTrace? LastTrace { get; private set; }

    public StepTrace? LastAluTrace { get; private set; }

    public CpuSnapshot? PreviousSnapshot { get; private set; }

    public string? CurrentFilePath { get; set; }

    public IReadOnlyList<StepTrace> Traces => _traces;

    public IReadOnlyList<OutHistoryEntry> OutHistory => _outHistory;

    public IReadOnlySet<byte> Breakpoints => _breakpoints;

    public ReadOnlySpan<bool> ScreenPixels => Cpu.Gpu.ScreenPixels;

    public ReadOnlySpan<bool> VideoBufferPixels => Cpu.Gpu.VideoBufferPixels;

    public event Action<StepTrace>? Stepped;

    public event Action? StateChanged;

    public event Action? DisplayChanged;

    public event Action<AssemblyResult>? ProgramAssembled;

    /// <summary>Monta o código sem alterar memória de programa, estado da CPU ou histórico.</summary>
    public AssemblyResult AssembleOnly(string source) =>
        Assembler.Assemble(source, Cpu.Options.Variant);

    public AssemblyResult AssembleAndLoad(string source, string? filePath = null)
    {
        AssemblyResult result = Assembler.Assemble(source, Cpu.Options.Variant);
        LastAssembly = result;
        LastHexLoad = null;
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

    public HexLoadResult LoadHex(string content, out string disassembledSource, string? filePath = null)
    {
        HexLoadResult result = HexLoader.Parse(content);
        if (result.Success)
        {
            LastHexLoad = result;
            if (filePath is not null)
            {
                CurrentFilePath = filePath;
            }

            LastAssembly = null;
            Cpu.LoadProgram(result.Words);
            Cpu.Reset();
            ClearDisplaysAndTraces();
            disassembledSource = string.Join("\n", Disassembler.DisassembleAll(result.Words));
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
        CpuSnapshot before = Cpu.Snapshot();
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

    /// <summary>Executa um lote de ciclos sem notificar a UI a cada passo; retorna os traces executados.</summary>
    public List<StepTrace> RunBatch(int maxCycles, bool stopOnBreakpoint, bool stopOnDebugMode)
    {
        List<StepTrace> batch = new List<StepTrace>();
        for (int i = 0; i < maxCycles; i++)
        {
            if (Cpu.Halted || (stopOnDebugMode && Cpu.IsCfgOn(CfgMode.Debug)))
            {
                break;
            }

            if (i > 0 && stopOnBreakpoint && _breakpoints.Contains(Cpu.Pc))
            {
                break;
            }

            CpuSnapshot before = Cpu.Snapshot();
            StepTrace trace = Cpu.Step();
            PreviousSnapshot = before;
            LastTrace = trace;
            if (trace.Executed)
            {
                RecordTrace(trace);
                batch.Add(trace);
            }
            else
            {
                break;
            }
        }

        if (batch.Count > 0)
        {
            StateChanged?.Invoke();
        }

        return batch;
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
        RefreshNetworkInputs();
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

    public void SetNetworkSwitchEnabled(bool enabled)
    {
        NetworkSwitch.Enabled = enabled;
        RefreshNetworkInputs();
    }

    private void RefreshNetworkInputs()
    {
        if (NetworkActive)
        {
            // A fila RX pode ter ficado pendente enquanto outra variante usava IN 1 e IN 2.
            NetworkSwitch.AttachCpu(0, Cpu);
        }

        StateChanged?.Invoke();
    }

    public void SetNetworkLoopback(bool loopback)
    {
        NetworkSwitch.LoopbackEnabled = loopback;
        StateChanged?.Invoke();
    }

    public void SetNetworkAutoEcho(bool autoEcho)
    {
        NetworkSwitch.AutoEchoPeer = autoEcho;
        StateChanged?.Invoke();
    }

    public void SendFromVirtualPeer(byte payload)
    {
        if (!NetworkActive)
        {
            return;
        }

        NetworkSwitch.InjectPacket(1, 0, payload, Cpu.Cycles);
        StateChanged?.Invoke();
    }

    public void ClearNetworkLog()
    {
        NetworkSwitch.ClearLog();
        StateChanged?.Invoke();
    }

    public void SetBenchCfg(CfgMode mode, bool state)
    {
        Cpu.SetCfg(mode, state);
        StateChanged?.Invoke();
    }

    public void SetBenchRam(byte address, byte value)
    {
        Cpu.WriteRam(address, value);
        StateChanged?.Invoke();
    }

    public void SetInputPort(int port, byte value)
    {
        if (IsNetworkInput(port))
        {
            return;
        }

        Cpu.SetInput(port, value);
        StateChanged?.Invoke();
    }

    public void ClearTraces()
    {
        _traces.Clear();
        StateChanged?.Invoke();
    }

    public void ToggleBreakpoint(byte address)
    {
        if (!_breakpoints.Add(address))
        {
            _breakpoints.Remove(address);
        }

        StateChanged?.Invoke();
    }

    public int? GetCurrentPcLine1Based() => GetSourceLine(Cpu.Pc);

    public int? GetSourceLine(int address)
    {
        if (LastAssembly is { Success: true } asm)
        {
            return address >= 0 && address < asm.AddressToLine.Length ? asm.AddressToLine[address] : null;
        }

        // O editor mostra a desmontagem do .hex, uma linha por palavra, sem os comentários do arquivo.
        return LastHexLoad is { } hex && address >= 0 && address < hex.Words.Length ? address + 1 : null;
    }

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

        if (NetworkActive)
        {
            NetworkSwitch.ProcessTrace(0, trace);
            NetworkSwitch.PumpAutoEcho(1, trace.Cycle);
        }
    }

    private void ClearDisplaysAndTraces()
    {
        PreviousSnapshot = null;
        LastTrace = null;
        LastAluTrace = null;
        _traces.Clear();
        _outHistory.Clear();
        NetworkSwitch.Reset();
        DisplayChanged?.Invoke();
    }

    private static GpuCommandTable LoadGpuCommandTable()
    {
        string exeDir = OS.GetExecutablePath().GetBaseDir();
        string[] candidates = new string[]
        {
            Path.Combine(exeDir, "gpu_commands.json"),
            ProjectSettings.GlobalizePath("res://gpu_commands.json")
        };

        foreach (string path in candidates)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                continue;
            }

            try
            {
                return GpuCommandTable.LoadFromJson(File.ReadAllText(path, Encoding.UTF8));
            }
            catch
            {
                // Se o JSON estiver inválido, cai para o próximo candidato ou tabela padrão.
            }
        }

        return GpuCommandTable.Default;
    }
}
