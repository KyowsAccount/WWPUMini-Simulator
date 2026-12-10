using Wwpu.Core;
using Xunit;

namespace Wwpu.Tests;

public class WindowFitTests
{
    [Theory]
    [InlineData(1366, 728)]   // notebook 1366x768 sem a barra de tarefas
    [InlineData(1920, 1040)]
    [InlineData(3840, 2120)]
    [InlineData(800, 500)]    // área útil menor que o mínimo preferido
    public void WindowNeverExceedsUsableArea(int uw, int uh)
    {
        WindowFit fit = WindowFit.Compute(uw, uh);
        Assert.InRange(fit.Width, 1, uw);
        Assert.InRange(fit.Height, 1, uh);
        Assert.True(fit.MinWidth <= fit.Width && fit.MinHeight <= fit.Height);
    }

    [Fact]
    public void LargeScreenUsesMostOfIt()
    {
        WindowFit fit = WindowFit.Compute(1920, 1040);
        Assert.Equal(1766, fit.Width);
        Assert.Equal(956, fit.Height);
    }
}
