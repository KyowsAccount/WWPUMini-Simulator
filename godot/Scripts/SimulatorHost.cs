using System;
using System.Collections.Generic;
using Wwpu.Core;

namespace Wwpu.GodotApp;

/// <summary>
/// Ponte entre a interface Godot e <see cref="WwpuCpu"/>.
/// Não contém nenhuma lógica da CPU; consome apenas APIs públicas e <see cref="StepTrace"/>.
/// </summary>
public sealed class SimulatorHost
{
    public const int GridSide = 16;
    public const int PixelCount = GridSide * GridSide;
    public const int MaxTraceLines = 1000;

    private readonly bool[] _screenPixels = new bool[PixelCount];
    private readonly bool[] _videoBufferPixels = new bool[PixelCount];
    private readonly List<StepTrace> _traces = new List<StepTrace>();
    private readonly HashSet<byte> _breakpoints = new HashSet<byte>();

    public SimulatorHost(CpuVariant initialVariant)
    {
        Cpu = new WwpuCpu(new SimulatorOptions { Variant = initialVariant });
    }

    public WwpuCpu Cpu { get; }

    public AssemblyResult? LastAssembly { get; private set; }

    public HexLoadResult? LastHexLoad { get; private set; }

    public StepTrace? LastTrace { get; private set; }

    public string? CurrentFilePath { get; set; }

    public IReadOnlyList<StepTrace> Traces => _traces;

    public IReadOnlySet<byte> Breakpoints => _breakpoints;

    public ReadOnlySpan<bool> ScreenPixels => _screenPixels;

    public ReadOnlySpan<bool> VideoBufferPixels => _videoBufferPixels;

    public event Action<StepTrace>? Stepped;

    public event Action? StateChanged;

    public event Action? DisplayChanged;

    public event Action<AssemblyResult>? ProgramAssembled;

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
        LastHexLoad = result;
        if (result.Success)
        {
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
        StepTrace trace = Cpu.Step();
        LastTrace = trace;
        if (trace.Executed)
        {
            if (_traces.Count >= MaxTraceLines)
            {
                _traces.RemoveAt(0);
            }

            _traces.Add(trace);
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
            if (Cpu.Halted)
            {
                break;
            }

            if (i > 0 && stopOnBreakpoint && _breakpoints.Contains(Cpu.Pc))
            {
                break;
            }

            StepTrace trace = Cpu.Step();
            LastTrace = trace;
            if (trace.Executed)
            {
                if (_traces.Count >= MaxTraceLines)
                {
                    _traces.RemoveAt(0);
                }

                _traces.Add(trace);
                batch.Add(trace);
            }
            else
            {
                break;
            }

            if (stopOnDebugMode && Cpu.IsCfgOn(CfgMode.Debug))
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

    public int? GetCurrentPcLine1Based()
    {
        if (LastAssembly is null || !LastAssembly.Success)
        {
            return null;
        }

        int pc = Cpu.Pc;
        return pc < LastAssembly.AddressToLine.Length ? LastAssembly.AddressToLine[pc] : null;
    }

    private void ClearDisplaysAndTraces()
    {
        LastTrace = null;
        _traces.Clear();
        Array.Clear(_screenPixels);
        Array.Clear(_videoBufferPixels);
        DisplayChanged?.Invoke();
    }
}
