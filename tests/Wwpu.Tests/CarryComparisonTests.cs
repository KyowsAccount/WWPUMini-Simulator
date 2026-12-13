using Wwpu.Core;
using Xunit;

namespace Wwpu.Tests;

/// <summary>
/// A técnica de comparação do compilador: a &gt; b (sem sinal) é o carry (OF) de a + (255 - b), e 255 - b = NAND(b, b).
/// Conferida nos 65.536 pares, na própria CPU simulada.
/// </summary>
public sealed class CarryComparisonTests
{
    [Fact]
    public void AddWithComplement_SetsOf_ExactlyWhenAIsGreater_ForAllPairs()
    {
        for (int a = 0; a < 256; a++)
        {
            for (int b = 0; b < 256; b++)
            {
                WwpuCpu cpu = T.RunToHalt(T.Cpu(
                    T.Ldi(1, a), T.Ldi(2, b),
                    T.Alu(Opcode.Nand, 2, 2, 3), // r3 = ~b
                    T.Add(1, 3, 3),              // OF = (a + 255 - b) >= 256
                    T.Hlt()));
                Assert.True(cpu.Flags.Of == (a > b), $"a={a} b={b}: OF={cpu.Flags.Of}");
            }
        }
    }

    [Fact]
    public void AddImmediateWithComplement_SetsOf_ExactlyWhenAIsGreaterThanTheConstant()
    {
        for (int a = 0; a < 256; a++)
        {
            for (int c = 0; c < 256; c++)
            {
                WwpuCpu cpu = T.RunToHalt(T.Cpu(T.Ldi(1, a), T.Adi(1, 255 - c), T.Hlt()));
                Assert.True(cpu.Flags.Of == (a > c), $"a={a} c={c}: OF={cpu.Flags.Of}");
            }
        }
    }
}
