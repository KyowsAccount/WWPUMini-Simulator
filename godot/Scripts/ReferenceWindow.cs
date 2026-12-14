using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;
using Wwpu.Compiler;
using Wwpu.Core;

namespace Wwpu.GodotApp;

/// <summary>
/// Janela "Instruções da WWPU Mini" (F1): lista de instruções com busca, detalhe de cada uma (sintaxe, efeito,
/// campos da palavra de 16 bits, exemplo) e a aba "Como escrever". Todo o texto vem de <see cref="InstructionCatalog"/>.
/// </summary>
public partial class ReferenceWindow : Window
{
    private LineEdit _search = null!;
    private Tree _tree = null!;
    private RichTextLabel _detail = null!;
    private List<InstructionInfo> _shown = new List<InstructionInfo>();

    public ReferenceWindow(Theme theme)
    {
        Title = "Instruções da WWPU Mini";
        Theme = theme;
        MinSize = new Vector2I(600, 420);
        Size = new Vector2I(860, 620);
        Visible = false;
        CloseRequested += Hide;
        BuildUi();
        Refill();
    }

    public override void _Input(InputEvent @event)
    {
        // Esc ou F1 fecham a janela (ela tem o foco de teclado quando aberta).
        if (Visible && @event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape or Key.F1 })
        {
            Hide();
            SetInputAsHandled();
        }
    }

    public void ShowCentered()
    {
        PopupCentered(Size);
        _search.GrabFocus();
        _search.SelectAll();
    }

    private void BuildUi()
    {
        ColorRect background = new ColorRect { Color = UiThemeFactory.BgWindow };
        background.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(background);

        MarginContainer margin = new MarginContainer();
        margin.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        foreach (string side in new[] { "left", "top", "right", "bottom" })
        {
            margin.AddThemeConstantOverride($"margin_{side}", 12);
        }

        AddChild(margin);

        TabContainer tabs = new TabContainer();
        margin.AddChild(tabs);

        // ---- Aba 1: instruções ----
        VBoxContainer instructions = new VBoxContainer { Name = "Instruções" };
        instructions.AddThemeConstantOverride("separation", 8);
        tabs.AddChild(instructions);

        _search = new LineEdit
        {
            AccessibilityName = "Buscar instrução",
            PlaceholderText = "Buscar por nome, grupo ou efeito (ex.: ADD, memória, rede)",
            ClearButtonEnabled = true
        };
        _search.TextChanged += _ => Refill();
        instructions.AddChild(_search);

        _tree = new Tree
        {
            AccessibilityName = "Lista de instruções",
            Columns = 4,
            ColumnTitlesVisible = true,
            HideRoot = true,
            SelectMode = Tree.SelectModeEnum.Single,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 160)
        };
        _tree.SetColumnTitle(0, "Instrução");
        _tree.SetColumnTitle(1, "Opcode");
        _tree.SetColumnTitle(2, "Como escrever");
        _tree.SetColumnTitle(3, "Flags");
        _tree.SetColumnCustomMinimumWidth(0, 90);
        _tree.SetColumnExpand(0, false);
        _tree.SetColumnCustomMinimumWidth(1, 70);
        _tree.SetColumnExpand(1, false);
        _tree.SetColumnCustomMinimumWidth(3, 60);
        _tree.SetColumnExpand(3, false);
        _tree.ItemSelected += ShowSelected;
        instructions.AddChild(_tree);

        _detail = NewRichText(fitHeight: false);
        _detail.CustomMinimumSize = new Vector2(0, 170);
        instructions.AddChild(_detail);

        // ---- Aba 2: como escrever ----
        RichTextLabel how = NewRichText(fitHeight: false);
        how.Name = "Como escrever";
        how.Text = BuildHowToWrite();
        tabs.AddChild(how);

        // ---- Aba 3: C e Python ----
        RichTextLabel languages = NewRichText(fitHeight: false);
        languages.Name = "C e Python";
        languages.Text = BuildLanguageGuide();
        tabs.AddChild(languages);
    }

    private static RichTextLabel NewRichText(bool fitHeight)
    {
        RichTextLabel label = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = fitHeight,
            ScrollActive = true,
            SelectionEnabled = true,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        label.AddThemeFontOverride("normal_font", UiThemeFactory.SansFont);
        label.AddThemeFontOverride("mono_font", UiThemeFactory.MonoFont);
        label.AddThemeFontOverride("bold_font", new FontVariation { BaseFont = UiThemeFactory.SansFont, VariationEmbolden = 0.6f });
        label.AddThemeFontSizeOverride("normal_font_size", 14);
        label.AddThemeFontSizeOverride("bold_font_size", 14);
        label.AddThemeFontSizeOverride("mono_font_size", 13);
        label.AddThemeColorOverride("default_color", UiThemeFactory.TextPrimary);
        label.AddThemeStyleboxOverride("normal", new StyleBoxFlat
        {
            BgColor = UiThemeFactory.BgInset,
            BorderColor = UiThemeFactory.BorderSubtle,
            BorderWidthBottom = 1,
            BorderWidthLeft = 1,
            BorderWidthRight = 1,
            BorderWidthTop = 1,
            CornerRadiusBottomLeft = 4,
            CornerRadiusBottomRight = 4,
            CornerRadiusTopLeft = 4,
            CornerRadiusTopRight = 4,
            ContentMarginBottom = 8,
            ContentMarginLeft = 10,
            ContentMarginRight = 10,
            ContentMarginTop = 8
        });
        return label;
    }

    private void Refill()
    {
        _shown = InstructionCatalog.Search(_search.Text).ToList();
        _tree.Clear();
        TreeItem root = _tree.CreateItem();
        foreach (InstructionInfo info in _shown)
        {
            TreeItem row = _tree.CreateItem(root);
            row.SetText(0, info.Mnemonic);
            row.SetText(1, System.Convert.ToString((int)info.Opcode, 2).PadLeft(5, '0'));
            row.SetText(2, info.Syntax);
            row.SetText(3, info.UpdatesFlags ? "sim" : "não");
            if (info.OnlyIn is not null)
            {
                row.SetTooltipText(0, $"Só na variante {info.OnlyIn}.");
            }
        }

        if (_shown.Count > 0)
        {
            root.GetFirstChild().Select(0);
        }
        else
        {
            _detail.Text = "[color=" + ToHex(UiThemeFactory.TextMuted) + "]Nenhuma instrução combina com a busca.[/color]";
        }
    }

    private void ShowSelected()
    {
        TreeItem? item = _tree.GetSelected();
        int index = item is null ? -1 : item.GetIndex();
        if (index < 0 || index >= _shown.Count)
        {
            return;
        }

        InstructionInfo info = _shown[index];
        string muted = ToHex(UiThemeFactory.TextMuted);
        StringBuilder sb = new StringBuilder();
        sb.Append("[b]").Append(info.Mnemonic).Append("[/b]  [color=").Append(muted).Append(']').Append(info.Group);
        if (info.OnlyIn is not null)
        {
            sb.Append(" · só na variante ").Append(info.OnlyIn);
        }

        sb.Append("[/color]\n\n");
        sb.Append("Como escrever:  [code]").Append(info.Syntax).Append("[/code]\n");
        sb.Append("Exemplo:        [code]").Append(info.Example).Append("[/code]\n\n");
        sb.Append(info.Summary).Append('\n');
        sb.Append("\n[color=").Append(muted).Append("]Atualiza as flags: ").Append(info.UpdatesFlags ? "sim" : "não").Append("[/color]\n");
        sb.Append("\nCampos da palavra de 16 bits (do bit 15 ao 0):\n");
        sb.Append(string.Join("  ", Isa.FieldSpans(info.Format).Select(span =>
            $"[color={FieldColors.Hex(span.Kind)}][code]{(span.Kind == FieldKind.Unused ? "n/u" : span.Name)} [{span.Hi}:{span.Lo}][/code][/color]")));
        _detail.Text = sb.ToString();
    }

    /// <summary>Em BBCode, "[" abre uma etiqueta; "[lb]" escreve o colchete de verdade (v[i] seria itálico).</summary>
    private static string Escape(string text) => text.Replace("[", "[lb]");

    private static string BuildLanguageGuide()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("[b]Programar em C ou Python[/b]\n\n");
        foreach ((string title, string text) in LanguageGuide.Topics)
        {
            sb.Append("[b]").Append(Escape(title)).Append("[/b]  ").Append(Escape(text)).Append("\n\n");
        }

        sb.Append("[b]Exemplo em C[/b]\n[code]").Append(Escape(LanguageGuide.CExample)).Append("[/code]\n\n");
        sb.Append("[b]O mesmo em Python[/b]\n[code]").Append(Escape(LanguageGuide.PythonExample)).Append("[/code]\n");
        return sb.ToString();
    }

    private static string BuildHowToWrite()
    {
        string muted = ToHex(UiThemeFactory.TextMuted);
        StringBuilder sb = new StringBuilder();
        sb.Append("[b]Regras de escrita[/b]\n\n");
        foreach ((string title, string text) in InstructionCatalog.WritingRules)
        {
            sb.Append("[b]").Append(title).Append("[/b]  ").Append(text).Append("\n\n");
        }

        sb.Append("[b]Flags do BRC[/b]  [color=").Append(muted).Append("]só as 10 instruções da ALU as atualizam; 0 e 7 nunca desviam[/color]\n\n");
        sb.Append("[table=3]");
        foreach (FlagInfo flag in InstructionCatalog.Flags)
        {
            string names = flag.Alias.Length > 0 ? $"{flag.Name} ou {flag.Alias}" : flag.Name;
            sb.Append("[cell][code]").Append(flag.Code).Append("[/code]    [/cell]");
            sb.Append("[cell][code]").Append(names).Append("[/code]    [/cell]");
            sb.Append("[cell]").Append(flag.Meaning).Append("[/cell]");
        }

        sb.Append("[/table]\n\n");
        sb.Append("[b]Modos do CFG[/b]  [color=").Append(muted).Append("]o CFG é um imediato de 8 bits: cada bit liga um modo e o valor substitui todos de uma vez (CFG ZeroReg|SafeMode = 0x41; CFG 0 desliga todos)[/color]\n\n");
        sb.Append("[table=3]");
        foreach (ModeInfo mode in InstructionCatalog.Modes)
        {
            sb.Append("[cell][code]bit ").Append(mode.Bit).Append(" = 0x").Append((1 << mode.Bit).ToString("X2")).Append("[/code]    [/cell]");
            sb.Append("[cell][code]").Append(mode.Name).Append("[/code]    [/cell]");
            sb.Append("[cell]").Append(mode.Effect).Append("[/cell]");
        }

        sb.Append("[/table]\n\n");
        sb.Append("[b]Exemplo completo[/b]\n[code]").Append(InstructionCatalog.CompleteExample).Append("[/code]");
        return sb.ToString();
    }

    private static string ToHex(Color color) => "#" + color.ToHtml(false);
}
