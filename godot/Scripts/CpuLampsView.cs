using System;
using System.Linq;
using Godot;
using Wwpu.Core;

namespace Wwpu.GodotApp;

/// <summary>
/// A CPU em lâmpadas: a próxima instrução da PM (16 bits, com os campos marcados), o que o último passo fez,
/// os registradores (8 lâmpadas cada) e as flags. É tudo desenhado num controle de altura fixa: os textos e os
/// valores mudam a cada instrução sem mover nada na tela.
/// </summary>
public partial class CpuLampsView : Control
{
    private const float WordTop = 48f;
    private const float WordLampMax = 24f;
    private const float Divider1 = 104f;
    private const float StepCaptionTop = 111f;
    private const float StepTextTop = 129f;
    private const float Divider2 = 171f;
    private const float RegsCaptionTop = 178f;
    private const float RegsTop = 197f;
    private const float RegRow = 22f;
    private const float RegLamp = 18f;
    private const float RegLampsLeft = 30f;
    private const float Divider3 = 377f;
    private const float FlagsTop = 386f;
    private const float FlagLamp = 16f;
    private const float TotalHeight = 408f;

    private static readonly Color Glow = new Color(1.00f, 0.88f, 0.42f, 0.16f);
    private static readonly string[] FlagNames = { "OF", "!OF", "ZF", "!ZF", "PF", "NF" };

    private Texture2D _lampOn = null!;
    private Texture2D _lampOff = null!;
    private readonly TextLine _line = new TextLine();
    private readonly TextParagraph _paragraph = new TextParagraph();

    private CpuSnapshot? _snap;
    private StepTrace? _highlight;
    private DecodedInstruction? _next;
    private string _mnemonic = string.Empty;
    private string _position = string.Empty;
    private string _explanation = string.Empty;
    private NumberBase _base = NumberBase.Hexadecimal;

    public void Initialize()
    {
        (_lampOff, _lampOn, _) = LampTextureProvider.LoadLampTextures();
        TextureFilter = TextureFilterEnum.Nearest;
        MouseFilter = MouseFilterEnum.Pass;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        CustomMinimumSize = new Vector2(320, TotalHeight);
        AccessibilityName = "CPU em lâmpadas";
    }

    /// <param name="highlight">Passo cujas leituras e escritas aparecem marcadas nos registradores; nulo não marca nada.</param>
    public void Display(CpuSnapshot snap, string mnemonic, string position, string explanation, NumberBase numberBase, StepTrace? highlight)
    {
        _snap = snap;
        _next = Isa.Decode(snap.ProgramMemory[snap.Pc]);
        _mnemonic = mnemonic;
        _position = position;
        _explanation = explanation;
        _base = numberBase;
        _highlight = highlight;
        AccessibilityDescription = $"Próxima instrução: {mnemonic}. {position}. {explanation} "
            + string.Join(", ", snap.Registers.Select((value, i) => $"R{i} vale {value}")) + ".";
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_snap is null || _next is null)
        {
            return;
        }

        float width = Size.X;
        DrawInstruction(_snap, _next, width);
        DrawRule(Divider1, width);
        DrawText("Último passo", UiThemeFactory.SansFont, 12, 4, StepCaptionTop, width - 8, UiThemeFactory.TextMuted);
        DrawExplanation(width);
        DrawRule(Divider2, width);
        DrawRegisters(_snap, width);
        DrawRule(Divider3, width);
        DrawFlags(_snap, width);
    }

    private void DrawInstruction(CpuSnapshot snap, DecodedInstruction next, float width)
    {
        float captionWidth = TextWidth("Próxima instrução", UiThemeFactory.SansFont, 12);
        DrawText("Próxima instrução", UiThemeFactory.SansFont, 12, 4, 0, captionWidth, UiThemeFactory.TextMuted);
        float positionLeft = captionWidth + 16;
        DrawText(_position, UiThemeFactory.MonoFont, 12, positionLeft, 0, width - positionLeft - 4,
            snap.Halted ? UiThemeFactory.AccentWarnAmber : UiThemeFactory.TextSecondary, HorizontalAlignment.Right);

        string hex = $"0x{next.Word:X4}";
        float hexWidth = TextWidth(hex, UiThemeFactory.MonoFont, 12);
        DrawText(_mnemonic, UiThemeFactory.MonoFont, 19, 4, 17, width - hexWidth - 20, UiThemeFactory.LampAmber);
        DrawText(hex, UiThemeFactory.MonoFont, 12, width - hexWidth - 4, 23, hexWidth + 2, UiThemeFactory.TextMuted);

        var spans = Isa.FieldSpans(next.Format);
        (float size, float fieldGap) = WordMetrics(width, spans.Count);
        float x = 4;
        foreach (FieldSpan span in spans)
        {
            float left = x;
            for (int bit = span.Hi; bit >= span.Lo; bit--)
            {
                DrawLamp(new Rect2(x, WordTop, size, size), ((next.Word >> bit) & 1) != 0);
                x += size + 2;
            }

            float right = x - 2;
            bool unused = span.Kind == FieldKind.Unused;
            Color color = unused ? UiThemeFactory.BorderSubtle : Color.FromHtml(FieldColors.Hex(span.Kind));
            float y = WordTop + size + 4;
            DrawRect(new Rect2(left, y + 3, right - left, 2), color);
            DrawRect(new Rect2(left, y, 2, 5), color);
            DrawRect(new Rect2(right - 2, y, 2, 5), color);
            if (!unused)
            {
                DrawFieldName(FieldName(span.Kind), left - fieldGap / 2, right + fieldGap / 2, y + 7, color);
            }

            x += fieldGap - 2;
        }
    }

    private void DrawFieldName(string name, float left, float right, float top, Color color)
    {
        float textWidth = TextWidth(name, UiThemeFactory.SansFont, 11);
        float x = Mathf.Max(0, (left + right - textWidth) / 2);
        DrawText(name, UiThemeFactory.SansFont, 11, x, top, Mathf.Max(right - left, textWidth), color);
    }

    private static string FieldName(FieldKind kind) => kind switch
    {
        FieldKind.Opcode => "opcode",
        FieldKind.RegA => "A",
        FieldKind.RegB => "B",
        FieldKind.RegD => "D",
        FieldKind.Port => "porta",
        FieldKind.Flag => "flag",
        FieldKind.Mode => "modos",
        FieldKind.Target => "destino",
        FieldKind.RamAddress => "endereço",
        _ => "número"
    };

    private void DrawExplanation(float width)
    {
        _paragraph.Clear();
        _paragraph.AddString(_explanation, UiThemeFactory.SansFont, 13);
        _paragraph.Width = width - 8;
        _paragraph.MaxLinesVisible = 2;
        _paragraph.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        _paragraph.Draw(GetCanvasItem(), new Vector2(4, StepTextTop), UiThemeFactory.TextPrimary);
    }

    private void DrawRegisters(CpuSnapshot snap, float width)
    {
        float captionWidth = TextWidth("Registradores", UiThemeFactory.SansFont, 12);
        DrawText("Registradores", UiThemeFactory.SansFont, 12, 4, RegsCaptionTop, captionWidth, UiThemeFactory.TextMuted);
        if (CfgBits.IsOn(snap.Cfg, CfgMode.ZeroReg))
        {
            DrawText("ZeroReg: R0 é lido como 0", UiThemeFactory.SansFont, 11, captionWidth + 16, RegsCaptionTop,
                width - captionWidth - 20, UiThemeFactory.AccentWarnAmber, HorizontalAlignment.Right);
        }

        float valueLeft = RegLampsLeft + 8 * RegLamp + 7 * 2 + 4 + 12;
        float secondLeft = valueLeft + TextWidth(_base == NumberBase.Binary ? "0b00000000" : "0x00", UiThemeFactory.MonoFont, 13) + 12;
        float tagLeft = secondLeft + TextWidth("0x00", UiThemeFactory.MonoFont, 12) + 10;

        for (int r = 0; r < WwpuCpu.RegisterCount; r++)
        {
            float top = RegsTop + r * RegRow;
            (string tag, Color? mark) = Mark(r);
            if (mark is Color tint)
            {
                DrawRect(new Rect2(0, top, width, RegRow - 2), new Color(tint, 0.13f));
            }

            byte value = snap.Registers[r];
            DrawText($"R{r}", UiThemeFactory.MonoFont, 13, 6, top + 1, 22, mark ?? UiThemeFactory.TextSecondary);
            float x = RegLampsLeft;
            for (int bit = 7; bit >= 0; bit--)
            {
                DrawLamp(new Rect2(x, top + 1, RegLamp, RegLamp), ((value >> bit) & 1) != 0);
                x += RegLamp + (bit == 4 ? 6 : 2);
            }

            DrawText(NumberFormatter.FormatByte(value, _base), UiThemeFactory.MonoFont, 13, valueLeft, top + 1,
                secondLeft - valueLeft, mark ?? UiThemeFactory.TextPrimary);
            string second = _base == NumberBase.Decimal ? $"0x{value:X2}" : value.ToString();
            DrawText(second, UiThemeFactory.MonoFont, 12, secondLeft, top + 2, width - secondLeft, UiThemeFactory.TextMuted);
            if (mark is Color color && width - tagLeft >= 34)
            {
                DrawText(tag, UiThemeFactory.SansFont, 11, tagLeft, top + 2, width - tagLeft - 6, color, HorizontalAlignment.Right);
            }
        }
    }

    private (string Tag, Color? Color) Mark(int register)
    {
        if (_highlight is not { } t)
        {
            return (string.Empty, null);
        }

        bool read = t.RegisterReads.Any(x => x.Index == register);
        if (t.RegisterWrite is { } w)
        {
            if (w.Index == register && !w.Applied)
            {
                return ("travado", UiThemeFactory.AccentWarnAmber);
            }

            if (w.Index == register && w.Applied)
            {
                return (read ? "leu, gravou" : "gravou", UiThemeFactory.AccentWriteGreen);
            }

            // sem ZeroReg o R0 guarda uma cópia de todo resultado escrito em outro registrador
            if (register == 0 && w.R0Latched)
            {
                return ("cópia", UiThemeFactory.AccentWriteGreen);
            }
        }

        return read ? ("leu", UiThemeFactory.AccentReadBlue) : (string.Empty, null);
    }

    private void DrawFlags(CpuSnapshot snap, float width)
    {
        bool[] values = { snap.Flags.Of, snap.Flags.NotOf, snap.Flags.Zf, snap.Flags.NotZf, snap.Flags.Pf, snap.Flags.Nf };
        bool locked = CfgBits.IsOn(snap.Cfg, CfgMode.FlagsLock);
        string caption = locked ? "Flags travadas" : "Flags";
        float captionWidth = TextWidth(caption, UiThemeFactory.SansFont, 12);
        DrawText(caption, UiThemeFactory.SansFont, 12, 4, FlagsTop, captionWidth, locked ? UiThemeFactory.AccentWarnAmber : UiThemeFactory.TextMuted);
        float left = captionWidth + 16;
        float step = Mathf.Min(68, (width - left) / values.Length);
        for (int i = 0; i < values.Length; i++)
        {
            float x = left + i * step;
            DrawLamp(new Rect2(x, FlagsTop, FlagLamp, FlagLamp), values[i]);
            DrawText(FlagNames[i], UiThemeFactory.MonoFont, 11, x + FlagLamp + 4, FlagsTop + 1, step - FlagLamp - 4,
                values[i] ? UiThemeFactory.TextPrimary : UiThemeFactory.TextMuted);
        }
    }

    private void DrawLamp(Rect2 rect, bool on)
    {
        DrawTextureRect(on ? _lampOn : _lampOff, rect, false);
        if (on)
        {
            DrawRect(rect.Grow(Mathf.Max(1, rect.Size.X * 0.08f)), Glow);
        }
    }

    private void DrawRule(float y, float width) => DrawRect(new Rect2(0, y, width, 1), UiThemeFactory.BorderSubtle);

    private void DrawText(string text, Font font, int size, float left, float top, float maxWidth, Color color,
        HorizontalAlignment alignment = HorizontalAlignment.Left)
    {
        if (maxWidth <= 0 || text.Length == 0)
        {
            return;
        }

        _line.Clear();
        _line.AddString(text, font, size);
        _line.Width = maxWidth;
        _line.Alignment = alignment;
        _line.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        _line.Draw(GetCanvasItem(), new Vector2(left, top), color);
    }

    private static float TextWidth(string text, Font font, int size) =>
        Mathf.Ceil(font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X) + 1;

    private static (float Size, float FieldGap) WordMetrics(float width, int fields)
    {
        const float fieldGap = 7f;
        float free = width - 8 - (16 - fields) * 2 - (fields - 1) * fieldGap;
        return (Mathf.Clamp(Mathf.Floor(free / 16), 8, WordLampMax), fieldGap);
    }

    public override string _GetTooltip(Vector2 atPosition)
    {
        if (_snap is null || _next is null)
        {
            return string.Empty;
        }

        if (atPosition.Y >= StepCaptionTop && atPosition.Y < Divider2)
        {
            return _explanation;
        }

        if (atPosition.Y >= FlagsTop && CfgBits.IsOn(_snap.Cfg, CfgMode.FlagsLock))
        {
            return "FlagsLock ligado: as instruções da ULA não mudam as flags.";
        }

        int row = (int)((atPosition.Y - RegsTop) / RegRow);
        if (atPosition.Y >= RegsTop && row < WwpuCpu.RegisterCount)
        {
            byte value = _snap.Registers[row];
            return $"R{row} = {value}\nhexadecimal {NumberFormatter.FormatByte(value, NumberBase.Hexadecimal)}\n"
                + $"binário {NumberFormatter.FormatByte(value, NumberBase.Binary)}\ncom sinal {NumberFormatter.FormatByte(value, NumberBase.Signed)}";
        }

        if (atPosition.Y >= WordTop && atPosition.Y < Divider1)
        {
            var spans = Isa.FieldSpans(_next.Format);
            (float size, float fieldGap) = WordMetrics(Size.X, spans.Count);
            float x = 4;
            foreach (FieldSpan span in spans)
            {
                float right = x + (span.Hi - span.Lo + 1) * (size + 2) - 2;
                if (atPosition.X >= x && atPosition.X <= right)
                {
                    int width = span.Hi - span.Lo + 1;
                    int field = (_next.Word >> span.Lo) & ((1 << width) - 1);
                    string bits = Convert.ToString(field, 2).PadLeft(width, '0');
                    string name = span.Kind == FieldKind.Unused ? "sem uso nesta instrução" : FieldName(span.Kind);
                    return $"{name}\nbits {span.Hi} a {span.Lo}: {bits} (= {field})";
                }

                x = right + fieldGap;
            }
        }

        return string.Empty;
    }
}
