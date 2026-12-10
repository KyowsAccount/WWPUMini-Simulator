using Godot;

namespace Wwpu.GodotApp;

/// <summary>Tema escuro com fonte monoespaçada e paleta de destaque consistente para toda a UI.</summary>
public static class UiThemeFactory
{
    // Grafite neutro + âmbar de destaque; textos >= 7:1 e bordas de controles >= 3:1 sobre o fundo.
    public static readonly Color BgWindow = new Color(0.075f, 0.075f, 0.080f);
    public static readonly Color BgPanel = new Color(0.118f, 0.118f, 0.125f);
    public static readonly Color BgControl = new Color(0.165f, 0.165f, 0.175f);
    public static readonly Color BgControlHover = new Color(0.225f, 0.220f, 0.230f);
    public static readonly Color BgControlPressed = new Color(0.100f, 0.100f, 0.105f);
    public static readonly Color BorderSubtle = new Color(0.290f, 0.285f, 0.300f);
    public static readonly Color BorderControl = new Color(0.520f, 0.510f, 0.530f);

    public static readonly Color TextPrimary = new Color(0.930f, 0.920f, 0.890f);
    public static readonly Color TextMuted = new Color(0.700f, 0.690f, 0.660f);
    public static readonly Color AccentWriteGreen = new Color(0.450f, 0.850f, 0.550f);
    public static readonly Color AccentReadBlue = new Color(0.400f, 0.780f, 0.800f);
    public static readonly Color AccentWarnAmber = new Color(0.960f, 0.720f, 0.300f);
    public static readonly Color AccentErrorRed = new Color(0.980f, 0.450f, 0.420f);
    public static readonly Color AccentFocus = new Color(1.000f, 0.780f, 0.300f);

    public static readonly Color EditorCurrentPcLine = new Color(0.330f, 0.260f, 0.090f, 0.70f);
    public static readonly Color EditorErrorLine = new Color(0.450f, 0.150f, 0.140f, 0.75f);

    public static Theme CreateDarkMonospaceTheme()
    {
        Theme theme = new Theme();

        SystemFont monoFont = new SystemFont
        {
            FontNames = new string[]
            {
                "JetBrains Mono",
                "Fira Code",
                "Cascadia Mono",
                "Consolas",
                "DejaVu Sans Mono",
                "Liberation Mono",
                "monospace"
            }
        };

        theme.DefaultFont = monoFont;
        theme.DefaultFontSize = 14;

        StyleBoxFlat panelStyle = CreateFlatStyle(BgPanel, BorderSubtle, 1, 2, 8);
        StyleBoxFlat btnNormal = CreateFlatStyle(BgControl, BorderControl, 1, 2, 7);
        StyleBoxFlat btnHover = CreateFlatStyle(BgControlHover, TextPrimary, 1, 2, 7);
        StyleBoxFlat btnPressed = CreateFlatStyle(BgControlPressed, AccentWarnAmber, 1, 2, 7);
        StyleBoxFlat btnDisabled = CreateFlatStyle(BgPanel, BorderSubtle, 1, 2, 7);

        theme.SetStylebox("panel", "PanelContainer", panelStyle);
        theme.SetStylebox("normal", "Button", btnNormal);
        theme.SetStylebox("hover", "Button", btnHover);
        theme.SetStylebox("pressed", "Button", btnPressed);
        theme.SetStylebox("disabled", "Button", btnDisabled);
        theme.SetStylebox("normal", "OptionButton", btnNormal);
        theme.SetStylebox("hover", "OptionButton", btnHover);
        theme.SetStylebox("pressed", "OptionButton", btnPressed);
        theme.SetStylebox("normal", "LineEdit", CreateFlatStyle(BgWindow, BorderControl, 1, 2, 6));
        theme.SetStylebox("focus", "LineEdit", CreateFlatStyle(BgWindow, AccentFocus, 2, 2, 6));
        theme.SetStylebox("panel", "TabContainer", panelStyle);
        theme.SetStylebox("tab_selected", "TabContainer", CreateFlatStyle(BgControlHover, AccentFocus, 1, 2, 7));
        theme.SetStylebox("tab_unselected", "TabContainer", CreateFlatStyle(BgPanel, BorderSubtle, 1, 2, 7));
        theme.SetStylebox("normal", "CodeEdit", CreateFlatStyle(new Color(0.060f, 0.060f, 0.064f), BorderSubtle, 1, 2, 6));

        // Anel de foco visível para navegação por teclado (Tab / setas).
        StyleBoxFlat focus = CreateFlatStyle(new Color(0, 0, 0, 0), AccentFocus, 2, 2, 7);
        foreach (string type in new[] { "Button", "OptionButton", "CheckBox", "TabContainer", "SpinBox", "HSlider" })
        {
            theme.SetStylebox("focus", type, focus);
        }
        theme.SetStylebox("hover_pressed", "Button", btnPressed);

        theme.SetColor("font_color", "Label", TextPrimary);
        theme.SetColor("font_color", "Button", TextPrimary);
        theme.SetColor("font_hover_color", "Button", Colors.White);
        theme.SetColor("font_disabled_color", "Button", TextMuted);
        theme.SetColor("font_color", "CheckBox", TextPrimary);
        theme.SetColor("font_color", "LineEdit", TextPrimary);
        theme.SetColor("font_color", "CodeEdit", TextPrimary);
        theme.SetColor("font_selected_color", "TabContainer", Colors.White);
        theme.SetColor("font_unselected_color", "TabContainer", TextMuted);

        return theme;
    }

    private static StyleBoxFlat CreateFlatStyle(Color bg, Color border, int borderWidth, int cornerRadius, int padding)
    {
        StyleBoxFlat box = new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = border,
            BorderWidthLeft = borderWidth,
            BorderWidthTop = borderWidth,
            BorderWidthRight = borderWidth,
            BorderWidthBottom = borderWidth,
            CornerRadiusTopLeft = cornerRadius,
            CornerRadiusTopRight = cornerRadius,
            CornerRadiusBottomLeft = cornerRadius,
            CornerRadiusBottomRight = cornerRadius,
            ContentMarginLeft = padding,
            ContentMarginTop = padding,
            ContentMarginRight = padding,
            ContentMarginBottom = padding
        };
        return box;
    }
}
