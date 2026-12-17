using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Godot;
using Wwpu.Core;

namespace Wwpu.GodotApp;

/// <summary>Montagem da janela: barra de controle, inspetor central, editor e ligação dos sinais.</summary>
public partial class Main
{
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

        _referenceWindow = new ReferenceWindow(Theme);
        AddChild(_referenceWindow);

        _generatedWindow = new GeneratedAssemblyWindow(Theme);
        _generatedWindow.UseAsAssemblyRequested += OnUseGeneratedAsAssembly;
        AddChild(_generatedWindow);

        // Diálogos de arquivo
        _openDialog = new FileDialog
        {
            Title = "Abrir programa (.asm, .c, .py ou .hex)",
            FileMode = FileDialog.FileModeEnum.OpenFile,
            Access = FileDialog.AccessEnum.Filesystem,
            UseNativeDialog = true
        };
        _openDialog.AddFilter("*.asm, *.as, *.c, *.h, *.py, *.hex", "Programas da WWPU Mini");
        _openDialog.AddFilter("*.asm, *.as", "Assembly WWPU Mini");
        _openDialog.AddFilter("*.c, *.h", "C");
        _openDialog.AddFilter("*.py", "Python");
        _openDialog.AddFilter("*.hex", "Hexadecimal WWPU Mini");
        _openDialog.FileSelected += OnOpenFileSelected;
        AddChild(_openDialog);

        _saveDialog = new FileDialog
        {
            Title = "Salvar programa (.asm, .c, .py ou .hex)",
            FileMode = FileDialog.FileModeEnum.SaveFile,
            Access = FileDialog.AccessEnum.Filesystem,
            UseNativeDialog = true
        };
        _saveDialog.AddFilter("*.asm", "Assembly WWPU Mini");
        _saveDialog.AddFilter("*.c", "C");
        _saveDialog.AddFilter("*.py", "Python");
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

        _runPauseButton = new Button { Text = "Executar (Espaço)", ThemeTypeVariation = UiThemeFactory.PrimaryButton };
        _runPauseButton.Pressed += ToggleRunPause;

        _stepButton = new Button { Text = "Passo (F10)" };
        _stepButton.Pressed += OnStepPressed;

        _nCyclesSpin = new SpinBox
        {
            MinValue = 1,
            MaxValue = 10000,
            Value = _settings.RunNCycles,
            CustomMinimumSize = new Vector2(82, 0),
            AccessibilityName = "Quantidade de ciclos de Executar N",
            TooltipText = "Quantos ciclos o botão \"Executar N\" roda de uma vez (1 a 10000)."
        };
        _nCyclesSpin.ValueChanged += value =>
        {
            _settings.RunNCycles = (int)value;
            _settings.Save();
        };

        _runNButton = new Button { Text = "Executar N", TooltipText = "Roda a quantidade de ciclos escolhida ao lado e pausa." };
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
            CustomMinimumSize = new Vector2(110, 20),
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            AccessibilityName = "Clock (Hz)",
            TooltipText = "Velocidade do clock, em escala logarítmica de 0,14 a 2000 Hz."
        };
        _clockSlider.ValueChanged += OnClockSliderChanged;

        _clockValueLabel = new Label { CustomMinimumSize = new Vector2(86, 0) };
        _realTimeButton = new Button { Text = "Tempo real (7 s)", TooltipText = "Ajusta o clock para o do hardware: uma instrução a cada 7 segundos (1/7 Hz)." };
        _realTimeButton.Pressed += OnRealTimePressed;

        _effectiveHzLabel = new Label { Text = "Efetivo: 0 Hz", CustomMinimumSize = new Vector2(152, 0) };
        _effectiveHzLabel.AddThemeColorOverride("font_color", UiThemeFactory.TextMuted);

        _pulseLamp = new PulseLamp { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        _runStateLabel = new Label
        {
            Text = "Pausada",
            ThemeTypeVariation = UiThemeFactory.Caption,
            CustomMinimumSize = new Vector2(80, 0)
        };
        row1.AddChild(_pulseLamp);
        row1.AddChild(new Label { Text = "WWPU Mini", ThemeTypeVariation = UiThemeFactory.Brand });
        row1.AddChild(_runStateLabel);
        row1.AddChild(new VSeparator());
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

        _referenceButton = new Button { Text = "Instruções (F1)" };
        _referenceButton.Pressed += ShowReference;

        Label ramLabel = new Label { Text = "RAM:" };
        _ramOption = new OptionButton
        {
            AccessibilityName = "Tamanho da RAM",
            TooltipText = "128 B é a RAM da WWPU Mini. Mais RAM (256 B, 1 KB, 4 KB, 64 KB) é uma extensão do simulador: a instrução BANK escolhe a janela de 256 bytes. Trocar remonta o programa."
        };
        _ramOption.AddItem("128 B (WWPU)", 128);
        _ramOption.AddItem("256 B", 256);
        _ramOption.AddItem("1 KB", 1024);
        _ramOption.AddItem("4 KB", 4096);
        _ramOption.AddItem("64 KB", 65536);
        _ramOption.Selected = Math.Max(0, Array.IndexOf(SimulatorSettings.RamSizes, _settings.RamSize));
        _ramOption.ItemSelected += OnRamSizeSelected;

        Label variantLabel = new Label { Text = "Variante:" };
        _variantOption = new OptionButton { AccessibilityName = "Variante da CPU", TooltipText = "Normal, GPU (4BAGP) ou Network: muda o mapa de portas." };
        _variantOption.AddItem("Normal", (int)CpuVariant.Normal);
        _variantOption.AddItem("GPU", (int)CpuVariant.Gpu);
        _variantOption.AddItem("Network", (int)CpuVariant.Network);
        _variantOption.Selected = (int)_settings.Variant;
        _variantOption.ItemSelected += OnVariantSelected;

        _fullscreenCheck = new CheckBox
        {
            Text = "Tela cheia (F11)",
            AccessibilityName = "Tela cheia",
            ButtonPressed = _settings.Fullscreen,
            TooltipText = "Alterna entre janela e tela cheia (F11). A escolha fica salva."
        };
        _fullscreenCheck.Toggled += SetFullscreen;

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

        _fileStatusLabel = new Label { Text = NoFileText };
        _fileStatusLabel.AddThemeColorOverride("font_color", UiThemeFactory.TextMuted);

        row2.AddChild(_assembleButton);
        row2.AddChild(_openButton);
        row2.AddChild(_saveButton);
        row2.AddChild(new VSeparator());
        row2.AddChild(_referenceButton);
        row2.AddChild(_fullscreenCheck);
        row2.AddChild(new VSeparator());
        row2.AddChild(variantLabel);
        row2.AddChild(_variantOption);
        row2.AddChild(ramLabel);
        row2.AddChild(_ramOption);
        row2.AddChild(_keyboardIn2Check);
        row2.AddChild(_fileStatusLabel);
        row2.AddChild(_effectiveHzLabel);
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
        Label title = new Label { Text = "Estado da CPU", ThemeTypeVariation = UiThemeFactory.PanelTitle };

        Label baseLbl = new Label { Text = "Base global:" };
        _baseOption = new OptionButton { AccessibilityName = "Base numérica global", TooltipText = "Como os valores aparecem em todas as abas." };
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

        // O Godot troca "." por "_" no nome do nó; os títulos das abas vêm daqui.
        string[] tabTitles = { "CPU", "RAM", "Programa", "Portas", "Estado", "Datapath" };
        for (int i = 0; i < tabTitles.Length; i++)
        {
            _centerTabs.SetTabTitle(i, tabTitles[i]);
        }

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
        _pmTab.SourceLineRequested += (line, focus) => _editorPanel.FocusSourceLine(line, focus);
        _editorPanel.BreakpointToggled += OnEditorBreakpointToggled;
        _editorPanel.LanguageChanged += OnLanguageChanged;
        _editorPanel.ViewGeneratedRequested += ShowGenerated;
        _editorPanel.CaretLineChanged += line => _pmTab.HighlightSourceLine(line);

        Window? win = GetWindow();
        if (win is not null)
        {
            win.FilesDropped += OnFilesDropped;
        }
    }
}
