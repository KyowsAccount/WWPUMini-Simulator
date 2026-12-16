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

    // Layout do autor (12/12/2026), bit 0 = LSB: opcode [4:0]; A/porta/flag/modo [7:5]; B [10:8];
    // registrador de escrita [13:11]; imediato, alvo do PC ou endereço da RAM [15:8]. Palavras calculadas à mão.
    [Fact]
    public void Encode_MatchesAuthorLayout()
    {
        Assert.Equal((ushort)0x1A21, Isa.EncodeAlu(Opcode.Add, 1, 2, 3));
        Assert.Equal((ushort)0x3582, Isa.EncodeAlu(Opcode.Sub, 4, 5, 6));
        Assert.Equal((ushort)0xFFE6, Isa.EncodeImmediate(Opcode.Adi, 7, 255));
        Assert.Equal((ushort)0x0347, Isa.EncodeImmediate(Opcode.Sui, 2, 3));
        Assert.Equal((ushort)0x7F31, Isa.EncodeImmediate(Opcode.Ldi, 1, 127));
        Assert.Equal((ushort)0x642B, Isa.EncodeMemory(Opcode.Str, 1, 100));
        Assert.Equal((ushort)0x056C, Isa.EncodeMemory(Opcode.Lod, 3, 5));
        Assert.Equal((ushort)0x284D, Isa.EncodeIn(2, 5));
        Assert.Equal((ushort)0x072E, Isa.EncodeOut(1, 7));
        Assert.Equal((ushort)0x7F0F, Isa.EncodeJmp(127));
        Assert.Equal((ushort)0x7F70, Isa.EncodeBrc(3, 127));
        Assert.Equal((ushort)0x3052, Isa.EncodeMov(2, 6));
        Assert.Equal((ushort)0x4014, Isa.EncodeCfg(0x40));
        Assert.Equal((ushort)0x0000, Isa.EncodeSimple(Opcode.Nop));
        Assert.Equal((ushort)0x0013, Isa.EncodeSimple(Opcode.Hlt));
        Assert.Equal((ushort)0x0355, Isa.EncodeIndirect(Opcode.Strx, 2, 3));
        Assert.Equal((ushort)0x0596, Isa.EncodeIndirect(Opcode.Lodx, 4, 5));
    }

    [Fact]
    public void Decode_ReadsFieldsFromAuthorLayout_AndRamAddressIsSevenBits()
    {
        DecodedInstruction alu = Isa.Decode(0x1A21);
        Assert.Equal((Opcode.Add, 1, 2, 3), (alu.Opcode, alu.A, alu.B, alu.D));

        // O campo de endereço direto tem 8 bits em [15:8]; a RAM padrão (128 bytes) mascara o bit 15 na execução.
        Assert.Equal(127, Isa.Decode(0xFF2B).Addr7);
        Assert.Equal(0x7F, Isa.Decode(0x7F2B).Addr7);
        Assert.Equal(255, Isa.Decode(0xFF31).Imm8);
    }

    [Fact]
    public void FieldSpans_CoverTheWholeWordWithoutOverlap_ForEveryFormat()
    {
        foreach (InstructionFormat format in Enum.GetValues<InstructionFormat>())
        {
            System.Collections.Generic.IReadOnlyList<FieldSpan> spans = Isa.FieldSpans(format);
            int next = 15;
            foreach (FieldSpan span in spans)
            {
                Assert.Equal(next, span.Hi);
                Assert.True(span.Lo <= span.Hi);
                next = span.Lo - 1;
            }

            Assert.Equal(-1, next);
            Assert.Equal(FieldKind.Opcode, spans[^1].Kind);
        }
    }

    [Fact]
    public void FieldSpans_UsedBitsAreExactlyTheBitsEncodeWrites()
    {
        // Todos os campos no máximo: cada bit "usado" (fora o opcode) vai a 1 e nenhum bit "n/u" é gravado.
        (InstructionFormat Format, ushort Word)[] maxed =
        {
            (InstructionFormat.Alu3, Isa.EncodeAlu(Opcode.Add, 7, 7, 7)),
            (InstructionFormat.RegImm, Isa.EncodeImmediate(Opcode.Ldi, 7, 255)),
            (InstructionFormat.RamDirect, Isa.EncodeMemory(Opcode.Str, 7, 255)),
            (InstructionFormat.Imm8, Isa.EncodePage(255)),
            (InstructionFormat.In, Isa.EncodeIn(7, 7)),
            (InstructionFormat.Out, Isa.EncodeOut(7, 7)),
            (InstructionFormat.Mov, Isa.EncodeMov(7, 7)),
            (InstructionFormat.Jmp, Isa.EncodeJmp(255)),
            (InstructionFormat.Brc, Isa.EncodeBrc(7, 255)),
            (InstructionFormat.Cfg, Isa.EncodeCfg(0xFF)),
            (InstructionFormat.Indirect, Isa.EncodeIndirect(Opcode.Strx, 7, 7)),
            (InstructionFormat.None, Isa.EncodeSimple(Opcode.Hlt)),
        };

        foreach ((InstructionFormat format, ushort word) in maxed)
        {
            Assert.Equal(format, Isa.Decode(word).Format);
            int used = 0;
            foreach (FieldSpan span in Isa.FieldSpans(format))
            {
                if (span.Kind == FieldKind.Unused)
                {
                    continue;
                }

                for (int bit = span.Lo; bit <= span.Hi; bit++)
                {
                    used |= 1 << bit;
                }
            }

            Assert.Equal(used & ~Isa.OpcodeMask, word & ~Isa.OpcodeMask);
        }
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

        DecodedInstruction cfg = Isa.Decode(Isa.EncodeCfg(0x41));
        Assert.Equal(0x41, cfg.Imm8);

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
        Assert.Throws<ArgumentOutOfRangeException>(() => Isa.EncodeMemory(Opcode.Str, 0, 256)); // 8 bits (a RAM padrão de 128 ignora o bit 15)
        Assert.Throws<ArgumentOutOfRangeException>(() => Isa.EncodePage(256));
        Assert.Throws<ArgumentOutOfRangeException>(() => Isa.EncodeBank(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Isa.EncodeImmediate(Opcode.Ldi, 0, 256));
        Assert.Throws<ArgumentException>(() => Isa.EncodeAlu(Opcode.Adi, 0, 0, 0));
    }
}
