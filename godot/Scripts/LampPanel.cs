using System;
using Godot;
using Wwpu.Core;

namespace Wwpu.GodotApp;

/// <summary>
/// Painel principal da esquerda: TELA 16×16 (1×1 ou 2×2), BUFFER DE VÍDEO recolhível,
/// controles de zoom/grade/bloom e stubs para display de caracteres e 7 segmentos.
/// </summary>
public partial class LampPanel : PanelContainer
{
    private LampMatrixControl _screenMatrix = null!;
    private LampMatrixControl _bufferMatrix = null!;
    private VBoxContainer _bufferSection = null!;
    private OptionButton _scaleOption = null!;
    private HSlider _zoomSlider = null!;
    private Label _zoomValueLabel = null!;
    private CheckBox _gridCheck = null!;
    private CheckBox _bloomCheck = null!;
    private CheckBox _bufferCheck = null!;
    private Label _textureSourceLabel = null!;
    private ScrollContainer _screenScroll = null!;
    private Label _charDisplayStubLabel = null!;
    private Label _numberDisplayStubLabel = null!;

    public event Action? DisplaySettingsChanged;

    public int SelectedPixelScale => _scaleOption.Selected == 1 ? 2 : 1;

    public int SelectedLampSizePx => (int)_zoomSlider.Value;

    public bool ShowGridLines => _gridCheck.ButtonPressed;

    public bool BloomEnabled => _bloomCheck.ButtonPressed;

    public bool ShowVideoBuffer => _bufferCheck.ButtonPressed;

    public void Initialize(SimulatorSettings settings)
    {
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;

        VBoxContainer root = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        root.AddThemeConstantOverride("separation", 8);
        AddChild(root);

        // Cabeçalho + controles visuais da grade
        HBoxContainer header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 8);
        Label title = new Label { Text = "Tela de lâmpadas", ThemeTypeVariation = UiThemeFactory.PanelTitle };
        header.AddChild(title);
        header.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _textureSourceLabel = new Label
        {
            Text = "",
            ThemeTypeVariation = UiThemeFactory.Caption,
            TooltipText = "Coloque lamp_off.png e lamp_on.png em godot/textures/ ou ./textures/ para substituir."
        };
        header.AddChild(_textureSourceLabel);
        root.AddChild(header);

        HFlowContainer toolbar = new HFlowContainer();
        toolbar.AddThemeConstantOverride("h_separation", 8);

        Label scaleLabel = new Label { Text = "Escala:" };
        _scaleOption = new OptionButton { AccessibilityName = "Escala da tela", TooltipText = "Cada pixel da tela da CPU vira 1×1 ou 2×2 lâmpadas." };
        _scaleOption.AddItem("1×1 (16×16)", 1);
        _scaleOption.AddItem("2×2 (32×32)", 2);
        _scaleOption.Selected = settings.PixelScale == 2 ? 1 : 0;
        _scaleOption.ItemSelected += _ => ApplyDisplaySettings();

        Label zoomLabel = new Label { Text = "Lâmpada:" };
        _zoomSlider = new HSlider
        {
            MinValue = 8,
            MaxValue = 32,
            Step = 8,
            Value = settings.LampSizePx,
            CustomMinimumSize = new Vector2(96, 20),
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            AccessibilityName = "Tamanho da lâmpada (px)",
            TooltipText = "Tamanho das lâmpadas; se não couber, a tela se ajusta sozinha."
        };
        _zoomValueLabel = new Label { Text = $"{settings.LampSizePx} px", CustomMinimumSize = new Vector2(44, 0) };
        _zoomSlider.ValueChanged += _ => ApplyDisplaySettings();

        _gridCheck = new CheckBox { Text = "Grade", ButtonPressed = settings.ShowGridLines };
        _gridCheck.Toggled += _ => ApplyDisplaySettings();

        _bloomCheck = new CheckBox { Text = "Brilho", ButtonPressed = settings.BloomEnabled };
        _bloomCheck.Toggled += _ => ApplyDisplaySettings();

        _bufferCheck = new CheckBox { Text = "Buffer", ButtonPressed = settings.ShowVideoBuffer };
        _bufferCheck.Toggled += _ => ApplyDisplaySettings();

        toolbar.AddChild(scaleLabel);
        toolbar.AddChild(_scaleOption);
        toolbar.AddChild(zoomLabel);
        toolbar.AddChild(_zoomSlider);
        toolbar.AddChild(_zoomValueLabel);
        toolbar.AddChild(_gridCheck);
        toolbar.AddChild(_bloomCheck);
        toolbar.AddChild(_bufferCheck);
        root.AddChild(toolbar);

        // Área principal: TELA + painel recolhível BUFFER DE VÍDEO
        HBoxContainer gridsRow = new HBoxContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        gridsRow.AddThemeConstantOverride("separation", 10);
        root.AddChild(gridsRow);

        VBoxContainer screenBox = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        Label screenLabel = new Label { Text = "Tela (16×16)", ThemeTypeVariation = UiThemeFactory.Caption };
        screenBox.AddChild(screenLabel);

        ScrollContainer screenScroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        _screenScroll = screenScroll;
        _screenScroll.Resized += () => ApplyDisplaySettings(emitSignal: false);
        CenterContainer screenCenter = new CenterContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        _screenMatrix = new LampMatrixControl();
        screenCenter.AddChild(_screenMatrix);
        screenScroll.AddChild(screenCenter);
        PanelContainer bezel = new PanelContainer
        {
            ThemeTypeVariation = UiThemeFactory.Bezel,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        bezel.AddChild(screenScroll);
        screenBox.AddChild(bezel);
        gridsRow.AddChild(screenBox);

        _bufferSection = new VBoxContainer
        {
            Visible = settings.ShowVideoBuffer,
            SizeFlagsVertical = SizeFlags.ShrinkBegin
        };
        Label bufferLabel = new Label { Text = "Buffer de vídeo", ThemeTypeVariation = UiThemeFactory.Caption };
        _bufferSection.AddChild(bufferLabel);

        PanelContainer bufferFrame = new PanelContainer();
        _bufferMatrix = new LampMatrixControl();
        _bufferMatrix.Configure(1, 8, showGridLines: true, bloomEnabled: false);
        bufferFrame.AddChild(_bufferMatrix);
        _bufferSection.AddChild(bufferFrame);
        gridsRow.AddChild(_bufferSection);

        // Displays inferiores: display de caracteres (buffer → MBC) e display de número (sem buffer)
        HBoxContainer stubRow = new HBoxContainer();
        stubRow.AddThemeConstantOverride("separation", 8);
        stubRow.AddChild(CreateStubPanel("Display de caracteres", "----------------", out _charDisplayStubLabel));
        stubRow.AddChild(CreateStubPanel("Display de número (7 segmentos)", "000", out _numberDisplayStubLabel));
        root.AddChild(stubRow);

        (Texture2D offTex, Texture2D onTex, string sourceDesc) = LampTextureProvider.LoadLampTextures();
        _screenMatrix.SetTextures(offTex, onTex);
        _bufferMatrix.SetTextures(offTex, onTex);
        _textureSourceLabel.Text = sourceDesc;

        ApplyDisplaySettings(emitSignal: false);
    }

    public void SetPixelScale(int scale)
    {
        _scaleOption.Selected = scale == 2 ? 1 : 0;
        ApplyDisplaySettings();
    }

    public void UpdateDisplays(ReadOnlySpan<bool> screenPixels, ReadOnlySpan<bool> videoBufferPixels)
    {
        _screenMatrix.SetPixels(screenPixels);
        _bufferMatrix.SetPixels(videoBufferPixels);
    }

    public void UpdateStubDisplays(string charDisplay, int? numberValue)
    {
        _charDisplayStubLabel.Text = string.IsNullOrEmpty(charDisplay) ? "----------------" : charDisplay;
        _numberDisplayStubLabel.Text = numberValue.HasValue ? $"{numberValue.Value:D3}" : "000";
    }

    private PanelContainer CreateStubPanel(string caption, string initialText, out Label valueLabel)
    {
        PanelContainer box = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ThemeTypeVariation = UiThemeFactory.InsetPanel,
            TooltipText = "Ainda sem comportamento definido no hardware: os comandos CHR, NMB e afins da GPU são provisórios."
        };
        VBoxContainer col = new VBoxContainer();
        Label title = new Label { Text = caption, ThemeTypeVariation = UiThemeFactory.Caption };

        valueLabel = new Label
        {
            Text = initialText,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        valueLabel.AddThemeColorOverride("font_color", UiThemeFactory.LampAmber);
        valueLabel.AddThemeFontSizeOverride("font_size", 18);

        col.AddChild(title);
        col.AddChild(valueLabel);
        box.AddChild(col);
        return box;
    }

    /// <summary>O tamanho escolhido vale como máximo: a tela 16×16 inteira tem que caber no espaço disponível.</summary>
    private int FitLampSize(int chosen) => LampFit.Size(
        Math.Min(_screenScroll.Size.X, _screenScroll.Size.Y) - 4f,
        LampMatrixControl.LogicalSide * SelectedPixelScale,
        chosen);

    private void ApplyDisplaySettings(bool emitSignal = true)
    {
        int chosen = Math.Clamp((int)_zoomSlider.Value, 8, 32);
        int lampSize = FitLampSize(chosen);
        _zoomValueLabel.Text = lampSize == chosen ? $"{chosen} px" : $"{chosen} px (ajustado: {lampSize})";
        _screenMatrix.Configure(SelectedPixelScale, lampSize, ShowGridLines, BloomEnabled);
        _bufferMatrix.Configure(1, 8, ShowGridLines, BloomEnabled);
        _bufferSection.Visible = ShowVideoBuffer;

        if (emitSignal)
        {
            DisplaySettingsChanged?.Invoke();
        }
    }
}
