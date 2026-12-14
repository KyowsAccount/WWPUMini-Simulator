using System;
using Godot;

namespace Wwpu.GodotApp;

/// <summary>Mostra o assembly que o compilador gerou (somente leitura), com copiar e "usar como assembly".</summary>
public partial class GeneratedAssemblyWindow : Window
{
    private CodeEdit _view = null!;

    /// <summary>O usuário quer editar o assembly gerado como código principal; o texto vai no argumento.</summary>
    public event Action<string>? UseAsAssemblyRequested;

    public GeneratedAssemblyWindow(Theme theme)
    {
        Title = "Assembly gerado pelo compilador";
        Theme = theme;
        Size = new Vector2I(620, 520);
        MinSize = new Vector2I(420, 300);
        Visible = false;
        Exclusive = false;
        Transient = true;
        CloseRequested += Hide;
        BuildUi();
    }

    public string ShownText => _view.Text;

    public void ShowAssembly(string text)
    {
        _view.Text = text;
        _view.SetCaretLine(0);
        PopupCentered(Size);
        _view.GrabFocus();
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (Visible && @event is InputEventKey { Pressed: true, Keycode: Key.Escape })
        {
            Hide();
            SetInputAsHandled();
        }
    }

    private void BuildUi()
    {
        ColorRect background = new() { Color = UiThemeFactory.BgWindow };
        background.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(background);

        MarginContainer margin = new();
        margin.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        foreach (string side in new[] { "left", "top", "right", "bottom" })
        {
            margin.AddThemeConstantOverride($"margin_{side}", 12);
        }

        AddChild(margin);

        VBoxContainer root = new();
        root.AddThemeConstantOverride("separation", 8);
        margin.AddChild(root);

        _view = new CodeEdit
        {
            Editable = false,
            GuttersDrawLineNumbers = true,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SyntaxHighlighter = new AssemblySyntaxHighlighter(),
            AccessibilityName = "Assembly gerado pelo compilador"
        };
        root.AddChild(_view);

        HFlowContainer buttons = new();
        buttons.AddThemeConstantOverride("h_separation", 8);
        buttons.AddThemeConstantOverride("v_separation", 6);
        Button copy = new() { Text = "Copiar", TooltipText = "Copia o assembly gerado para a área de transferência." };
        copy.Pressed += () => DisplayServer.ClipboardSet(_view.Text);
        Button use = new()
        {
            Text = "Usar como assembly",
            TooltipText = "Troca a linguagem do editor para Assembly e coloca este texto nele, para você editar à mão."
        };
        use.Pressed += () =>
        {
            Hide();
            UseAsAssemblyRequested?.Invoke(_view.Text);
        };
        Button close = new() { Text = "Fechar (Esc)" };
        close.Pressed += Hide;
        buttons.AddChild(copy);
        buttons.AddChild(use);
        buttons.AddChild(close);
        root.AddChild(buttons);
    }
}
