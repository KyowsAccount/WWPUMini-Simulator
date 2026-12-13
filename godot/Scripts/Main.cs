using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Godot;
using Wwpu.Core;

namespace Wwpu.GodotApp;

/// <summary>
/// Janela principal do Simulador WWPU Mini: controles, grade de lâmpadas, inspetor completo,
/// datapath conceitual, editor assembly e log de execução recolhível.
/// </summary>
public partial class Main : Control
{
    private const int MaxStepsPerFrame = 200;
    private const int MaxCyclesUntilHalt = 100000;

    private SimulatorSettings _settings = null!;
    private SimulatorHost _host = null!;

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

    public override void _Ready()
    {
        Theme = UiThemeFactory.CreateDarkMonospaceTheme();
        _settings = SimulatorSettings.Load();
        // No build exportado res:// fica dentro do PCK; vale o arquivo ao lado do executável (o export o copia).
        _host = new SimulatorHost(_settings.Variant, GpuCommandTable.LoadFirstExisting(new[]
        {
            Path.Combine(OS.GetExecutablePath().GetBaseDir(), "gpu_commands.json"),
            ProjectSettings.GlobalizePath("res://gpu_commands.json")
        }));

        BuildUi();
        ConnectSignals();
        FitWindowToScreen();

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

        _stepAccumulator += delta * _settings.ClockHz;
        int due = Math.Min((int)Math.Floor(_stepAccumulator), MaxStepsPerFrame);
        if (due > 0)
        {
            _stepAccumulator -= due;
            BatchResult batch = _host.RunBatch(due, stopOnBreakpoint: true, stopOnDebugMode: true);
            _hzWindowSteps += batch.Traces.Count;
            _traceBottomPanel.AppendTraces(batch.Traces);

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
                _cpuRegsTab.RefreshView(_settings.DisplayBase, _running, _effectiveHz);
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

    private void BuildUi()
    {
        ColorRect bg = new ColorRect { Color = UiThemeFactory.BgWindow };
        bg.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(bg);

        ScrollContainer rootScroll = new ScrollContainer();
        rootScroll.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(rootScroll);

        MarginContainer margin = new MarginContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        margin.AddThemeConstantOverride("margin_left", 8);
        margin.AddThemeConstantOverride("margin_top", 8);
        margin.AddThemeConstantOverride("margin_right", 8);
        margin.AddThemeConstantOverride("margin_bottom", 8);
        rootScroll.AddChild(margin);

        VBoxContainer outer = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        outer.AddThemeConstantOverride("separation", 8);
        margin.AddChild(outer);

        outer.AddChild(BuildTopControlBar());

        _mainVSplit = new VSplitContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        outer.AddChild(_mainVSplit);

        HSplitContainer workspaceHSplit = new HSplitContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 340)
        };
        _mainVSplit.AddChild(workspaceHSplit);

        // Esquerda: Grade de lâmpadas
        _lampPanel = new LampPanel { CustomMinimumSize = new Vector2(420, 0) };
        _lampPanel.Initialize(_settings);
        workspaceHSplit.AddChild(_lampPanel);

        // Centro + Direita
        HSplitContainer centerRightSplit = new HSplitContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        workspaceHSplit.AddChild(centerRightSplit);

        // Centro: Inspetor completo (seletor global de base + 6 abas)
        centerRightSplit.AddChild(BuildCenterInspectorPanel());

        // Direita: Editor assembly
        _editorPanel = new AssemblyEditorPanel { CustomMinimumSize = new Vector2(340, 0) };
        _editorPanel.Initialize();
        centerRightSplit.AddChild(_editorPanel);

        // Embaixo: Trace circular (1000 linhas + CSV)
        _traceBottomPanel = new TraceBottomPanel();
        _traceBottomPanel.Initialize(_host, _settings);
        _mainVSplit.AddChild(_traceBottomPanel);

        // Diálogos de arquivo
        _openDialog = new FileDialog
        {
            Title = "Abrir programa (.asm, .as ou .hex)",
            FileMode = FileDialog.FileModeEnum.OpenFile,
            Access = FileDialog.AccessEnum.Filesystem,
            UseNativeDialog = true
        };
        _openDialog.AddFilter("*.asm, *.as", "Assembly WWPU Mini");
        _openDialog.AddFilter("*.hex", "Hexadecimal WWPU Mini");
        _openDialog.FileSelected += OnOpenFileSelected;
        AddChild(_openDialog);

        _saveDialog = new FileDialog
        {
            Title = "Salvar programa (.asm ou .hex)",
            FileMode = FileDialog.FileModeEnum.SaveFile,
            Access = FileDialog.AccessEnum.Filesystem,
            UseNativeDialog = true
        };
        _saveDialog.AddFilter("*.asm", "Assembly WWPU Mini");
        _saveDialog.AddFilter("*.hex", "Hexadecimal WWPU Mini");
        _saveDialog.FileSelected += OnSaveFileSelected;
        _saveDialog.Canceled += () => _assembleAfterSave = false;
        AddChild(_saveDialog);
    }

    private PanelContainer BuildTopControlBar()
    {
        PanelContainer bar = new PanelContainer();
        VBoxContainer rows = new VBoxContainer();
        rows.AddThemeConstantOverride("separation", 6);
        bar.AddChild(rows);

        HFlowContainer row1 = new HFlowContainer();
        row1.AddThemeConstantOverride("h_separation", 6);
        row1.AddThemeConstantOverride("v_separation", 6);

        _runPauseButton = new Button { Text = "Executar (Espaço)" };
        _runPauseButton.Pressed += ToggleRunPause;

        _stepButton = new Button { Text = "Passo (F10)" };
        _stepButton.Pressed += OnStepPressed;

        _nCyclesSpin = new SpinBox
        {
            MinValue = 1,
            MaxValue = 10000,
            Value = _settings.RunNCycles,
            CustomMinimumSize = new Vector2(82, 0)
        };
        _nCyclesSpin.ValueChanged += value =>
        {
            _settings.RunNCycles = (int)value;
            _settings.Save();
        };

        _runNButton = new Button { Text = "Executar N" };
        _runNButton.Pressed += OnRunNCyclesPressed;

        _runUntilButton = new Button { Text = "Até HLT/BP" };
        _runUntilButton.Pressed += OnRunUntilHltPressed;

        _resetButton = new Button { Text = "Reiniciar (Ctrl+R)" };
        _resetButton.Pressed += OnResetPressed;

        Label clockCaption = new Label { Text = "Clock:" };
        _clockSlider = new HSlider
        {
            MinValue = 0.0,
            MaxValue = 1.0,
            Step = 0.005,
            Value = ClockScale.HzToSlider(_settings.ClockHz),
            CustomMinimumSize = new Vector2(150, 20),
            SizeFlagsVertical = SizeFlags.ShrinkCenter
        };
        _clockSlider.ValueChanged += OnClockSliderChanged;

        _clockValueLabel = new Label { CustomMinimumSize = new Vector2(86, 0) };
        _realTimeButton = new Button { Text = "Tempo real (7 s)" };
        _realTimeButton.Pressed += OnRealTimePressed;

        _effectiveHzLabel = new Label { Text = "Efetivo: 0 Hz" };
        _effectiveHzLabel.AddThemeColorOverride("font_color", UiThemeFactory.TextMuted);

        row1.AddChild(_runPauseButton);
        row1.AddChild(_stepButton);
        row1.AddChild(_nCyclesSpin);
        row1.AddChild(_runNButton);
        row1.AddChild(_runUntilButton);
        row1.AddChild(_resetButton);
        row1.AddChild(new VSeparator());
        row1.AddChild(clockCaption);
        row1.AddChild(_clockSlider);
        row1.AddChild(_clockValueLabel);
        row1.AddChild(_realTimeButton);
        row1.AddChild(_effectiveHzLabel);
        rows.AddChild(row1);

        HFlowContainer row2 = new HFlowContainer();
        row2.AddThemeConstantOverride("h_separation", 8);
        row2.AddThemeConstantOverride("v_separation", 6);

        _assembleButton = new Button { Text = "Montar + Carregar (F5)" };
        _assembleButton.Pressed += OnAssembleAndLoadPressed;

        _openButton = new Button { Text = "Abrir..." };
        _openButton.Pressed += () => _openDialog.PopupCenteredRatio(0.6f);

        _saveButton = new Button { Text = "Salvar..." };
        _saveButton.Pressed += () => _saveDialog.PopupCenteredRatio(0.6f);

        Label variantLabel = new Label { Text = "Variante:" };
        _variantOption = new OptionButton();
        _variantOption.AddItem("Normal", (int)CpuVariant.Normal);
        _variantOption.AddItem("GPU", (int)CpuVariant.Gpu);
        _variantOption.AddItem("Network", (int)CpuVariant.Network);
        _variantOption.Selected = (int)_settings.Variant;
        _variantOption.ItemSelected += OnVariantSelected;

        _keyboardIn2Check = new CheckBox
        {
            Text = "Teclado → IN 2 (WASD/TYJK)",
            ButtonPressed = _settings.KeyboardToIn2,
            TooltipText = "Na variante Network, IN 2 é a entrada de rede: o teclado a sobrescreve."
        };
        _keyboardIn2Check.Toggled += pressed =>
        {
            _settings.KeyboardToIn2 = pressed;
            _settings.Save();
            if (!pressed)
            {
                _keyboardIn2Mask = 0;
                _host.SetInputPort(2, 0);
            }
        };

        _fileStatusLabel = new Label { Text = "Arquivo: <sem arquivo> (arraste .asm/.hex)" };
        _fileStatusLabel.AddThemeColorOverride("font_color", UiThemeFactory.TextMuted);

        row2.AddChild(_assembleButton);
        row2.AddChild(_openButton);
        row2.AddChild(_saveButton);
        row2.AddChild(new VSeparator());
        row2.AddChild(variantLabel);
        row2.AddChild(_variantOption);
        row2.AddChild(_keyboardIn2Check);
        row2.AddChild(_fileStatusLabel);
        rows.AddChild(row2);

        UpdateClockLabel();
        return bar;
    }

    private PanelContainer BuildCenterInspectorPanel()
    {
        PanelContainer wrapper = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(440, 0)
        };

        VBoxContainer col = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        col.AddThemeConstantOverride("separation", 6);
        wrapper.AddChild(col);

        HBoxContainer topRow = new HBoxContainer();
        topRow.AddThemeConstantOverride("separation", 8);
        Label title = new Label { Text = "ESTADO DA CPU" };
        title.AddThemeColorOverride("font_color", UiThemeFactory.AccentReadBlue);

        Label baseLbl = new Label { Text = "Base global:" };
        _baseOption = new OptionButton();
        _baseOption.AddItem("Decimal", (int)NumberBase.Decimal);
        _baseOption.AddItem("Hexadecimal", (int)NumberBase.Hexadecimal);
        _baseOption.AddItem("Binário", (int)NumberBase.Binary);
        _baseOption.AddItem("Com sinal", (int)NumberBase.Signed);
        _baseOption.Selected = (int)_settings.DisplayBase;
        _baseOption.ItemSelected += index =>
        {
            _settings.DisplayBase = (NumberBase)(int)_baseOption.GetItemId((int)index);
            _settings.Save();
            RefreshCenterInspector(forceAll: true);
        };

        topRow.AddChild(title);
        topRow.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        topRow.AddChild(baseLbl);
        topRow.AddChild(_baseOption);
        col.AddChild(topRow);

        _centerTabs = new TabContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        col.AddChild(_centerTabs);

        _cpuRegsTab = new CpuRegsInspectorTab();
        _cpuRegsTab.Initialize(_host);
        _centerTabs.AddChild(_cpuRegsTab);

        _ramTab = new RamInspectorTab();
        _ramTab.Initialize(_host);
        _centerTabs.AddChild(_ramTab);

        _pmTab = new ProgramMemoryTab();
        _pmTab.Initialize(_host);
        _centerTabs.AddChild(_pmTab);

        _portsTab = new PortsPeripheralsTab();
        _portsTab.Initialize(_host);
        _centerTabs.AddChild(_portsTab);

        _fullStateTab = new FullStateTab();
        _fullStateTab.Initialize(_host);
        _centerTabs.AddChild(_fullStateTab);

        _datapathPanel = new DatapathPanel();
        _datapathPanel.Initialize(_host);
        _centerTabs.AddChild(_datapathPanel);

        return wrapper;
    }

    private void ConnectSignals()
    {
        _lampPanel.DisplaySettingsChanged += () =>
        {
            _settings.PixelScale = _lampPanel.SelectedPixelScale;
            _settings.LampSizePx = _lampPanel.SelectedLampSizePx;
            _settings.ShowGridLines = _lampPanel.ShowGridLines;
            _settings.BloomEnabled = _lampPanel.BloomEnabled;
            _settings.ShowVideoBuffer = _lampPanel.ShowVideoBuffer;
            _settings.Save();
        };

        _host.ProgramAssembled += result =>
        {
            _editorPanel.ApplyAssemblyResult(result);
            if (result.Success)
            {
                _traceBottomPanel.Rebuild();
            }
        };

        _host.StateChanged += () => RefreshAllViews(forceAllCenterTabs: !_running);

        _host.DisplayChanged += () =>
        {
            _lampPanel.UpdateDisplays(_host.ScreenPixels, _host.VideoBufferPixels);
            _lampPanel.UpdateStubDisplays(_host.Cpu.Gpu.CharDisplayText, _host.Cpu.Gpu.NumberDisplayValue);
        };

        _centerTabs.TabChanged += _ => RefreshCenterInspector(forceAll: false);
        _pmTab.SourceLineRequested += line => _editorPanel.FocusSourceLine(line);
        _editorPanel.BreakpointToggled += OnEditorBreakpointToggled;
        _editorPanel.CaretLineChanged += line => _pmTab.HighlightSourceLine(line);

        Window? win = GetWindow();
        if (win is not null)
        {
            win.FilesDropped += OnFilesDropped;
        }
    }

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
    }

    private void OnStepPressed()
    {
        SetRunning(false);
        StepTrace trace = _host.Step();
        _traceBottomPanel.AppendTraces(new[] { trace });
    }

    private void OnRunNCyclesPressed()
    {
        SetRunning(false);
        int count = Math.Clamp((int)_nCyclesSpin.Value, 1, 10000);
        _traceBottomPanel.AppendTraces(_host.RunBatch(count, stopOnBreakpoint: true, stopOnDebugMode: false).Traces);
        RefreshAllViews(forceAllCenterTabs: true);
    }

    private void OnRunUntilHltPressed()
    {
        SetRunning(false);
        BatchResult batch = _host.RunBatch(MaxCyclesUntilHalt, stopOnBreakpoint: true, stopOnDebugMode: true);
        _traceBottomPanel.AppendTraces(batch.Traces);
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

    private void OnOpenFileSelected(string path) => LoadFileFromPath(path);

    private void OnFilesDropped(string[] files)
    {
        if (files.Length > 0)
        {
            LoadFileFromPath(files[0]);
        }
    }

    private void LoadFileFromPath(string path)
    {
        if (!File.Exists(path))
        {
            _traceBottomPanel.AppendNote($"Arquivo não encontrado: {path}");
            return;
        }

        string content;
        try
        {
            content = File.ReadAllText(path, Encoding.UTF8);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _traceBottomPanel.AppendNote($"Não foi possível ler '{Path.GetFileName(path)}': {ex.Message}");
            return;
        }

        SetRunning(false);
        _keyboardIn2Mask = 0;
        string ext = Path.GetExtension(path);
        if (ext.Equals(".hex", StringComparison.OrdinalIgnoreCase))
        {
            HexLoadResult res = _host.LoadHex(content, out string disasm, path);
            if (res.Success)
            {
                _editorPanel.Text = disasm;
                _traceBottomPanel.Rebuild();
                UpdateFileStatusLabel(path);
            }

            _editorPanel.ShowHexLoadStatus(res);
            RefreshAllViews(forceAllCenterTabs: true);
            return;
        }

        _editorPanel.Text = content;
        _host.AssembleAndLoad(content, path);
        UpdateFileStatusLabel(path);
        RefreshAllViews(forceAllCenterTabs: true);
    }

    private void OnSaveFileSelected(string path)
    {
        bool assembleAfterSave = _assembleAfterSave;
        _assembleAfterSave = false;
        string ext = Path.GetExtension(path);
        try
        {
            if (ext.Equals(".hex", StringComparison.OrdinalIgnoreCase))
            {
                AssemblyResult res = _host.AssembleOnly(_editorPanel.Text);
                if (!res.Success)
                {
                    _traceBottomPanel.AppendNote("Não foi possível exportar .hex: corrija os erros de montagem.");
                    return;
                }

                File.WriteAllText(path, HexLoader.Export(res.Words) + "\n", Encoding.UTF8);
            }
            else
            {
                if (string.IsNullOrEmpty(ext))
                {
                    path += ".asm";
                }

                File.WriteAllText(path, _editorPanel.Text, Encoding.UTF8);
                _host.CurrentFilePath = path;
                UpdateFileStatusLabel(path);
                if (assembleAfterSave)
                {
                    OnAssembleAndLoadPressed();
                }
            }
        }
        catch (Exception ex)
        {
            _traceBottomPanel.AppendNote($"Erro ao salvar '{Path.GetFileName(path)}': {ex.Message}");
        }
    }

    private void UpdateFileStatusLabel(string path) =>
        _fileStatusLabel.Text = $"Arquivo: {Path.GetFileName(path)}";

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
        _editorPanel.HighlightPcLine(_host.GetCurrentPcLine1Based());
        SyncEditorBreakpoints();
        RefreshCenterInspector(forceAllCenterTabs);
    }

    private void OnEditorBreakpointToggled(int line)
    {
        if (_host.LastAssembly is { Success: true } asm && asm.LineToAddress.TryGetValue(line, out int address))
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
        if (_host.LastAssembly is { Success: true } asm)
        {
            foreach (byte address in _host.Breakpoints)
            {
                if (address < asm.AddressToLine.Length)
                {
                    lines.Add(asm.AddressToLine[address]);
                }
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
            _cpuRegsTab.RefreshView(numberBase, _running, _effectiveHz);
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
