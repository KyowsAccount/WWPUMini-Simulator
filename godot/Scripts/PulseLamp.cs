using System;
using Godot;

namespace Wwpu.GodotApp;

/// <summary>
/// Lâmpada de pulso do clock: acende (âmbar) a cada instrução executada e apaga em ~0,2 s;
/// fica vermelha quando a CPU está em HLT. É o sinal de vida da máquina na barra de controle.
/// </summary>
public partial class PulseLamp : Control
{
    private const double GlowSeconds = 0.18;
    private double _glow;
    private bool _halted;

    public PulseLamp()
    {
        CustomMinimumSize = new Vector2(18, 18);
        TooltipText = "Pulso do clock: acende a cada instrução executada; vermelho = CPU em HLT.";
    }

    public override void _Ready() => SetProcess(false);

    public void Pulse()
    {
        _glow = 1.0;
        SetProcess(true);
        QueueRedraw();
    }

    public void SetHalted(bool halted)
    {
        if (_halted != halted)
        {
            _halted = halted;
            QueueRedraw();
        }
    }

    public override void _Process(double delta)
    {
        _glow = Math.Max(0.0, _glow - delta / GlowSeconds);
        QueueRedraw();
        if (_glow <= 0.0)
        {
            SetProcess(false);
        }
    }

    public override void _Draw()
    {
        Vector2 center = Size / 2f;
        float glow = (float)_glow;
        Color body = _halted
            ? UiThemeFactory.Accent
            : UiThemeFactory.BgControl.Lerp(UiThemeFactory.LampAmber, glow);
        if (!_halted && glow > 0f)
        {
            DrawCircle(center, 8.5f, new Color(UiThemeFactory.LampAmber, 0.22f * glow));
        }

        DrawCircle(center, 5.5f, body);
        DrawArc(center, 5.5f, 0f, Mathf.Tau, 24, UiThemeFactory.BorderControl, 1.0f);
    }
}
