using Wwpu.Core;
using Xunit;

namespace Wwpu.Tests;

public sealed class NumberFormatterTests
{
    [Theory]
    [InlineData(NumberBase.Decimal, "300")]
    [InlineData(NumberBase.Hexadecimal, "0x012C")]
    [InlineData(NumberBase.Binary, "0b0000000100101100")]
    [InlineData(NumberBase.Signed, "300")]
    public void FormatAddress_Above255_UsesWiderFields(NumberBase numberBase, string expected)
    {
        Assert.Equal(expected, NumberFormatter.FormatAddress(300, numberBase));
    }

    [Theory]
    [InlineData("300", 300, true)]
    [InlineData("0x1F4", 500, true)]
    [InlineData("0b100000000", 256, true)]
    [InlineData("65535", 65535, true)]
    [InlineData("65536", 0, false)]
    [InlineData("-1", 0, false)]
    [InlineData("abc", 0, false)]
    [InlineData("", 0, false)]
    public void TryParseAddress_AcceptsDecimalHexAndBinaryUpTo65535(string text, int expected, bool ok)
    {
        Assert.Equal((ok, expected), (NumberFormatter.TryParseAddress(text, out int value), ok ? value : 0));
    }

    [Theory]
    [InlineData(NumberBase.Decimal, "255")]
    [InlineData(NumberBase.Hexadecimal, "0xFF")]
    [InlineData(NumberBase.Binary, "0b11111111")]
    [InlineData(NumberBase.Signed, "255")] // endereço não tem sinal: 255 nunca vira -1
    public void FormatAddress_FollowsTheBase_ButNeverShowsANegativeAddress(NumberBase numberBase, string expected)
    {
        Assert.Equal(expected, NumberFormatter.FormatAddress(255, numberBase));
    }

    [Theory]
    [InlineData(NumberBase.Decimal, "200")]
    [InlineData(NumberBase.Hexadecimal, "0xC8")]
    [InlineData(NumberBase.Binary, "0b11001000")]
    [InlineData(NumberBase.Signed, "-56")]
    public void FormatByte_FollowsTheChosenBase(NumberBase numberBase, string expected)
    {
        Assert.Equal(expected, NumberFormatter.FormatByte(200, numberBase));
    }

    [Theory]
    [InlineData(NumberBase.Decimal, "32561")]
    [InlineData(NumberBase.Hexadecimal, "0x7F31")]
    [InlineData(NumberBase.Binary, "01 111 111 001 10001")] // agrupa nas fronteiras dos campos da instrução
    [InlineData(NumberBase.Signed, "32561")]
    public void FormatWord_FollowsTheChosenBase(NumberBase numberBase, string expected)
    {
        Assert.Equal(expected, NumberFormatter.FormatWord(0x7F31, numberBase));
    }

    [Fact]
    public void FormatWord_Signed_ShowsNegativeForHighBit()
    {
        Assert.Equal("-1", NumberFormatter.FormatWord(0xFFFF, NumberBase.Signed));
    }

    [Theory]
    [InlineData(0x1FF, "1_1111_1111")]
    [InlineData(0x100, "1_0000_0000")]
    [InlineData(0x00A, "0_0000_1010")]
    public void FormatBinary9_SeparatesTheNinthBit(int value, string expected)
    {
        Assert.Equal(expected, NumberFormatter.FormatBinary9(value));
    }

    [Theory]
    [InlineData(65, 'A')]
    [InlineData(10, '.')]
    [InlineData(127, '.')]
    public void ToAsciiChar_ReplacesNonPrintableWithDot(int value, char expected)
    {
        Assert.Equal(expected, NumberFormatter.ToAsciiChar((byte)value));
    }

    [Theory]
    [InlineData("65", 65)]
    [InlineData(" 7 ", 7)]
    [InlineData("0x41", 65)]
    [InlineData("0X41", 65)]
    [InlineData("0b0100_0001", 65)]
    [InlineData("0b1", 1)]
    [InlineData("-1", 255)]
    [InlineData("-128", 128)]
    [InlineData("255", 255)]
    public void TryParseByte_AcceptsDecimalSignedHexAndBinary(string text, int expected)
    {
        Assert.True(NumberFormatter.TryParseByte(text, out byte value));
        Assert.Equal(expected, value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("256")]
    [InlineData("-129")]
    [InlineData("0x1FF")]
    [InlineData("0b")]
    [InlineData("0b100000000")]
    [InlineData("0b102")]
    [InlineData("abc")]
    public void TryParseByte_RejectsOutOfRangeAndMalformedText(string text)
    {
        Assert.False(NumberFormatter.TryParseByte(text, out _));
    }
}
