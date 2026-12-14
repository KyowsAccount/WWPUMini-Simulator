using Wwpu.Core;
using Xunit;

namespace Wwpu.Tests;

/// <summary>Quais registradores a última instrução usou como Ra, Rb e Rd (marcas [Ra][Rb][Rd] do inspetor).</summary>
public sealed class RegisterRolesTests
{
    private static StepTrace Run(string source, CpuVariant variant, int steps = 1)
    {
        SimulatorHost host = new SimulatorHost(variant);
        Assert.True(host.AssembleAndLoad(source).Success);
        StepTrace last = host.Step();
        for (int i = 1; i < steps; i++)
        {
            last = host.Step();
        }

        return last;
    }

    [Fact]
    public void NoTrace_HasNoRoles() => Assert.Equal((null, null, null), RegisterRoles.Of(null));

    [Theory]
    [InlineData("STRX R3, [R2]")]
    [InlineData("LODX R5, [R2]")]
    public void IndirectOutsideNetwork_ActsAsNop_SoNoRegisterIsMarked(string source)
    {
        Assert.Equal((null, null, null), RegisterRoles.Of(Run(source + "\nHLT", CpuVariant.Normal)));
        Assert.Equal((null, null, null), RegisterRoles.Of(Run(source + "\nHLT", CpuVariant.Gpu)));
    }

    [Fact]
    public void IndirectInNetwork_Port6Mode_ReadsOnlyTheDataRegister()
    {
        // Padrão do hardware: o endereço vem da porta OUT 6, então Rb não é lido.
        Assert.Equal((3, null, null), RegisterRoles.Of(Run("STRX R3, [R2]\nHLT", CpuVariant.Network)));
        Assert.Equal((null, null, 5), RegisterRoles.Of(Run("LODX R5, [R2]\nHLT", CpuVariant.Network)));
    }

    [Fact]
    public void IndirectInNetwork_RegisterMode_AlsoMarksTheAddressRegister()
    {
        SimulatorHost strx = new SimulatorHost(CpuVariant.Network);
        strx.SetIndirectMode(IndirectAddressMode.Register);
        Assert.True(strx.AssembleAndLoad("STRX R3, [R2]\nHLT").Success);
        Assert.Equal((3, 2, null), RegisterRoles.Of(strx.Step()));

        SimulatorHost lodx = new SimulatorHost(CpuVariant.Network);
        lodx.SetIndirectMode(IndirectAddressMode.Register);
        Assert.True(lodx.AssembleAndLoad("LODX R5, [R2]\nHLT").Success);
        Assert.Equal((null, 2, 5), RegisterRoles.Of(lodx.Step()));
    }

    [Fact]
    public void RegularInstructions_KeepTheirRoles()
    {
        Assert.Equal((1, 2, 3), RegisterRoles.Of(Run("ADD R1, R2, R3\nHLT", CpuVariant.Normal)));
        Assert.Equal((null, null, 4), RegisterRoles.Of(Run("LDI R4, 9\nHLT", CpuVariant.Normal)));
        Assert.Equal((4, null, 4), RegisterRoles.Of(Run("LDI R4, 9\nADI R4, 1\nHLT", CpuVariant.Normal, steps: 2)));
        Assert.Equal((null, 6, null), RegisterRoles.Of(Run("OUT 1, R6\nHLT", CpuVariant.Normal)));
        Assert.Equal((null, null, null), RegisterRoles.Of(Run("NOP\nHLT", CpuVariant.Normal)));
    }
}
