using System;

namespace Wwpu.Core;

/// <summary>Escala logarítmica do slider de clock: do clock real do hardware (7 s por ciclo) a 2000 Hz.</summary>
public static class ClockScale
{
    public const double RealTimeHz = 1.0 / 7.0;
    public const double MaxHz = 2000.0;

    public static double SliderToHz(double normalized)
    {
        double t = Math.Clamp(normalized, 0.0, 1.0);
        return RealTimeHz * Math.Pow(MaxHz / RealTimeHz, t);
    }

    public static double HzToSlider(double hz)
    {
        double clamped = Math.Clamp(hz, RealTimeHz, MaxHz);
        return Math.Log(clamped / RealTimeHz) / Math.Log(MaxHz / RealTimeHz);
    }
}
