using Godot;

namespace Wwpu.GodotApp;

/// <summary>
/// Tema do simulador. Direção: sala de máquinas de redstone. Pedra escura neutra nas superfícies, um único
/// acento (poeira de redstone) para ação principal, foco e seleção, e o âmbar só nas lâmpadas acesas.
/// Texto ≥ 4,5:1 e bordas de controle ≥ 3:1 (conferido por scripts/check_ui_contrast.gd).
/// </summary>
public static class UiThemeFactory
{
    // Rampa neutra fria: superfícies, bordas e texto vêm só daqui.
    public static readonly Color BgWindow = Color.FromHtml("#111315");
    public static readonly Color BgPanel = Color.FromHtml("#181b1e");
    public static readonly Color BgInset = Color.FromHtml("#0d0f10");
    public static readonly Color BgControl = Color.FromHtml("#22262a");
    public static readonly Color BgControlHover = Color.FromHtml("#292e33");
    public static readonly Color BgControlPressed = Color.FromHtml("#14171a");
    public static readonly Color BorderSubtle = Color.FromHtml("#2c3238");
    public static readonly Color BorderControl = Color.FromHtml("#78818a");

    public static readonly Color TextPrimary = Color.FromHtml("#e8eaec");
    public static readonly Color TextSecondary = Color.FromHtml("#b4bbc2");
    public static readonly Color TextMuted = Color.FromHtml("#98a1aa");

    // Único acento: ação principal, foco e seleção.
    public static readonly Color Accent = Color.FromHtml("#ff6b5e");
    public static readonly Color OnAccent = Color.FromHtml("#160b0a");
    public static readonly Color AccentFocus = Accent;

    // Cor de conteúdo: lâmpada acesa.
    public static readonly Color LampAmber = Color.FromHtml("#ffb938");

    // Semântica (só significam algo): escrito, lido, aviso, erro.
    public static readonly Color AccentWriteGreen = Color.FromHtml("#73d98c");
    public static readonly Color AccentReadBlue = Color.FromHtml("#6cc3e0");
    public static readonly Color AccentWarnAmber = Color.FromHtml("#e8b04a");
    public static readonly Color AccentErrorRed = Color.FromHtml("#ff8d82");

    public static readonly Color EditorCurrentPcLine = new Color(1.0f, 0.725f, 0.22f, 0.16f);
    public static readonly Color EditorErrorLine = new Color(1.0f, 0.55f, 0.51f, 0.22f);

    public const string PanelTitle = "PanelTitle";
    public const string Brand = "Brand";
    public const string Caption = "Caption";
    public const string PrimaryButton = "PrimaryButton";
    public const string SectionHeader = "SectionHeader";
    public const string SectionFrame = "SectionFrame";
    public const string Bezel = "Bezel";
    public const string InsetPanel = "InsetPanel";

    public static SystemFont SansFont { get; } = new SystemFont
    {
        FontNames = new[] { "Segoe UI", "Inter", "Noto Sans", "DejaVu Sans", "Liberation Sans", "sans-serif" }
    };

    public static SystemFont MonoFont { get; } = new SystemFont
    {
        FontNames = new[] { "JetBrains Mono", "Fira Code", "Cascadia Mono", "Consolas", "DejaVu Sans Mono", "Liberation Mono", "monospace" }
    };

    public static Theme CreateTheme()
    {
        Theme theme = new Theme { DefaultFont = MonoFont, DefaultFontSize = 14 };

        // ---- Paleta publicada no tema (o script de contraste lê daqui) ----
        foreach ((string name, Color color) in new (string, Color)[]
        {
            ("bg_window", BgWindow), ("bg_panel", BgPanel), ("bg_inset", BgInset), ("bg_control", BgControl),
            ("bg_control_hover", BgControlHover), ("border_control", BorderControl),
            ("text_primary", TextPrimary), ("text_secondary", TextSecondary), ("text_muted", TextMuted),
            ("accent", Accent), ("on_accent", OnAccent), ("lamp", LampAmber),
            ("written", AccentWriteGreen), ("read", AccentReadBlue), ("warn", AccentWarnAmber), ("error", AccentErrorRed)
        })
        {
            theme.SetColor(name, "Palette", color);
        }

        // ---- Painéis ----
        theme.SetStylebox("panel", "PanelContainer", Flat(BgPanel, BorderSubtle, 1, 6, 10));
        theme.SetTypeVariation(SectionFrame, "PanelContainer");
        theme.SetStylebox("panel", SectionFrame, FlatSides(Colors.Transparent, BorderSubtle, bottom: 1, radius: 0, h: 2, v: 6));
        theme.SetTypeVariation(Bezel, "PanelContainer");
        theme.SetStylebox("panel", Bezel, Flat(BgInset, Color.FromHtml("#3a4148"), 2, 8, 10));
        theme.SetTypeVariation(InsetPanel, "PanelContainer");
        theme.SetStylebox("panel", InsetPanel, Flat(BgInset, BorderSubtle, 1, 4, 8));

        // ---- Botões ----
        StyleBoxFlat normal = Flat(BgControl, BorderControl, 1, 4, 8);
        StyleBoxFlat hover = Flat(BgControlHover, TextPrimary, 1, 4, 8);
        StyleBoxFlat pressed = Flat(BgControlPressed, Accent, 1, 4, 8);
        StyleBoxFlat disabled = Flat(BgPanel, BorderSubtle, 1, 4, 8);
        StyleBoxFlat focus = Flat(Colors.Transparent, Accent, 2, 4, 8);
        foreach (string type in new[] { "Button", "OptionButton", "MenuButton" })
        {
            theme.SetStylebox("normal", type, normal);
            theme.SetStylebox("hover", type, hover);
            theme.SetStylebox("pressed", type, pressed);
            theme.SetStylebox("hover_pressed", type, pressed);
            theme.SetStylebox("disabled", type, disabled);
        }

        foreach (string type in new[] { "Button", "OptionButton", "CheckBox", "SpinBox", "HSlider", "TabContainer", "MenuButton" })
        {
            theme.SetStylebox("focus", type, focus);
        }

        foreach (string type in new[] { "Button", "OptionButton", "CheckBox", "MenuButton", "TabContainer", "PopupMenu" })
        {
            theme.SetFont("font", type, SansFont);
            theme.SetFontSize("font_size", type, 13);
        }

        theme.SetIcon("unchecked", "CheckBox", CheckIcon(isChecked: false));
        theme.SetIcon("checked", "CheckBox", CheckIcon(isChecked: true));
        foreach (string state in new[] { "normal", "pressed", "hover", "hover_pressed", "disabled" })
        {
            theme.SetStylebox(state, "CheckBox", new StyleBoxEmpty { ContentMarginLeft = 4, ContentMarginRight = 4, ContentMarginTop = 2, ContentMarginBottom = 2 });
        }

        theme.SetColor("font_color", "Button", TextPrimary);
        theme.SetColor("font_hover_color", "Button", Colors.White);
        theme.SetColor("font_pressed_color", "Button", TextPrimary);
        theme.SetColor("font_disabled_color", "Button", TextMuted);
        theme.SetColor("font_color", "OptionButton", TextPrimary);
        theme.SetColor("font_color", "CheckBox", TextPrimary);
        theme.SetColor("font_hover_color", "CheckBox", Colors.White);
        theme.SetColor("font_pressed_color", "CheckBox", TextPrimary);

        // Ação principal: o único botão com o acento preenchido.
        theme.SetTypeVariation(PrimaryButton, "Button");
        theme.SetStylebox("normal", PrimaryButton, Flat(Accent, Accent, 1, 4, 8));
        theme.SetStylebox("hover", PrimaryButton, Flat(Color.FromHtml("#ff8379"), Color.FromHtml("#ff8379"), 1, 4, 8));
        theme.SetStylebox("pressed", PrimaryButton, Flat(Color.FromHtml("#e0554a"), Color.FromHtml("#e0554a"), 1, 4, 8));
        theme.SetStylebox("focus", PrimaryButton, Flat(Colors.Transparent, TextPrimary, 2, 4, 8));
        foreach (string state in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color" })
        {
            theme.SetColor(state, PrimaryButton, OnAccent);
        }

        // Cabeçalho de seção do inspetor: sem caixa, só texto e hover.
        theme.SetTypeVariation(SectionHeader, "Button");
        theme.SetStylebox("normal", SectionHeader, Flat(Colors.Transparent, Colors.Transparent, 0, 4, 6));
        theme.SetStylebox("hover", SectionHeader, Flat(BgControl, Colors.Transparent, 0, 4, 6));
        theme.SetStylebox("pressed", SectionHeader, Flat(BgControlPressed, Colors.Transparent, 0, 4, 6));
        theme.SetStylebox("focus", SectionHeader, focus);
        theme.SetColor("font_color", SectionHeader, TextSecondary);
        theme.SetColor("font_hover_color", SectionHeader, TextPrimary);
        theme.SetColor("font_pressed_color", SectionHeader, TextPrimary);

        // ---- Rótulos ----
        theme.SetColor("font_color", "Label", TextPrimary);
        theme.SetTypeVariation(PanelTitle, "Label");
        theme.SetFont("font", PanelTitle, SansFont);
        theme.SetFontSize("font_size", PanelTitle, 13);
        theme.SetColor("font_color", PanelTitle, TextSecondary);
        theme.SetTypeVariation(Brand, "Label");
        theme.SetFont("font", Brand, SansFont);
        theme.SetFontSize("font_size", Brand, 16);
        theme.SetColor("font_color", Brand, TextPrimary);
        theme.SetTypeVariation(Caption, "Label");
        theme.SetFont("font", Caption, SansFont);
        theme.SetFontSize("font_size", Caption, 12);
        theme.SetColor("font_color", Caption, TextMuted);

        // ---- Abas: a ativa leva o sublinhado do acento ----
        theme.SetStylebox("panel", "TabContainer", Flat(BgPanel, BorderSubtle, 1, 6, 8));
        theme.SetStylebox("tab_selected", "TabContainer", FlatSides(BgPanel, Accent, bottom: 2, radius: 4, h: 10, v: 6));
        theme.SetStylebox("tab_hovered", "TabContainer", FlatSides(BgControl, BorderSubtle, bottom: 2, radius: 4, h: 10, v: 6));
        theme.SetStylebox("tab_unselected", "TabContainer", FlatSides(Colors.Transparent, Colors.Transparent, bottom: 2, radius: 4, h: 10, v: 6));
        theme.SetColor("font_selected_color", "TabContainer", TextPrimary);
        theme.SetColor("font_hovered_color", "TabContainer", TextPrimary);
        theme.SetColor("font_unselected_color", "TabContainer", TextSecondary);

        // ---- Campos de texto, editor, listas ----
        theme.SetStylebox("normal", "LineEdit", Flat(BgInset, BorderControl, 1, 4, 6));
        theme.SetStylebox("focus", "LineEdit", Flat(BgInset, Accent, 2, 4, 6));
        theme.SetColor("font_color", "LineEdit", TextPrimary);
        theme.SetStylebox("normal", "CodeEdit", Flat(BgInset, BorderControl, 1, 4, 6));
        theme.SetStylebox("focus", "CodeEdit", Flat(BgInset, Accent, 1, 4, 6));
        theme.SetColor("font_color", "CodeEdit", TextPrimary);
        theme.SetColor("current_line_color", "CodeEdit", new Color(1f, 1f, 1f, 0.04f));
        theme.SetStylebox("normal", "TextEdit", Flat(BgInset, BorderSubtle, 1, 4, 6));
        theme.SetStylebox("focus", "TextEdit", Flat(BgInset, Accent, 1, 4, 6));
        theme.SetColor("font_color", "TextEdit", TextPrimary);
        theme.SetColor("font_readonly_color", "TextEdit", TextPrimary);
        theme.SetStylebox("panel", "Tree", Flat(BgInset, BorderSubtle, 1, 4, 4));
        theme.SetStylebox("selected", "Tree", Flat(BgControlHover, Colors.Transparent, 0, 2, 4));
        theme.SetStylebox("selected_focus", "Tree", Flat(BgControlHover, Accent, 1, 2, 4));
        theme.SetStylebox("focus", "Tree", Flat(Colors.Transparent, Accent, 1, 4, 4));
        theme.SetColor("font_color", "Tree", TextPrimary);
        theme.SetColor("title_button_color", "Tree", TextSecondary);
        theme.SetStylebox("panel", "ItemList", Flat(BgInset, BorderSubtle, 1, 4, 4));
        theme.SetStylebox("selected", "ItemList", Flat(BgControlHover, Colors.Transparent, 0, 2, 4));
        theme.SetStylebox("selected_focus", "ItemList", Flat(BgControlHover, Accent, 1, 2, 4));
        theme.SetColor("font_color", "ItemList", TextPrimary);
        theme.SetStylebox("panel", "PopupMenu", Flat(BgControl, BorderControl, 1, 4, 6));
        theme.SetStylebox("hover", "PopupMenu", Flat(BgControlHover, Colors.Transparent, 0, 2, 4));

        // ---- Controle deslizante do clock ----
        theme.SetStylebox("slider", "HSlider", Flat(BgControl, BorderControl, 1, 3, 2));
        theme.SetStylebox("grabber_area", "HSlider", Flat(Accent, Accent, 0, 3, 2));
        theme.SetStylebox("grabber_area_highlight", "HSlider", Flat(Color.FromHtml("#ff8379"), Color.FromHtml("#ff8379"), 0, 3, 2));

        return theme;
    }

    /// <summary>Caixa 16×16: borda no mesmo tom das bordas de controle (3:1); marcada, vira o acento com ✓ escuro.</summary>
    private static ImageTexture CheckIcon(bool isChecked)
    {
        const int size = 16;
        Image image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        Color fill = isChecked ? Accent : BgInset;
        Color border = isChecked ? Accent : BorderControl;
        for (int y = 1; y < size - 1; y++)
        {
            for (int x = 1; x < size - 1; x++)
            {
                bool onX = x == 1 || x == size - 2;
                bool onY = y == 1 || y == size - 2;
                if (onX && onY)
                {
                    continue; // cantos cortados
                }

                image.SetPixel(x, y, onX || onY ? border : fill);
            }
        }

        if (isChecked)
        {
            foreach ((int x, int y) in new[] { (4, 8), (5, 9), (6, 10), (7, 9), (8, 8), (9, 7), (10, 6), (11, 5) })
            {
                image.SetPixel(x, y, OnAccent);
                image.SetPixel(x, y - 1, OnAccent);
            }
        }

        return ImageTexture.CreateFromImage(image);
    }

    private static StyleBoxFlat Flat(Color bg, Color border, int borderWidth, int radius, int padding) =>
        FlatSides(bg, border, left: borderWidth, top: borderWidth, right: borderWidth, bottom: borderWidth, radius: radius, h: padding, v: padding);

    private static StyleBoxFlat FlatSides(
        Color bg, Color border, int left = 0, int top = 0, int right = 0, int bottom = 0, int radius = 0, int h = 0, int v = 0)
    {
        return new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = border,
            BorderWidthLeft = left,
            BorderWidthTop = top,
            BorderWidthRight = right,
            BorderWidthBottom = bottom,
            CornerRadiusTopLeft = radius,
            CornerRadiusTopRight = radius,
            CornerRadiusBottomLeft = radius,
            CornerRadiusBottomRight = radius,
            ContentMarginLeft = h,
            ContentMarginRight = h,
            ContentMarginTop = v,
            ContentMarginBottom = v
        };
    }
}
