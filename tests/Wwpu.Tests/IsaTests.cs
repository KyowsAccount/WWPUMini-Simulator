using System;
using Wwpu.Core;
using Xunit;

namespace Wwpu.Tests;

public sealed class IsaTests
{
    [Fact]
    public void Opcodes_MatchSpecTable()
    {
        Assert.Equal(0b00000, (byte)Opcode.Nop);
        Assert.Equal(0b00001, (byte)Opcode.Add);
        Assert.Equal(0b01010, (byte)Opcode.Xnor);
        Assert.Equal(0b01011, (byte)Opcode.Str);
        Assert.Equal(0b01111, (byte)Opcode.Jmp);
        Assert.Equal(0b10000, (byte)Opcode.Brc);
        Assert.Equal(0b10011, (byte)Opcode.Hlt);
        Assert.Equal(0b10100, (byte)Opcode.Cfg);
        Assert.Equal(0b10101, (byte)Opcode.Strx);
        Assert.Equal(0b10110, (byte)Opcode.Lodx);
    }

    [Fact]
    public void EncodeAlu_HasExpectedBitPattern()
    {
        // ADD R1,R2,R3 = 00001 001 010 011 00
        Assert.Equal((ushort)0b0000_1001_0100_1100, Isa.EncodeAlu(Opcode.Add, 1, 2, 3));
    }

    [Fact]
    public void EncodeImmediate_HasExpectedBitPattern()
    {
        // LDI R1,127 = 10001 001 01111111
        Assert.Equal((ushort)0b1000_1001_0111_1111, Isa.EncodeImmediate(Opcode.Ldi, 1, 127));
    }

    [Fact]
    public void RoundTrip_Alu3()
    {
        DecodedInstruction d = Isa.Decode(Isa.EncodeAlu(Opcode.Xnor, 7, 5, 2));
        Assert.Equal(Opcode.Xnor, d.Opcode);
        Assert.Equal(InstructionFormat.Alu3, d.Format);
        Assert.Equal((7, 5, 2), (d.A, d.B, d.D));
        Assert.Equal("XNOR", d.Mnemonic);
    }

    [Fact]
    public void RoundTrip_RegImm_Memory_Io_Mov_Branch_Cfg_Indirect()
    {
        DecodedInstruction imm = Isa.Decode(Isa.EncodeImmediate(Opcode.Adi, 3, 200));
        Assert.Equal((3, 200), (imm.A, imm.Imm8));

        DecodedInstruction mem = Isa.Decode(Isa.EncodeMemory(Opcode.Lod, 6, 127));
        Assert.Equal((6, 127), (mem.A, mem.Addr7));

        DecodedInstruction input = Isa.Decode(Isa.EncodeIn(5, 4));
        Assert.Equal(Opcode.In, input.Opcode);
        Assert.Equal((5, 4), (input.Port, input.D));

        DecodedInstruction output = Isa.Decode(Isa.EncodeOut(6, 3));
        Assert.Equal((6, 3), (output.Port, output.B));

        DecodedInstruction mov = Isa.Decode(Isa.EncodeMov(2, 7));
        Assert.Equal((2, 7), (mov.A, mov.D));

        DecodedInstruction jmp = Isa.Decode(Isa.EncodeJmp(250));
        Assert.Equal(250, jmp.Target);

        DecodedInstruction brc = Isa.Decode(Isa.EncodeBrc(3, 42));
        Assert.Equal((3, 42), (brc.Cond, brc.Target));

        DecodedInstruction cfg = Isa.Decode(Isa.EncodeCfg(6, true));
        Assert.Equal((6, true), (cfg.Mode, cfg.State));

        DecodedInstruction ind = Isa.Decode(Isa.EncodeIndirect(Opcode.Lodx, 1, 2));
        Assert.Equal(Opcode.Lodx, ind.Opcode);
        Assert.Equal((1, 2), (ind.A, ind.B));
    }

    [Fact]
    public void UndefinedOpcode_IsFlaggedAndFormatUndefined()
    {
        DecodedInstruction d = Isa.Decode(0xFFFF);
        Assert.False(d.IsDefined);
        Assert.Equal(InstructionFormat.Undefined, d.Format);
        Assert.Equal("???", d.Mnemonic);
    }

    [Fact]
    public void Encode_RejectsOutOfRangeFields()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Isa.EncodeAlu(Opcode.Add, 8, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Isa.EncodeMemory(Opcode.Str, 0, 128));
        Assert.Throws<ArgumentOutOfRangeException>(() => Isa.EncodeImmediate(Opcode.Ldi, 0, 256));
        Assert.Throws<ArgumentException>(() => Isa.EncodeAlu(Opcode.Adi, 0, 0, 0));
    }
}
