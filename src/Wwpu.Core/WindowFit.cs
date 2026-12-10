using System;

namespace Wwpu.Core;

/// <summary>Tamanho inicial e mínimo da janela, calculados a partir da área útil do monitor (pixels).</summary>
public readonly record struct WindowFit(int Width, int Height, int MinWidth, int MinHeight)
{
    public const int MinSideWidth = 960;
    public const int MinSideHeight = 600;
    private const double ScreenFraction = 0.92;

    /// <summary>Janela ocupa 92% da área útil (nunca maior que ela); o mínimo nunca excede a área útil.</summary>
    public static WindowFit Compute(int usableWidth, int usableHeight)
    {
        int uw = Math.Max(usableWidth, 1);
        int uh = Math.Max(usableHeight, 1);
        int minW = Math.Min(MinSideWidth, uw);
        int minH = Math.Min(MinSideHeight, uh);
        int w = Math.Clamp((int)(uw * ScreenFraction), minW, uw);
        int h = Math.Clamp((int)(uh * ScreenFraction), minH, uh);
        return new WindowFit(w, h, minW, minH);
    }
}
