using Godot;

namespace Wwpu.GodotApp;

/// <summary>Tema escuro com fonte monoespaçada e paleta de destaque consistente para toda a UI.</summary>
public static class UiThemeFactory
{
    public static readonly Color BgWindow = new Color(0.098f, 0.106f, 0.129f);
    public static readonly Color BgPanel = new Color(0.133f, 0.145f, 0.176f);
    public static readonly Color BgControl = new Color(0.176f, 0.192f, 0.235f);
    public static readonly Color BgControlHover = new Color(0.224f, 0.247f, 0.302f);
    public static readonly Color BgControlPressed = new Color(0.141f, 0.157f, 0.196f);
    public static readonly Color BorderSubtle = new Color(0.263f, 0.290f, 0.353f);

    public static readonly Color TextPrimary = new Color(0.898f, 0.914f, 0.941f);
    public static readonly Color TextMuted = new Color(0.580f, 0.620f, 0.698f);
    public static readonly Color AccentWriteGreen = new Color(0.329f, 0.820f, 0.478f);
    public static readonly Color AccentReadBlue = new Color(0.361f, 0.686f, 0.961f);
    public static readonly Color AccentWarnAmber = new Color(0.949f, 0.725f, 0.275f);
    public static readonly Color AccentErrorRed = new Color(0.941f, 0.365f, 0.365f);

    public static readonly Color EditorCurrentPcLine = new Color(0.180f, 0.278f, 0.400f, 0.70f);
    public static readonly Color EditorErrorLine = new Color(0.450f, 0.150f, 0.150f, 0.75f);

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
        theme.DefaultFontSize = 13;

        StyleBoxFlat panelStyle = CreateFlatStyle(BgPanel, BorderSubtle, 1, 4, 8);
        StyleBoxFlat btnNormal = CreateFlatStyle(BgControl, BorderSubtle, 1, 4, 6);
        StyleBoxFlat btnHover = CreateFlatStyle(BgControlHover, AccentReadBlue, 1, 4, 6);
        StyleBoxFlat btnPressed = CreateFlatStyle(BgControlPressed, AccentWriteGreen, 1, 4, 6);
        StyleBoxFlat btnDisabled = CreateFlatStyle(new Color(0.14f, 0.15f, 0.18f), new Color(0.20f, 0.22f, 0.26f), 1, 4, 6);

        theme.SetStylebox("panel", "PanelContainer", panelStyle);
        theme.SetStylebox("normal", "Button", btnNormal);
        theme.SetStylebox("hover", "Button", btnHover);
        theme.SetStylebox("pressed", "Button", btnPressed);
        theme.SetStylebox("disabled", "Button", btnDisabled);
        theme.SetStylebox("normal", "OptionButton", btnNormal);
        theme.SetStylebox("hover", "OptionButton", btnHover);
        theme.SetStylebox("pressed", "OptionButton", btnPressed);
        theme.SetStylebox("normal", "LineEdit", CreateFlatStyle(BgWindow, BorderSubtle, 1, 4, 5));
        theme.SetStylebox("focus", "LineEdit", CreateFlatStyle(BgWindow, AccentReadBlue, 1, 4, 5));
        theme.SetStylebox("panel", "TabContainer", panelStyle);
        theme.SetStylebox("tab_selected", "TabContainer", CreateFlatStyle(BgControlHover, AccentReadBlue, 1, 4, 6));
        theme.SetStylebox("tab_unselected", "TabContainer", CreateFlatStyle(BgPanel, BorderSubtle, 1, 4, 6));
        theme.SetStylebox("normal", "CodeEdit", CreateFlatStyle(new Color(0.082f, 0.090f, 0.110f), BorderSubtle, 1, 4, 6));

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
