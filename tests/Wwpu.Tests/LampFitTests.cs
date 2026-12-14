using Wwpu.Core;
using Xunit;

namespace Wwpu.Tests;

public sealed class LampFitTests
{
    [Theory]
    [InlineData(164f, 16, 24, 10)]   // altura limitada: encolhe em passos de 2 px
    [InlineData(500f, 16, 24, 24)]   // sobra espaço: vale o tamanho escolhido
    [InlineData(500f, 16, 32, 30)]   // 500/16 = 31,25 -> 30
    [InlineData(164f, 32, 24, 4)]    // 2x2 (32 lâmpadas): 5,1 -> 4
    [InlineData(10f, 16, 24, 4)]     // mínimo de 4 px
    [InlineData(0f, 16, 24, 24)]     // sem layout ainda: mantém o escolhido
    public void Size_FitsTheWholeGridInTheRoomAvailable(float room, int cells, int chosen, int expected)
    {
        Assert.Equal(expected, LampFit.Size(room, cells, chosen));
    }

    [Theory]
    [InlineData(164f, 16, 24)]
    [InlineData(300f, 32, 32)]
    [InlineData(90f, 16, 24)]
    public void Size_NeverOverflowsTheRoom_WhenTheMinimumFits(float room, int cells, int chosen)
    {
        Assert.True(LampFit.Size(room, cells, chosen) * cells <= room);
    }
}
