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
}
