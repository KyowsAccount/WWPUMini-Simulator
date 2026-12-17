using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Godot;
using Wwpu.Compiler;
using Wwpu.Core;

namespace Wwpu.GodotApp;

/// <summary>Controles de execução: executar, passo, clock, montar/carregar e variante.</summary>
public partial class Main
{
    private const string DebugModeNote = "Modo Debug ligado: avance pelo botão Passo (F10).";

    private void ToggleRunPause()
    {
        if (!_running && _host.Cpu.IsCfgOn(CfgMode.Debug))
        {
            _traceBottomPanel.AppendNote(DebugModeNote);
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
            // rodando rápido o realce é espaçado; ao parar ele tem que ficar na instrução certa
            _editorPanel.HighlightPcLine(_host.GetCurrentPcLine1Based());
        }

        // o botão guarda a maior largura que já teve: se encolhesse, a barra inteira andaria a cada Executar/Pausar
        _runPauseButton.CustomMinimumSize = new Vector2(Math.Max(_runPauseButton.CustomMinimumSize.X, _runPauseButton.Size.X), 0);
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
        BatchResult ran = _host.RunBatch(count, stopOnBreakpoint: true, stopOnDebugMode: true);
        _traceBottomPanel.AppendTraces(ran.Traces);
        if (ran.Traces.Count > 0)
        {
            _pulseLamp.Pulse();
        }

        if (ran.Reason == StopReason.DebugMode)
        {
            _traceBottomPanel.AppendNote(DebugModeNote);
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
            StopReason.DebugMode => DebugModeNote,
            StopReason.Breakpoint => $"Parado no breakpoint em 0x{_host.Cpu.Pc:X2}.",
            StopReason.CycleLimit => $"Parado após limite de segurança ({MaxCyclesUntilHalt:N0} ciclos); clique de novo para continuar.",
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
        BuildAndLoad(_editorPanel.Text, null);
        RefreshAllViews(forceAllCenterTabs: true);
    }

    /// <summary>Monta (assembly) ou compila (C, Python) o texto e carrega; as linhas do resultado são as do editor.</summary>
    private AssemblyResult BuildAndLoad(string text, string? filePath)
    {
        BuildOutput build = ProgramBuilder.Build(text, _editorPanel.Language, _host.Cpu.Options.Variant, _host.Cpu.RamSize, _host.Cpu.Gpu.CommandTable);
        _host.LoadAssembled(build.Assembly, build.GeneratedAssembly, filePath);
        _editorPanel.SetGeneratedAvailable(build.GeneratedAssembly is not null);
        return build.Assembly;
    }

    private void UpdateAssembleButtonText() =>
        _assembleButton.Text = _editorPanel.Language == SourceLanguage.Assembly ? "Montar + Carregar (F5)" : "Compilar + Carregar (F5)";

    private static string SampleFor(SourceLanguage language) => language switch
    {
        SourceLanguage.C => LanguageGuide.CExample,
        SourceLanguage.Python => LanguageGuide.PythonExample,
        _ => AssemblyEditorPanel.DefaultSampleProgram
    };

    private void OnLanguageChanged(SourceLanguage language)
    {
        UpdateAssembleButtonText();

        // trocar de linguagem com o exemplo (ou nada) no editor traz o exemplo da nova linguagem
        string text = _editorPanel.Text;
        if (string.IsNullOrWhiteSpace(text)
            || text == AssemblyEditorPanel.DefaultSampleProgram
            || text == LanguageGuide.CExample
            || text == LanguageGuide.PythonExample)
        {
            _editorPanel.Text = SampleFor(language);
        }

        // o arquivo aberto é de outra linguagem: não regravar por cima dele
        if (!string.IsNullOrEmpty(_host.CurrentFilePath)
            && SourceCompiler.DetectLanguage(_host.CurrentFilePath) != language)
        {
            _host.CurrentFilePath = null;
            _fileStatusLabel.Text = NoFileText;
        }
    }

    private void ShowGenerated()
    {
        if (_host.GeneratedAssembly is { } text)
        {
            _generatedWindow.ShowAssembly(text);
        }
    }

    private void OnUseGeneratedAsAssembly(string text)
    {
        _editorPanel.SetLanguage(SourceLanguage.Assembly);
        UpdateAssembleButtonText();
        _editorPanel.Text = text;
        _host.CurrentFilePath = null;
        _fileStatusLabel.Text = NoFileText;
        OnAssembleAndLoadPressed();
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

    /// <summary>Muda o tamanho da RAM (zera a RAM, volta ao Reset) e remonta o programa do editor, porque os endereços dependem dele.</summary>
    private void OnRamSizeSelected(long index)
    {
        int size = _ramOption.GetItemId((int)index);
        _settings.RamSize = size;
        _settings.Save();
        _host.SetRamSize(size);
        OnAssembleAndLoadPressed();
        if (_host.LastAssembly is { Success: false })
        {
            // o programa não cabe na RAM escolhida: o antigo, feito para a RAM anterior, não pode continuar rodando nela
            _host.UnloadProgram();
            RefreshAllViews(forceAllCenterTabs: true);
        }
    }

    private void OnVariantSelected(long index)
    {
        CpuVariant variant = (CpuVariant)(int)_variantOption.GetItemId((int)index);
        _settings.Variant = variant;
        _settings.Save();
        _host.SetVariant(variant);
    }
}
