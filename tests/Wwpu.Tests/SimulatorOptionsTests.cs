using Wwpu.Core;
using Xunit;

namespace Wwpu.Tests;

public sealed class SimulatorOptionsTests
{
    [Fact]
    public void Defaults_MatchDocumentedAssumptionsInDecisoes()
    {
        SimulatorOptions options = new SimulatorOptions();

        Assert.Equal(CpuVariant.Normal, options.Variant);
        Assert.True(options.SafeModeFlagsUseRawResult);
        Assert.True(options.SafeModeSaturatesSubtractionBorrow);
        Assert.True(options.RomModeOverridesRcwCramWrite);
        Assert.False(options.RcwCramReadClearsCell);
        Assert.False(options.R0LatchesResult);
        Assert.Equal(IndirectAddressMode.Port6, options.IndirectMode);
        Assert.True(options.MaskIndirectRamAddress);
        Assert.True(options.UndefinedOpcodeActsAsNop);
    }

    [Fact]
    public void WithExpression_CreatesModifiedCopyWithoutMutatingOriginal()
    {
        SimulatorOptions baseline = new SimulatorOptions();
        SimulatorOptions network = baseline with
        {
            Variant = CpuVariant.Network,
            IndirectMode = IndirectAddressMode.Register
        };

        Assert.Equal(CpuVariant.Normal, baseline.Variant);
        Assert.Equal(IndirectAddressMode.Port6, baseline.IndirectMode);
        Assert.Equal(CpuVariant.Network, network.Variant);
        Assert.Equal(IndirectAddressMode.Register, network.IndirectMode);
    }
}
