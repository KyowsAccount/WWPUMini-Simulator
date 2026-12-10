using System;
using Godot;
using Wwpu.Core;

namespace Wwpu.GodotApp;

/// <summary>Persistência de preferências do simulador em <c>user://settings.cfg</c>.</summary>
public sealed class SimulatorSettings
{
    public const string SettingsPath = "user://settings.cfg";
    public const double RealTimeHz = 1.0 / 7.0;
    public const double MaxClockHz = 2000.0;

    public int PixelScale { get; set; } = 1; // 1 = 1x1 (16x16), 2 = 2x2 (32x32)
    public int LampSizePx { get; set; } = 24; // múltiplos de 8: 8..32
    public bool ShowGridLines { get; set; } = true;
    public bool BloomEnabled { get; set; } = true;
    public bool ShowVideoBuffer { get; set; } = false;
    public double ClockHz { get; set; } = RealTimeHz;
    public CpuVariant Variant { get; set; } = CpuVariant.Normal;
    public bool KeyboardToIn2 { get; set; } = false;
    public int RunNCycles { get; set; } = 10;
    public bool TraceExpanded { get; set; } = true;
    public NumberBase DisplayBase { get; set; } = NumberBase.Hexadecimal;
    public double UiScale { get; set; } = 1.0; // acessibilidade: Ctrl +/- /0
    public const double MinUiScale = 0.8;
    public const double MaxUiScale = 1.6;

    public static double SliderToHz(double normalized)
    {
        double t = Math.Clamp(normalized, 0.0, 1.0);
        return RealTimeHz * Math.Pow(MaxClockHz / RealTimeHz, t);
    }

    public static double HzToSlider(double hz)
    {
        double clamped = Math.Clamp(hz, RealTimeHz, MaxClockHz);
        return Math.Log(clamped / RealTimeHz) / Math.Log(MaxClockHz / RealTimeHz);
    }

    public static SimulatorSettings Load()
    {
        SimulatorSettings settings = new SimulatorSettings();
        ConfigFile cfg = new ConfigFile();
        if (cfg.Load(SettingsPath) != Error.Ok)
        {
            return settings;
        }

        int scale = cfg.GetValue("display", "pixel_scale", settings.PixelScale).AsInt32();
        settings.PixelScale = scale == 2 ? 2 : 1;

        int lampSize = cfg.GetValue("display", "lamp_size", settings.LampSizePx).AsInt32();
        lampSize = Math.Clamp((int)Math.Round(lampSize / 8.0) * 8, 8, 32);
        settings.LampSizePx = lampSize;

        settings.ShowGridLines = cfg.GetValue("display", "show_grid_lines", settings.ShowGridLines).AsBool();
        settings.BloomEnabled = cfg.GetValue("display", "bloom_enabled", settings.BloomEnabled).AsBool();
        settings.ShowVideoBuffer = cfg.GetValue("display", "show_video_buffer", settings.ShowVideoBuffer).AsBool();

        settings.ClockHz = Math.Clamp(cfg.GetValue("cpu", "clock_hz", settings.ClockHz).AsDouble(), RealTimeHz, MaxClockHz);
        int rawVariant = cfg.GetValue("cpu", "variant", (int)settings.Variant).AsInt32();
        settings.Variant = Enum.IsDefined(typeof(CpuVariant), rawVariant) ? (CpuVariant)rawVariant : CpuVariant.Normal;
        settings.KeyboardToIn2 = cfg.GetValue("cpu", "keyboard_to_in2", settings.KeyboardToIn2).AsBool();
        settings.RunNCycles = Math.Clamp(cfg.GetValue("cpu", "n_cycles", settings.RunNCycles).AsInt32(), 1, 10000);

        settings.TraceExpanded = cfg.GetValue("ui", "trace_expanded", settings.TraceExpanded).AsBool();
        int rawBase = cfg.GetValue("ui", "display_base", (int)settings.DisplayBase).AsInt32();
        settings.DisplayBase = Enum.IsDefined(typeof(NumberBase), rawBase) ? (NumberBase)rawBase : NumberBase.Hexadecimal;
        settings.UiScale = Math.Clamp(cfg.GetValue("ui", "ui_scale", settings.UiScale).AsDouble(), MinUiScale, MaxUiScale);
        return settings;
    }

    public void Save()
    {
        ConfigFile cfg = new ConfigFile();
        cfg.SetValue("display", "pixel_scale", PixelScale);
        cfg.SetValue("display", "lamp_size", LampSizePx);
        cfg.SetValue("display", "show_grid_lines", ShowGridLines);
        cfg.SetValue("display", "bloom_enabled", BloomEnabled);
        cfg.SetValue("display", "show_video_buffer", ShowVideoBuffer);
        cfg.SetValue("cpu", "clock_hz", ClockHz);
        cfg.SetValue("cpu", "variant", (int)Variant);
        cfg.SetValue("cpu", "keyboard_to_in2", KeyboardToIn2);
        cfg.SetValue("cpu", "n_cycles", RunNCycles);
        cfg.SetValue("ui", "trace_expanded", TraceExpanded);
        cfg.SetValue("ui", "display_base", (int)DisplayBase);
        cfg.SetValue("ui", "ui_scale", UiScale);
        cfg.Save(SettingsPath);
    }
}
