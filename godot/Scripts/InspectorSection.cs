using Godot;

namespace Wwpu.GodotApp;

/// <summary>Seção recolhível do inspetor: cabeçalho sem caixa e uma linha fina embaixo (sem caixas aninhadas).</summary>
public static class InspectorSection
{
    /// <summary>Devolve o corpo (onde ir colocando o conteúdo); <paramref name="container"/> é o que entra na aba.</summary>
    public static VBoxContainer Create(string title, out VBoxContainer container)
    {
        container = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        PanelContainer frame = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            ThemeTypeVariation = UiThemeFactory.SectionFrame
        };
        VBoxContainer col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 6);
        frame.AddChild(col);

        Button toggle = new Button
        {
            Text = $"▼ {title}",
            Alignment = HorizontalAlignment.Left,
            ThemeTypeVariation = UiThemeFactory.SectionHeader
        };
        col.AddChild(toggle);

        VBoxContainer body = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 4);
        col.AddChild(body);

        toggle.Pressed += () =>
        {
            body.Visible = !body.Visible;
            toggle.Text = (body.Visible ? "▼ " : "▶ ") + title;
        };

        container.AddChild(frame);
        return body;
    }
}
