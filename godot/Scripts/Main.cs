using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Godot;
using Wwpu.Core;

namespace Wwpu.GodotApp;

/// <summary>
/// Janela principal do Simulador WWPU Mini: controles, grade de lâmpadas, painel de estado,
/// editor assembly e log de execução recolhível.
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
    private TabContainer _centerTabs = null!;
    private RichTextLabel _summaryText = null!;
    private AssemblyEditorPanel _editorPanel = null!;

    private Button _traceToggleButton = null!;
    private Label _traceCountLabel = null!;
    private TextEdit _traceLogEdit = null!;
    private VSplitContainer _mainVSplit = null!;

    private FileDialog _openDialog = null!;
    private FileDialog _saveDialog = null!;

    private bool _running;
    private double _stepAccumulator;
    private double _hzWindowElapsed;
    private long _hzWindowSteps;
    private double _effectiveHz;
    private byte _keyboardIn2Mask;
    private readonly StringBuilder _traceBuffer = new StringBuilder();

    public override void _Ready()
    {
        Theme = UiThemeFactory.CreateDarkMonospaceTheme();
        _settings = SimulatorSettings.Load();
        _host = new SimulatorHost(_settings.Variant);

        BuildUi();
        ConnectSignals();

        // Monta o exemplo inicial A7 #15 para a máquina já iniciar pronta
        _host.AssembleAndLoad(_editorPanel.Text);
        RefreshAllViews();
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
            RefreshAllViews();
            return;
        }

        _stepAccumulator += delta * _settings.ClockHz;
        int due = Math.Min((int)Math.Floor(_stepAccumulator), MaxStepsPerFrame);
        if (due > 0)
        {
            _stepAccumulator -= due;
            List<StepTrace> executed = _host.RunBatch(due, stopOnBreakpoint: true, stopOnDebugMode: true);
            _hzWindowSteps += executed.Count;
            AppendTraces(executed);

            if (_host.Cpu.Halted || _host.Cpu.IsCfgOn(CfgMode.Debug) || _host.Breakpoints.Contains(_host.Cpu.Pc))
            {
                SetRunning(false);
            }

            RefreshAllViews();
        }

        _hzWindowElapsed += delta;
        if (_hzWindowElapsed >= 0.5)
        {
            _effectiveHz = _hzWindowSteps / _hzWindowElapsed;
            _hzWindowSteps = 0;
            _hzWindowElapsed = 0.0;
            UpdateEffectiveHzLabel();
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is not InputEventKey keyEvent)
        {
            return;
        }

        bool editorFocused = IsTextInputFocused();

        // Teclado -> IN 2 opcional (WASD + T Y J K => bits 0..7) quando o editor não tem foco
        if (_settings.KeyboardToIn2 && !editorFocused && !keyEvent.Echo)
        {
            if (TryMapGamepadKey(keyEvent.Keycode, out int bit))
            {
                byte nextMask = keyEvent.Pressed
                    ? (byte)(_keyboardIn2Mask | (1 << bit))
                    : (byte)(_keyboardIn2Mask & ~(1 << bit));

                if (nextMask != _keyboardIn2Mask)
                {
                    _keyboardIn2Mask = nextMask;
                    _host.Cpu.SetInput(2, _keyboardIn2Mask);
                    RefreshCpuSummary();
                }
            }
        }

        if (!keyEvent.Pressed || keyEvent.Echo)
        {
            return;
        }

        bool ctrl = keyEvent.IsCommandOrControlPressed();
        if (keyEvent.Keycode == Key.F5 || (ctrl && keyEvent.Keycode == Key.S))
        {
            OnSaveAssembleAndLoad();
            GetViewport().SetInputAsHandled();
        }
        else if (keyEvent.Keycode == Key.F10)
        {
            OnStepPressed();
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
        ColorRect bg = new ColorRect
        {
            Color = UiThemeFactory.BgWindow
        };
        bg.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(bg);

        MarginContainer margin = new MarginContainer();
        margin.SetAnchorsPreset(LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", 8);
        margin.AddThemeConstantOverride("margin_top", 8);
        margin.AddThemeConstantOverride("margin_right", 8);
        margin.AddThemeConstantOverride("margin_bottom", 8);
        AddChild(margin);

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
            CustomMinimumSize = new Vector2(0, 460)
        };
        _mainVSplit.AddChild(workspaceHSplit);

        // Esquerda: Grade de lâmpadas
        _lampPanel = new LampPanel();
        _lampPanel.CustomMinimumSize = new Vector2(440, 0);
        _lampPanel.Initialize(_settings);
        workspaceHSplit.AddChild(_lampPanel);

        // Centro + Direita num segundo HSplit para dividir igualmente
        HSplitContainer centerRightSplit = new HSplitContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        workspaceHSplit.AddChild(centerRightSplit);

        // Centro: Painéis de estado (M3 base + espaço para M4)
        _centerTabs = BuildCenterTabs();
        centerRightSplit.AddChild(_centerTabs);

        // Direita: Editor assembly
        _editorPanel = new AssemblyEditorPanel { CustomMinimumSize = new Vector2(360, 0) };
        _editorPanel.Initialize();
        centerRightSplit.AddChild(_editorPanel);

        // Embaixo: Trace recolhível
        _mainVSplit.AddChild(BuildBottomTracePanel());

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
        AddChild(_saveDialog);
    }

    private PanelContainer BuildTopControlBar()
    {
        PanelContainer bar = new PanelContainer();
        VBoxContainer rows = new VBoxContainer();
        rows.AddThemeConstantOverride("separation", 6);
        bar.AddChild(rows);

        // Linha 1: Execução e clock
        HBoxContainer row1 = new HBoxContainer();
        row1.AddThemeConstantOverride("separation", 6);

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
            Value = SimulatorSettings.HzToSlider(_settings.ClockHz),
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

        // Linha 2: Arquivo, montagem, variante e opções
        HBoxContainer row2 = new HBoxContainer();
        row2.AddThemeConstantOverride("separation", 8);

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
            ButtonPressed = _settings.KeyboardToIn2
        };
        _keyboardIn2Check.Toggled += pressed =>
        {
            _settings.KeyboardToIn2 = pressed;
            _settings.Save();
            if (!pressed)
            {
                _keyboardIn2Mask = 0;
                _host.Cpu.SetInput(2, 0);
                RefreshCpuSummary();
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
        row2.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        row2.AddChild(_fileStatusLabel);
        rows.AddChild(row2);

        UpdateClockLabel();
        return bar;
    }

    private TabContainer BuildCenterTabs()
    {
        TabContainer tabs = new TabContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(360, 0)
        };

        VBoxContainer summaryTab = new VBoxContainer { Name = "Resumo CPU" };
        _summaryText = new RichTextLabel
        {
            BbcodeEnabled = true,
            SelectionEnabled = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        summaryTab.AddChild(_summaryText);
        tabs.AddChild(summaryTab);

        VBoxContainer m4Tab = new VBoxContainer { Name = "Inspetor (M4)" };
        m4Tab.AddThemeConstantOverride("separation", 6);
        Label info = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text =
                "Painéis detalhados previstos para o Marco M4:\n" +
                "• Flags (LEDs + última ALU)\n" +
                "• Registradores R0–R7 (marcas Ra/Rb/Rd)\n" +
                "• CPU interna e CFG (modo bancada)\n" +
                "• RAM 16×8 hex + ASCII (edição duplo clique)\n" +
                "• Memória de Programa (breakpoints e ligação endereço ↔ linha)\n" +
                "• Portas IN 1–5 / OUT 1–6\n" +
                "• GPU / Rede / Estado completo / Datapath conceitual"
        };
        info.AddThemeColorOverride("font_color", UiThemeFactory.TextMuted);
        m4Tab.AddChild(info);
        tabs.AddChild(m4Tab);

        return tabs;
    }

    private PanelContainer BuildBottomTracePanel()
    {
        PanelContainer panel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(0, 150)
        };
        VBoxContainer box = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        box.AddThemeConstantOverride("separation", 4);
        panel.AddChild(box);

        HBoxContainer header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 8);
        Label title = new Label { Text = "LOG DE EXECUÇÃO (TRACE)" };
        title.AddThemeColorOverride("font_color", UiThemeFactory.AccentWriteGreen);

        _traceCountLabel = new Label { Text = "0/1000 linhas" };
        _traceCountLabel.AddThemeColorOverride("font_color", UiThemeFactory.TextMuted);

        _traceToggleButton = new Button
        {
            Text = _settings.TraceExpanded ? "Recolher" : "Expandir"
        };
        _traceToggleButton.Pressed += OnToggleTrace;

        header.AddChild(title);
        header.AddChild(_traceCountLabel);
        header.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        header.AddChild(_traceToggleButton);
        box.AddChild(header);

        _traceLogEdit = new TextEdit
        {
            Editable = false,
            Visible = _settings.TraceExpanded,
            WrapMode = TextEdit.LineWrappingMode.None,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 110)
        };
        box.AddChild(_traceLogEdit);
        if (!_settings.TraceExpanded)
        {
            panel.CustomMinimumSize = new Vector2(0, 42);
        }

        return panel;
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
                RebuildTraceLog();
            }
        };

        _host.DisplayChanged += () =>
        {
            _lampPanel.UpdateDisplays(_host.ScreenPixels, _host.VideoBufferPixels);
        };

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
            AppendTraceNote("Modo Debug ligado: avance pelo botão Passo (F10).");
            return;
        }

        if (!_running && _host.Cpu.Halted)
        {
            AppendTraceNote("CPU em HLT: use Reiniciar (Ctrl+R) para executar novamente.");
            return;
        }

        SetRunning(!_running);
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
        AppendTraces(new[] { trace });
        RefreshAllViews();
    }

    private void OnRunNCyclesPressed()
    {
        SetRunning(false);
        int count = Math.Clamp((int)_nCyclesSpin.Value, 1, 10000);
        List<StepTrace> executed = _host.RunBatch(count, stopOnBreakpoint: true, stopOnDebugMode: false);
        AppendTraces(executed);
        RefreshAllViews();
    }

    private void OnRunUntilHltPressed()
    {
        SetRunning(false);
        List<StepTrace> executed = _host.RunBatch(MaxCyclesUntilHalt, stopOnBreakpoint: true, stopOnDebugMode: false);
        AppendTraces(executed);
        if (!_host.Cpu.Halted && executed.Count >= MaxCyclesUntilHalt)
        {
            AppendTraceNote($"Parado após limite de segurança ({MaxCyclesUntilHalt} ciclos).");
        }

        RefreshAllViews();
    }

    private void OnResetPressed()
    {
        SetRunning(false);
        _host.Reset();
        RebuildTraceLog();
        RefreshAllViews();
    }

    private void OnClockSliderChanged(double value)
    {
        _settings.ClockHz = SimulatorSettings.SliderToHz(value);
        _settings.Save();
        UpdateClockLabel();
    }

    private void OnRealTimePressed()
    {
        _settings.ClockHz = SimulatorSettings.RealTimeHz;
        _clockSlider.Value = SimulatorSettings.HzToSlider(_settings.ClockHz);
        _settings.Save();
        UpdateClockLabel();
    }

    private void OnAssembleAndLoadPressed()
    {
        SetRunning(false);
        _host.AssembleAndLoad(_editorPanel.Text);
        RefreshAllViews();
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
                AppendTraceNote($"Erro ao salvar '{_host.CurrentFilePath}': {ex.Message}");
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
        RefreshAllViews();
    }

    private void OnToggleTrace()
    {
        _settings.TraceExpanded = !_settings.TraceExpanded;
        _settings.Save();
        _traceLogEdit.Visible = _settings.TraceExpanded;
        _traceToggleButton.Text = _settings.TraceExpanded ? "Recolher" : "Expandir";
        if (_traceLogEdit.GetParent()?.GetParent() is Control panel)
        {
            panel.CustomMinimumSize = new Vector2(0, _settings.TraceExpanded ? 150 : 42);
        }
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
            return;
        }

        SetRunning(false);
        string content = File.ReadAllText(path, Encoding.UTF8);
        string ext = Path.GetExtension(path);
        if (ext.Equals(".hex", StringComparison.OrdinalIgnoreCase))
        {
            HexLoadResult res = _host.LoadHex(content, out string disasm, path);
            if (res.Success)
            {
                _editorPanel.Text = disasm;
                RebuildTraceLog();
            }

            _editorPanel.ShowHexLoadStatus(res);
            UpdateFileStatusLabel(path);
            RefreshAllViews();
            return;
        }

        _editorPanel.Text = content;
        _host.AssembleAndLoad(content, path);
        UpdateFileStatusLabel(path);
        RefreshAllViews();
    }

    private void OnSaveFileSelected(string path)
    {
        string ext = Path.GetExtension(path);
        if (ext.Equals(".hex", StringComparison.OrdinalIgnoreCase))
        {
            AssemblyResult res = _host.AssembleAndLoad(_editorPanel.Text);
            if (!res.Success)
            {
                AppendTraceNote("Não foi possível exportar .hex: corrija os erros de montagem.");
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

    private void RefreshAllViews()
    {
        _lampPanel.UpdateDisplays(_host.ScreenPixels, _host.VideoBufferPixels);
        _editorPanel.HighlightPcLine(_host.GetCurrentPcLine1Based());
        RefreshCpuSummary();
    }

    private void RefreshCpuSummary()
    {
        CpuSnapshot snap = _host.Cpu.Snapshot();
        StepTrace? last = _host.LastTrace;
        ushort currentWord = snap.ProgramMemory[snap.Pc];
        string disasm = Disassembler.Disassemble(currentWord);

        string greenHex = "#54d17a";
        string blueHex = "#5caff5";
        string mutedHex = "#949eb2";
        string warnHex = "#f2b946";

        StringBuilder sb = new StringBuilder();
        sb.AppendLine($"[b]Variante:[/b] {_host.Cpu.Options.Variant}    [b]Estado:[/b] {(snap.Halted ? $"[color={warnHex}]HLT (parada)[/color]" : "Pronta/Rodando")}");
        sb.AppendLine($"[b]PC:[/b] {snap.Pc} (0x{snap.Pc:X2})    [b]Ciclos:[/b] {snap.Cycles}    [b]Instruções:[/b] {snap.Instructions}");
        sb.AppendLine($"[b]Palavra atual:[/b] 0x{currentWord:X4} ({Convert.ToString(currentWord, 2).PadLeft(16, '0')})  →  [b]{disasm}[/b]");
        sb.AppendLine();

        string lockNote = CfgBits.IsOn(snap.Cfg, CfgMode.FlagsLock) ? $" [color={warnHex}](FlagsLock ATIVO)[/color]" : string.Empty;
        sb.AppendLine($"[b]Flags:[/b] OF={(snap.Flags.Of ? 1 : 0)}  !OF={(snap.Flags.NotOf ? 1 : 0)}  ZF={(snap.Flags.Zf ? 1 : 0)}  !ZF={(snap.Flags.NotZf ? 1 : 0)}  PF={(snap.Flags.Pf ? 1 : 0)}  NF={(snap.Flags.Nf ? 1 : 0)}{lockNote}");
        if (last?.Alu is AluTrace alu)
        {
            sb.AppendLine($"[color={mutedHex}]Última ALU: {alu.Operation} A={alu.InputA} B={alu.InputB} q={Convert.ToString(alu.RawResult, 2).PadLeft(9, '0')} r={alu.ByteResult} gravado={alu.WrittenByte}[/color]");
        }

        sb.AppendLine();
        sb.AppendLine("[b]Registradores:[/b]");
        for (int r = 0; r < WwpuCpu.RegisterCount; r++)
        {
            byte val = snap.Registers[r];
            bool wasWritten = last?.RegisterWrite is { Index: var wi, Applied: true } && wi == r;
            bool wasRead = false;
            if (last is not null)
            {
                foreach (RegisterRead rr in last.RegisterReads)
                {
                    if (rr.Index == r)
                    {
                        wasRead = true;
                        break;
                    }
                }
            }

            string tag = r == 0 && CfgBits.IsOn(snap.Cfg, CfgMode.ZeroReg) ? " (ZeroReg)" : string.Empty;
            string line = $"  R{r}: {val,3} (0x{val:X2}){tag}";
            if (wasWritten)
            {
                sb.AppendLine($"[color={greenHex}]{line}  ← escrito[/color]");
            }
            else if (wasRead)
            {
                sb.AppendLine($"[color={blueHex}]{line}  ← lido[/color]");
            }
            else
            {
                sb.AppendLine(line);
            }
        }

        sb.AppendLine();
        sb.Append("[b]CFG:[/b] ");
        for (int bit = 0; bit < 7; bit++)
        {
            CfgMode mode = (CfgMode)bit;
            bool on = CfgBits.IsOn(snap.Cfg, mode);
            sb.Append(on ? $"[color={warnHex}]{mode}=1[/color] " : $"{mode}=0 ");
        }

        sb.AppendLine();
        sb.AppendLine();
        sb.Append("[b]IN 1..5:[/b] ");
        for (int p = 1; p <= WwpuCpu.InputPortCount; p++)
        {
            sb.Append($"IN{p}=0x{snap.Inputs[p]:X2} ");
        }

        sb.AppendLine();
        sb.Append("[b]OUT 1..6:[/b] ");
        for (int p = 1; p <= WwpuCpu.OutputPortCount; p++)
        {
            sb.Append($"OUT{p}=0x{snap.Outputs[p]:X2} ");
        }

        _summaryText.Text = sb.ToString();
    }

    private void AppendTraces(IReadOnlyList<StepTrace> traces)
    {
        if (traces.Count == 0)
        {
            return;
        }

        // Reconstrói se passou do limite circular, senão apenas acrescenta
        if (_host.Traces.Count >= SimulatorHost.MaxTraceLines)
        {
            RebuildTraceLog();
            return;
        }

        foreach (StepTrace trace in traces)
        {
            _traceBuffer.AppendLine(FormatTraceLine(trace));
        }

        _traceLogEdit.Text = _traceBuffer.ToString();
        _traceLogEdit.SetCaretLine(Math.Max(0, _traceLogEdit.GetLineCount() - 1));
        _traceCountLabel.Text = $"{_host.Traces.Count}/{SimulatorHost.MaxTraceLines} linhas";
    }

    private void RebuildTraceLog()
    {
        _traceBuffer.Clear();
        foreach (StepTrace trace in _host.Traces)
        {
            _traceBuffer.AppendLine(FormatTraceLine(trace));
        }

        _traceLogEdit.Text = _traceBuffer.ToString();
        _traceLogEdit.SetCaretLine(Math.Max(0, _traceLogEdit.GetLineCount() - 1));
        _traceCountLabel.Text = $"{_host.Traces.Count}/{SimulatorHost.MaxTraceLines} linhas";
    }

    private void AppendTraceNote(string message)
    {
        _traceBuffer.AppendLine($"[aviso] {message}");
        _traceLogEdit.Text = _traceBuffer.ToString();
        _traceLogEdit.SetCaretLine(Math.Max(0, _traceLogEdit.GetLineCount() - 1));
    }

    private static string FormatTraceLine(StepTrace t)
    {
        string disasm = Disassembler.Disassemble(t.Decoded);
        List<string> changes = new List<string>();
        if (t.RegisterWrite is { Applied: true } rw)
        {
            changes.Add($"R{rw.Index}={rw.Value}(0x{rw.Value:X2})");
        }

        if (t.Alu is { FlagsUpdated: true })
        {
            changes.Add($"F[OF={(t.FlagsAfter.Of ? 1 : 0)},ZF={(t.FlagsAfter.Zf ? 1 : 0)},PF={(t.FlagsAfter.Pf ? 1 : 0)},NF={(t.FlagsAfter.Nf ? 1 : 0)}]");
        }

        if (t.Ram is { Kind: RamAccessKind.Write, Applied: true } ramW)
        {
            changes.Add($"RAM[{ramW.Address}]=0x{ramW.ValueOut:X2}");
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

        if (t.BranchTaken)
        {
            changes.Add($"PC->{t.PcAfter}");
        }

        if (t.HaltedAfter)
        {
            changes.Add("HLT");
        }

        foreach (string w in t.Warnings)
        {
            changes.Add($"AVISO:{w}");
        }

        string suffix = changes.Count > 0 ? string.Join(" ", changes) : "-";
        return $"#{t.Cycle,4}  PC:{t.PcBefore:X2}  {t.Word:X4}  {disasm,-18} | {suffix}";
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
