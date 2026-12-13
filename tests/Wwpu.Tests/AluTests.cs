using System;
using Wwpu.Core;
using Xunit;

namespace Wwpu.Tests;

public sealed class AluTests
{
    [Theory]
    [InlineData(Opcode.Add, 127, 1, 128, false, true, false)]
    [InlineData(Opcode.Add, 255, 1, 0, true, false, true)]
    [InlineData(Opcode.Add, 250, 10, 4, true, false, false)]
    [InlineData(Opcode.Add, 200, 0, 200, false, true, false)]
    [InlineData(Opcode.Adi, 255, 1, 0, true, false, true)]
    public void Addition_FlagsFollowProjectDefinitions(Opcode op, int a, int b, int r, bool of, bool pf, bool zf)
    {
        AluResult result = Alu.Compute(op, (byte)a, (byte)b);
        Assert.Equal(r, result.R);
        Assert.Equal(of, result.Flags.Of);
        Assert.Equal(pf, result.Flags.Pf);
        Assert.Equal(zf, result.Flags.Zf);
        Assert.Equal(!of, result.Flags.NotOf);
        Assert.Equal(!zf, result.Flags.NotZf);
    }

    [Fact]
    public void Addition_RawResultKeepsNinthBit()
    {
        Assert.Equal(260, Alu.Compute(Opcode.Add, 250, 10).Q);
    }

    [Theory]
    [InlineData(10, 3, 7, false)]
    [InlineData(3, 10, 249, true)]
    [InlineData(5, 5, 0, false)]
    [InlineData(0, 1, 255, true)]
    public void Subtraction_BitEightIsBorrow(int a, int b, int r, bool borrow)
    {
        AluResult result = Alu.Compute(Opcode.Sub, (byte)a, (byte)b);
        Assert.Equal(r, result.R);
        Assert.Equal(borrow, result.Flags.Of);
        Assert.Equal((a - b) & 0x1FF, result.Q);
    }

    [Theory]
    [InlineData(Opcode.And, 0xF0, 0x3C, 0x30)]
    [InlineData(Opcode.Or, 0xF0, 0x0F, 0xFF)]
    [InlineData(Opcode.Xor, 0xFF, 0x0F, 0xF0)]
    [InlineData(Opcode.Nand, 0xFF, 0xFF, 0x00)]
    [InlineData(Opcode.Nand, 0x00, 0xFF, 0xFF)]
    [InlineData(Opcode.Nor, 0x00, 0x00, 0xFF)]
    [InlineData(Opcode.Nor, 0xF0, 0x0F, 0x00)]
    [InlineData(Opcode.Xnor, 0xFF, 0xFF, 0xFF)]
    [InlineData(Opcode.Xnor, 0xFF, 0x00, 0x00)]
    public void Logical_ResultsAreEightBitsAndNeverSetOf(Opcode op, int a, int b, int expected)
    {
        AluResult result = Alu.Compute(op, (byte)a, (byte)b);
        Assert.Equal(expected, result.R);
        Assert.Equal(expected, result.Q);
        Assert.False(result.Flags.Of);
    }

    [Theory]
    [InlineData(0x00, false)]
    [InlineData(0x7F, false)]
    [InlineData(0x80, true)]
    [InlineData(0xFF, true)]
    public void Pf_IsBitSevenOfResult(int r, bool pf)
    {
        CpuFlags flags = Alu.ComputeFlags(r);
        Assert.Equal(pf, flags.Pf);
        Assert.Equal(!pf, flags.Nf); // hipótese B4: NF = !PF
    }

    [Fact]
    public void Compute_RejectsNonAluOpcode()
    {
        Assert.Throws<ArgumentException>(() => Alu.Compute(Opcode.Ldi, 0, 0));
    }

    [Theory]
    // Códigos definidos pelo autor (12/12/2026): 1=PF 2=NF 3=ZF 4=!ZF 5=!OF 6=OF.
    [InlineData(0, false)]
    [InlineData(1, true)]   // PF
    [InlineData(2, false)]  // NF
    [InlineData(3, false)]  // ZF
    [InlineData(4, true)]   // !ZF
    [InlineData(5, false)]  // !OF
    [InlineData(6, true)]   // OF
    [InlineData(7, false)]
    public void Brc_SelectorMapping(byte selector, bool expected)
    {
        CpuFlags flags = new CpuFlags(Of: true, Zf: false, Pf: true, Nf: false);
        Assert.Equal(expected, flags.EvaluateBrc(selector));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    public void Brc_ReservedSelectorsNeverBranch(byte selector)
    {
        Assert.False(new CpuFlags(true, true, true, true).EvaluateBrc(selector));
        Assert.False(new CpuFlags(false, false, false, false).EvaluateBrc(selector));
    }
}
