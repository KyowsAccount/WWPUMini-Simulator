using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Godot;
using Wwpu.Core;

namespace Wwpu.GodotApp;

/// <summary>Controles de execução: executar, passo, clock, montar/carregar e variante.</summary>
public partial class Main
{
    private void ToggleRunPause()
    {
        if (!_running && _host.Cpu.IsCfgOn(CfgMode.Debug))
        {
            _traceBottomPanel.AppendNote("Modo Debug ligado: avance pelo botão Passo (F10).");
            return;
        }

        if (!_running && _host.Cpu.Halted)
        {
            _traceBottomPanel.AppendNote("CPU em HLT: use Reiniciar (Ctrl+R) para executar novamente.");
            return;
        }

        SetRunning(!_running);
        RefreshCenterInspector(forceAll: true);
    }

    private void SetRunning(bool running)
    {
        _running = running;
        _stepAccumulator = 0.0;
        _hzWindowElapsed = 0.0;
        _hzWindowSteps = 0;
        if (!running)
        {
            _effectiveHz = 0.0;
            UpdateEffectiveHzLabel();
        }

        _runPauseButton.Text = running ? "Pausar (Espaço)" : "Executar (Espaço)";
        UpdateRunState();
    }

    private void UpdateRunState()
    {
        bool halted = _host.Cpu.Halted;
        _runStateLabel.Text = halted ? "HLT" : _running ? "Executando" : "Pausada";
        _pulseLamp.SetHalted(halted);
    }

    private void OnStepPressed()
    {
        SetRunning(false);
        StepTrace trace = _host.Step();
        _traceBottomPanel.AppendTraces(new[] { trace });
        _pulseLamp.Pulse();
    }

    private void OnRunNCyclesPressed()
    {
        SetRunning(false);
        int count = Math.Clamp((int)_nCyclesSpin.Value, 1, 10000);
        BatchResult ran = _host.RunBatch(count, stopOnBreakpoint: true, stopOnDebugMode: false);
        _traceBottomPanel.AppendTraces(ran.Traces);
        if (ran.Traces.Count > 0)
        {
            _pulseLamp.Pulse();
        }

        RefreshAllViews(forceAllCenterTabs: true);
    }

    private void OnRunUntilHltPressed()
    {
        SetRunning(false);
        BatchResult batch = _host.RunBatch(MaxCyclesUntilHalt, stopOnBreakpoint: true, stopOnDebugMode: true);
        _traceBottomPanel.AppendTraces(batch.Traces);
        if (batch.Traces.Count > 0)
        {
            _pulseLamp.Pulse();
        }

        string? note = batch.Reason switch
        {
            StopReason.DebugMode => "Parado: modo CFG Debug ativado.",
            StopReason.Breakpoint => $"Parado no breakpoint em 0x{_host.Cpu.Pc:X2}.",
            StopReason.CycleLimit => $"Parado após limite de segurança ({MaxCyclesUntilHalt} ciclos).",
            _ => null
        };
        if (note is not null)
        {
            _traceBottomPanel.AppendNote(note);
        }

        RefreshAllViews(forceAllCenterTabs: true);
    }

    private void OnResetPressed()
    {
        SetRunning(false);
        _keyboardIn2Mask = 0;
        _host.Reset();
        _traceBottomPanel.Rebuild();
    }

    private void OnClockSliderChanged(double value)
    {
        _settings.ClockHz = ClockScale.SliderToHz(value);
        _settings.Save();
        UpdateClockLabel();
    }

    private void OnRealTimePressed()
    {
        _settings.ClockHz = ClockScale.RealTimeHz;
        _clockSlider.Value = ClockScale.HzToSlider(_settings.ClockHz);
        _settings.Save();
        UpdateClockLabel();
    }

    private void OnAssembleAndLoadPressed()
    {
        SetRunning(false);
        _keyboardIn2Mask = 0;
        _host.AssembleAndLoad(_editorPanel.Text);
        RefreshAllViews(forceAllCenterTabs: true);
    }

    private void OnSaveAssembleAndLoad()
    {
        if (!string.IsNullOrEmpty(_host.CurrentFilePath)
            && !Path.GetExtension(_host.CurrentFilePath).Equals(".hex", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                File.WriteAllText(_host.CurrentFilePath, _editorPanel.Text, Encoding.UTF8);
                UpdateFileStatusLabel(_host.CurrentFilePath);
            }
            catch (Exception ex)
            {
                _traceBottomPanel.AppendNote($"Erro ao salvar '{_host.CurrentFilePath}': {ex.Message}");
            }
        }

        OnAssembleAndLoadPressed();
    }

    private void OnVariantSelected(long index)
    {
        CpuVariant variant = (CpuVariant)(int)_variantOption.GetItemId((int)index);
        _settings.Variant = variant;
        _settings.Save();
        _host.SetVariant(variant);
    }
}
