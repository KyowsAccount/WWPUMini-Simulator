using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Godot;
using Wwpu.Compiler;
using Wwpu.Core;

namespace Wwpu.GodotApp;

/// <summary>
/// Janela principal do Simulador WWPU Mini: controles, grade de lâmpadas, inspetor completo,
/// datapath conceitual, editor assembly e log de execução recolhível.
/// </summary>
public partial class Main : Control
{
    private const int MaxStepsPerFrame = 200;
    private const int MaxCyclesUntilHalt = 2_000_000;

    private SimulatorSettings _settings = null!;
    private SimulatorHost _host = null!;

    private PulseLamp _pulseLamp = null!;
    private Label _runStateLabel = null!;
    private Button _referenceButton = null!;
    private GeneratedAssemblyWindow _generatedWindow = null!;
    private ReferenceWindow _referenceWindow = null!;
    private Button _runPauseButton = null!;
    private Button _stepButton = null!;
    private SpinBox _nCyclesSpin = null!;
    private Button _runNButton = null!;
    private Button _runUntilButton = null!;
    private Button _resetButton = null!;
    private HSlider _clockSlider = null!;
    private Label _clockValueLabel = null!;
    private Label _effectiveHzLabel = null!;
    private Button _realTimeButton = null!;
    private Button _assembleButton = null!;
    private Button _openButton = null!;
    private Button _saveButton = null!;
    private OptionButton _variantOption = null!;
    private CheckBox _keyboardIn2Check = null!;
    private CheckBox _fullscreenCheck = null!;
    private OptionButton _ramOption = null!;
    private Label _fileStatusLabel = null!;

    private LampPanel _lampPanel = null!;
    private OptionButton _baseOption = null!;
    private TabContainer _centerTabs = null!;
    private CpuRegsInspectorTab _cpuRegsTab = null!;
    private RamInspectorTab _ramTab = null!;
    private ProgramMemoryTab _pmTab = null!;
    private PortsPeripheralsTab _portsTab = null!;
    private FullStateTab _fullStateTab = null!;
    private DatapathPanel _datapathPanel = null!;

    private AssemblyEditorPanel _editorPanel = null!;
    private TraceBottomPanel _traceBottomPanel = null!;
    private VSplitContainer _mainVSplit = null!;

    private FileDialog _openDialog = null!;
    private FileDialog _saveDialog = null!;

    private bool _running;
    private bool _assembleAfterSave;
    private double _stepAccumulator;
    private double _hzWindowElapsed;
    private long _hzWindowSteps;
    private double _effectiveHz;
    private byte _keyboardIn2Mask;
    private ulong _lastPcHighlightMs;

    /// <summary>Acima de ~10 instruções por segundo não dá para ler cada passo: a UI mostra o estado em ritmo legível.</summary>
    private bool RunningFast => _running && _settings.ClockHz > 10.0;

    public override void _Ready()
    {
        Theme = UiThemeFactory.CreateTheme();
        _settings = SimulatorSettings.Load();
        // No build exportado res:// fica dentro do PCK; vale o arquivo ao lado do executável (o export o copia).
        _host = new SimulatorHost(_settings.Variant, GpuCommandTable.LoadFirstExisting(new[]
        {
            Path.Combine(OS.GetExecutablePath().GetBaseDir(), "gpu_commands.json"),
            ProjectSettings.GlobalizePath("res://gpu_commands.json")
        }));

        _host.SetRamSize(_settings.RamSize);
        BuildUi();
        ConnectSignals();
        FitWindowToScreen();
        ApplyWindowMode();

        // Monta o exemplo inicial A7 #15 para a máquina já iniciar pronta
        _host.AssembleAndLoad(_editorPanel.Text);
        RefreshAllViews(forceAllCenterTabs: true);
    }

    /// <summary>Dimensiona a janela pela área útil do monitor em uso, para caber em qualquer resolução.</summary>
    private void FitWindowToScreen()
    {
        Window win = GetWindow();
        win.ContentScaleFactor = (float)_settings.UiScale;
        if (win.Mode != Window.ModeEnum.Windowed)
        {
            return;
        }

        Rect2I usable = DisplayServer.ScreenGetUsableRect(DisplayServer.WindowGetCurrentScreen());
        WindowFit fit = WindowFit.Compute(usable.Size.X, usable.Size.Y);
        win.MinSize = new Vector2I(fit.MinWidth, fit.MinHeight);
        win.Size = new Vector2I(fit.Width, fit.Height);
        win.Position = usable.Position + (usable.Size - win.Size) / 2;
    }

    /// <summary>Tela cheia (sem borda, cobrindo o monitor) ou janela; ao sair da tela cheia o Godot devolve o tamanho e a posição anteriores.</summary>
    private void SetFullscreen(bool on)
    {
        _settings.Fullscreen = on;
        _settings.Save();
        ApplyWindowMode();
    }

    private void ApplyWindowMode()
    {
        GetWindow().Mode = _settings.Fullscreen ? Window.ModeEnum.Fullscreen : Window.ModeEnum.Windowed;
        _fullscreenCheck.SetPressedNoSignal(_settings.Fullscreen);
    }

    private void ChangeUiScale(double next)
    {
        _settings.UiScale = next <= 0 ? 1.0 : Math.Clamp(Math.Round(next, 1), SimulatorSettings.MinUiScale, SimulatorSettings.MaxUiScale);
        GetWindow().ContentScaleFactor = (float)_settings.UiScale;
        _settings.Save();
    }

    public override void _Process(double delta)
    {
        if (!_running)
        {
            return;
        }

        if (_host.Cpu.Halted || _host.Cpu.IsCfgOn(CfgMode.Debug))
        {
            SetRunning(false);
            RefreshAllViews(forceAllCenterTabs: true);
            return;
        }

        int due = ClockScale.TakeDueSteps(ref _stepAccumulator, delta, _settings.ClockHz, MaxStepsPerFrame);
        if (due > 0)
        {
            BatchResult batch = _host.RunBatch(due, stopOnBreakpoint: true, stopOnDebugMode: true);
            _hzWindowSteps += batch.Traces.Count;
            _traceBottomPanel.AppendTraces(batch.Traces);
            if (batch.Traces.Count > 0)
            {
                _pulseLamp.Pulse();
            }

            // CycleLimit é o fim normal de um lote por quadro: segue executando.
            if (batch.Reason != StopReason.CycleLimit)
            {
                if (batch.Reason == StopReason.DebugMode)
                {
                    _traceBottomPanel.AppendNote("Pausado: modo CFG Debug ativado.");
                }
                else if (batch.Reason == StopReason.Breakpoint)
                {
                    _traceBottomPanel.AppendNote($"Pausado no breakpoint em 0x{_host.Cpu.Pc:X2}.");
                }

                SetRunning(false);
                RefreshAllViews(forceAllCenterTabs: true);
            }
        }

        _hzWindowElapsed += delta;
        if (_hzWindowElapsed >= 0.5)
        {
            _effectiveHz = _hzWindowSteps / _hzWindowElapsed;
            _hzWindowSteps = 0;
            _hzWindowElapsed = 0.0;
            UpdateEffectiveHzLabel();
            if (_centerTabs.GetCurrentTabControl() == _cpuRegsTab)
            {
                _cpuRegsTab.RefreshView(_settings.DisplayBase, _running, _effectiveHz, RunningFast);
            }
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is not InputEventKey keyEvent)
        {
            return;
        }

        bool editorFocused = IsTextInputFocused();
        bool hasModifier = keyEvent.IsCommandOrControlPressed() || keyEvent.AltPressed;

        // Teclado -> IN 2 opcional (WASD + T Y J K => bits 0..7) quando o editor não tem foco e sem Ctrl/Alt
        if (_settings.KeyboardToIn2 && !keyEvent.Echo && TryMapGamepadKey(keyEvent.Keycode, out int bit))
        {
            byte nextMask = _keyboardIn2Mask;
            if (keyEvent.Pressed)
            {
                if (!editorFocused && !hasModifier)
                {
                    nextMask = (byte)(_keyboardIn2Mask | (1 << bit));
                }
            }
            else
            {
                // Sempre libera o bit ao soltar a tecla para evitar tecla presa se o foco mudou
                nextMask = (byte)(_keyboardIn2Mask & ~(1 << bit));
            }

            if (nextMask != _keyboardIn2Mask)
            {
                _keyboardIn2Mask = nextMask;
                _host.SetInputPort(2, _keyboardIn2Mask);
            }
        }

        if (!keyEvent.Pressed || keyEvent.Echo)
        {
            return;
        }

        bool ctrl = keyEvent.IsCommandOrControlPressed();
        if (ctrl && keyEvent.Keycode == Key.S && string.IsNullOrEmpty(_host.CurrentFilePath))
        {
            _assembleAfterSave = true;
            _saveDialog.PopupCenteredRatio(0.6f);
            GetViewport().SetInputAsHandled();
        }
        else if (keyEvent.Keycode == Key.F5 || (ctrl && keyEvent.Keycode == Key.S))
        {
            OnSaveAssembleAndLoad();
            GetViewport().SetInputAsHandled();
        }
        else if (keyEvent.Keycode == Key.F1)
        {
            ShowReference();
            GetViewport().SetInputAsHandled();
        }
        else if (keyEvent.Keycode == Key.F11)
        {
            SetFullscreen(!_settings.Fullscreen);
            GetViewport().SetInputAsHandled();
        }
        else if (keyEvent.Keycode == Key.F9)
        {
            OnEditorBreakpointToggled(_editorPanel.CaretLine1Based);
            GetViewport().SetInputAsHandled();
        }
        else if (keyEvent.Keycode == Key.F10)
        {
            OnStepPressed();
            GetViewport().SetInputAsHandled();
        }
        else if (ctrl && (keyEvent.Keycode == Key.Equal || keyEvent.Keycode == Key.Plus || keyEvent.Keycode == Key.KpAdd))
        {
            ChangeUiScale(_settings.UiScale + 0.1);
            GetViewport().SetInputAsHandled();
        }
        else if (ctrl && (keyEvent.Keycode == Key.Minus || keyEvent.Keycode == Key.KpSubtract))
        {
            ChangeUiScale(_settings.UiScale - 0.1);
            GetViewport().SetInputAsHandled();
        }
        else if (ctrl && (keyEvent.Keycode == Key.Key0 || keyEvent.Keycode == Key.Kp0))
        {
            ChangeUiScale(0);
            GetViewport().SetInputAsHandled();
        }
        else if (ctrl && keyEvent.Keycode == Key.R)
        {
            OnResetPressed();
            GetViewport().SetInputAsHandled();
        }
        else if (keyEvent.Keycode == Key.Space && !editorFocused)
        {
            ToggleRunPause();
            GetViewport().SetInputAsHandled();
        }
    }

    private void UpdateClockLabel()
    {
        double hz = _settings.ClockHz;
        _clockValueLabel.Text = hz < 10.0
            ? string.Format(CultureInfo.InvariantCulture, "{0:0.00} Hz", hz)
            : string.Format(CultureInfo.InvariantCulture, "{0:0} Hz", hz);
    }

    private void UpdateEffectiveHzLabel()
    {
        _effectiveHzLabel.Text = _effectiveHz <= 0.0
            ? "Efetivo: --"
            : string.Format(CultureInfo.InvariantCulture, "Efetivo: {0:0.0} Hz", _effectiveHz);
    }

    private void RefreshAllViews(bool forceAllCenterTabs)
    {
        _lampPanel.UpdateDisplays(_host.ScreenPixels, _host.VideoBufferPixels);
        _lampPanel.UpdateStubDisplays(_host.Cpu.Gpu.CharDisplayText, _host.Cpu.Gpu.NumberDisplayValue);
        ulong now = Time.GetTicksMsec();
        if (!RunningFast || now - _lastPcHighlightMs >= 100)
        {
            _editorPanel.HighlightPcLine(_host.GetCurrentPcLine1Based());
            _lastPcHighlightMs = now;
        }

        SyncEditorBreakpoints();
        UpdateRunState();
        RefreshCenterInspector(forceAllCenterTabs);
    }

    private void ShowReference()
    {
        if (_referenceWindow.Visible)
        {
            _referenceWindow.Hide();
            return;
        }

        _referenceWindow.ShowCentered();
    }

    private void OnEditorBreakpointToggled(int line)
    {
        if (_host.GetProgramAddress(line) is int address)
        {
            _host.ToggleBreakpoint((byte)address); // dispara StateChanged, que sincroniza a margem
            return;
        }

        _traceBottomPanel.AppendNote($"Breakpoint na linha {line}: monte o programa (F5) e escolha uma linha com instrução.");
        SyncEditorBreakpoints();
    }

    /// <summary>Breakpoints do host (endereços da PM) viram marcas nas linhas de código correspondentes.</summary>
    private void SyncEditorBreakpoints()
    {
        HashSet<int> lines = new HashSet<int>();
        foreach (byte address in _host.Breakpoints)
        {
            if (_host.GetSourceLine(address) is int line)
            {
                lines.Add(line);
            }
        }

        _editorPanel.SetBreakpointLines(lines);
    }

    private void RefreshCenterInspector(bool forceAll)
    {
        NumberBase numberBase = _settings.DisplayBase;
        Control? active = _centerTabs.GetCurrentTabControl();

        if (forceAll || active == _cpuRegsTab)
        {
            _cpuRegsTab.RefreshView(numberBase, _running, _effectiveHz, RunningFast);
        }

        if (forceAll || active == _ramTab)
        {
            _ramTab.RefreshView(numberBase);
        }

        if (forceAll || active == _pmTab)
        {
            _pmTab.RefreshView(numberBase);
        }

        if (forceAll || active == _portsTab)
        {
            _portsTab.RefreshView(numberBase);
        }

        if (forceAll || active == _fullStateTab)
        {
            _fullStateTab.RefreshView();
        }

        if (forceAll || active == _datapathPanel)
        {
            _datapathPanel.RefreshView(numberBase);
        }
    }

    private bool IsTextInputFocused()
    {
        if (_editorPanel.HasEditorFocus())
        {
            return true;
        }

        Control? owner = GetViewport()?.GuiGetFocusOwner();
        return owner is LineEdit or TextEdit;
    }

    private static bool TryMapGamepadKey(Key key, out int bit)
    {
        switch (key)
        {
            case Key.W: bit = 0; return true;
            case Key.A: bit = 1; return true;
            case Key.S: bit = 2; return true;
            case Key.D: bit = 3; return true;
            case Key.T: bit = 4; return true;
            case Key.Y: bit = 5; return true;
            case Key.J: bit = 6; return true;
            case Key.K: bit = 7; return true;
            default: bit = 0; return false;
        }
    }
}
