using Wwpu.Core;
using Xunit;

namespace Wwpu.Tests;

public sealed class ClockScaleTests
{
    [Fact]
    public void Bounds_AreTheHardwareClockAndTheSimulatorMaximum()
    {
        Assert.Equal(1.0 / 7.0, ClockScale.RealTimeHz, 12);
        Assert.Equal(2000.0, ClockScale.MaxHz);
    }

    [Fact]
    public void SliderEnds_MapToTheBounds()
    {
        Assert.Equal(ClockScale.RealTimeHz, ClockScale.SliderToHz(0.0), 12);
        Assert.Equal(ClockScale.MaxHz, ClockScale.SliderToHz(1.0), 6);
        Assert.Equal(0.0, ClockScale.HzToSlider(ClockScale.RealTimeHz), 12);
        Assert.Equal(1.0, ClockScale.HzToSlider(ClockScale.MaxHz), 12);
    }

    [Theory]
    [InlineData(0.5)]
    [InlineData(5.0)]
    [InlineData(100.0)]
    [InlineData(1999.0)]
    public void HzToSlider_AndBack_RoundTrips(double hz)
    {
        Assert.Equal(hz, ClockScale.SliderToHz(ClockScale.HzToSlider(hz)), 6);
    }

    [Fact]
    public void ValuesOutsideTheRange_AreClamped()
    {
        Assert.Equal(0.0, ClockScale.HzToSlider(0.01), 12);
        Assert.Equal(1.0, ClockScale.HzToSlider(99999.0), 12);
        Assert.Equal(ClockScale.MaxHz, ClockScale.SliderToHz(2.0), 6);
        Assert.Equal(ClockScale.RealTimeHz, ClockScale.SliderToHz(-1.0), 12);
    }

    [Fact]
    public void Slider_IsMonotonic()
    {
        double previous = 0;
        for (int i = 1; i <= 20; i++)
        {
            double hz = ClockScale.SliderToHz(i / 20.0);
            Assert.True(hz > previous);
            previous = hz;
        }
    }

    [Fact]
    public void TakeDueSteps_ReturnsWholeStepsAndKeepsTheFraction()
    {
        double acc = 0;
        Assert.Equal(0, ClockScale.TakeDueSteps(ref acc, 0.25, 2.0, 200)); // 0,5 passo
        Assert.Equal(0.5, acc, 12);
        Assert.Equal(1, ClockScale.TakeDueSteps(ref acc, 0.25, 2.0, 200)); // 1 passo inteiro
        Assert.Equal(0.0, acc, 12);
        Assert.Equal(5, ClockScale.TakeDueSteps(ref acc, 0.5, 10.0, 200));
    }

    [Fact]
    public void TakeDueSteps_AfterAHitch_DropsTheDebtInsteadOfBursting()
    {
        double acc = 0;
        // quadro de 1 s a 2000 Hz = 2000 passos devidos; só 200 cabem no quadro
        Assert.Equal(200, ClockScale.TakeDueSteps(ref acc, 1.0, 2000.0, 200));
        Assert.True(acc < 1.0, $"o excedente deve ser descartado, restou {acc}");
        // o quadro seguinte, sem tempo novo, não executa nada
        Assert.Equal(0, ClockScale.TakeDueSteps(ref acc, 0.0, 2000.0, 200));
    }
}
