using System.Collections.Generic;
using System.Collections.Immutable;
using Wwpu.Core;
using Xunit;

namespace Wwpu.Tests;

public sealed class DisassemblerAndHexTests
{
    public static IEnumerable<object[]> AllValidInstructions()
    {
        yield return new object[] { Isa.EncodeSimple(Opcode.Nop) };
        yield return new object[] { Isa.EncodeAlu(Opcode.Add, 1, 2, 3) };
        yield return new object[] { Isa.EncodeAlu(Opcode.Sub, 4, 5, 6) };
        yield return new object[] { Isa.EncodeAlu(Opcode.And, 0, 1, 2) };
        yield return new object[] { Isa.EncodeAlu(Opcode.Or, 2, 3, 4) };
        yield return new object[] { Isa.EncodeAlu(Opcode.Xor, 5, 6, 7) };
        yield return new object[] { Isa.EncodeImmediate(Opcode.Adi, 1, 10) };
        yield return new object[] { Isa.EncodeImmediate(Opcode.Sui, 2, 20) };
        yield return new object[] { Isa.EncodeAlu(Opcode.Nand, 1, 2, 3) };
        yield return new object[] { Isa.EncodeAlu(Opcode.Nor, 2, 3, 4) };
        yield return new object[] { Isa.EncodeAlu(Opcode.Xnor, 3, 4, 5) };
        yield return new object[] { Isa.EncodeMemory(Opcode.Str, 1, 5) };
        yield return new object[] { Isa.EncodeMemory(Opcode.Lod, 2, 127) };
        yield return new object[] { Isa.EncodeIn(3, 1) };
        yield return new object[] { Isa.EncodeOut(4, 2) };
        yield return new object[] { Isa.EncodeJmp(42) };
        yield return new object[] { Isa.EncodeBrc((int)BrcCondition.Of, 1) };
        yield return new object[] { Isa.EncodeBrc((int)BrcCondition.NotOf, 2) };
        yield return new object[] { Isa.EncodeBrc((int)BrcCondition.Zf, 3) };
        yield return new object[] { Isa.EncodeBrc((int)BrcCondition.NotZf, 4) };
        yield return new object[] { Isa.EncodeBrc((int)BrcCondition.Pf, 5) };
        yield return new object[] { Isa.EncodeBrc((int)BrcCondition.Nf, 6) };
        yield return new object[] { Isa.EncodeImmediate(Opcode.Ldi, 7, 255) };
        yield return new object[] { Isa.EncodeMov(3, 4) };
        yield return new object[] { Isa.EncodeSimple(Opcode.Hlt) };
        yield return new object[] { Isa.EncodeCfg((int)CfgMode.SafeMode, true) };
        yield return new object[] { Isa.EncodeCfg((int)CfgMode.ZeroReg, false) };
        yield return new object[] { Isa.EncodeIndirect(Opcode.Strx, 1, 2) };
        yield return new object[] { Isa.EncodeIndirect(Opcode.Lodx, 3, 4) };
    }

    [Theory]
    [MemberData(nameof(AllValidInstructions))]
    public void Disassemble_ThenAssemble_RoundTripsAll23Opcodes(ushort word)
    {
        string text = Disassembler.Disassemble(word);
        AssemblyResult reassembled = Assembler.Assemble(text, CpuVariant.Network);

        Assert.True(reassembled.Success, $"Falha ao remontar '{text}'");
        Assert.Equal(word, Assert.Single(reassembled.Words));
    }

    [Fact]
    public void Disassemble_UsesLabelDictionaryForJmpAndBrc()
    {
        Dictionary<int, string> labels = new() { [12] = "loop", [20] = "fim" };
        Assert.Equal("JMP loop", Disassembler.Disassemble(Isa.EncodeJmp(12), labels));
        Assert.Equal("BRC NZF, fim", Disassembler.Disassemble(Isa.EncodeBrc((int)BrcCondition.NotZf, 20), labels));
    }

    [Fact]
    public void Disassemble_HandlesUndefinedReservedAndDisassembleAll()
    {
        Assert.Equal("??? 0xFFFF", Disassembler.Disassemble((ushort)0xFFFF));
        Assert.Equal("BRC 0, 5 ; condicao reservada", Disassembler.Disassemble(Isa.EncodeBrc(0, 5)));
        Assert.Equal("BRC 7, 9 ; condicao reservada", Disassembler.Disassemble(Isa.EncodeBrc(7, 9)));
        Assert.Equal("CFG Reserved, 1", Disassembler.Disassemble(Isa.EncodeCfg(7, true)));

        ImmutableArray<string> all = Disassembler.DisassembleAll(new[]
        {
            Isa.EncodeImmediate(Opcode.Ldi, 1, 10),
            Isa.EncodeSimple(Opcode.Hlt)
        });
        Assert.Equal(new[] { "LDI R1, 10", "HLT" }, all);
    }

    [Fact]
    public void HexLoader_ExportAndParse_RoundTrip()
    {
        ushort[] program =
        {
            Isa.EncodeImmediate(Opcode.Ldi, 1, 127),
            Isa.EncodeImmediate(Opcode.Ldi, 2, 1),
            Isa.EncodeAlu(Opcode.Add, 1, 2, 3),
            Isa.EncodeSimple(Opcode.Hlt)
        };

        string hex = HexLoader.Export(program);
        Assert.Equal("897F\n8A01\n094C\n9800", hex);

        HexLoadResult loaded = HexLoader.Parse(hex);
        Assert.True(loaded.Success);
        Assert.Equal(program, loaded.Words);
    }

    [Fact]
    public void HexLoader_AcceptsCommentsBlankLinesAnd0xPrefix()
    {
        const string content = """
            ; cabeçalho
            0x897f

            8a01 ; LDI R2, 1
            9800
            """;

        HexLoadResult loaded = HexLoader.Parse(content);
        Assert.True(loaded.Success);
        Assert.Equal(new ushort[] { 0x897F, 0x8A01, 0x9800 }, loaded.Words);
    }

    [Fact]
    public void HexLoader_InvalidHexAndTooLongProgram_ReturnErrorsWithLine()
    {
        HexLoadResult bad = HexLoader.Parse("897F\nZZZZ\n0x12345");
        Assert.False(bad.Success);
        Assert.Equal(2, bad.Errors.Length);
        Assert.Equal(2, bad.Errors[0].Line);
        Assert.Equal(3, bad.Errors[1].Line);

        string over256 = string.Join("\n", System.Linq.Enumerable.Repeat("0000", 257));
        HexLoadResult tooBig = HexLoader.Parse(over256);
        Assert.False(tooBig.Success);
        Assert.Contains(tooBig.Errors, e => e.Line == 257);
    }
}
