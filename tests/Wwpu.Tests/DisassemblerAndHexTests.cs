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
        yield return new object[] { Isa.EncodeCfg(1 << (int)CfgMode.SafeMode) };
        yield return new object[] { Isa.EncodeCfg(0) };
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
        Assert.Equal("CFG Bit7", Disassembler.Disassemble(Isa.EncodeCfg(0x80)));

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
        Assert.Equal("7F31\n0151\n1A21\n0013", hex);

        HexLoadResult loaded = HexLoader.Parse(hex);
        Assert.True(loaded.Success);
        Assert.Equal(program, loaded.Words);
    }

    [Fact]
    public void HexLoader_AcceptsCommentsBlankLinesAnd0xPrefix()
    {
        const string content = """
            ; cabeçalho
            0x7f31

            0151 ; LDI R2, 1
            0013
            """;

        HexLoadResult loaded = HexLoader.Parse(content);
        Assert.True(loaded.Success);
        Assert.Equal(new ushort[] { 0x7F31, 0x0151, 0x0013 }, loaded.Words);
    }

    [Fact]
    public void HexLoader_InvalidHexAndTooLongProgram_ReturnErrorsWithLine()
    {
        HexLoadResult bad = HexLoader.Parse("897F\nZZZZ\n0x12345");
        Assert.False(bad.Success);
        Assert.Equal(2, bad.Errors.Length);
        Assert.Equal(2, bad.Errors[0].Line);
        Assert.Equal(3, bad.Errors[1].Line);

        string over64k = string.Join("\n", System.Linq.Enumerable.Repeat("0000", 65537));
        HexLoadResult tooBig = HexLoader.Parse(over64k);
        Assert.False(tooBig.Success);
        Assert.Contains(tooBig.Errors, e => e.Line == 65537);
    }

    [Fact]
    public void RamDirectAddress_IsShownMaskedToTheRamSize_SoAHexWithBit15SetStillReassembles()
    {
        ushort word = Isa.EncodeMemory(Opcode.Lod, 1, 200);          // o bit 15 do campo está ligado
        Assert.Equal("LOD R1, [200]", Disassembler.Disassemble(word));                  // sem tamanho de RAM: o campo inteiro
        Assert.Equal("LOD R1, [72]", Disassembler.Disassemble(word, null, 128));        // RAM de 128 bytes: o bit 15 não existe
        Assert.Equal("LOD R1, [200]", Disassembler.Disassemble(word, null, 256));
        Assert.Equal("LOD R1, [200]", Disassembler.Disassemble(word, null, 1024));      // com bancos o campo é todo do banco

        string hex = $"{word:X4}\n{Isa.EncodeSimple(Opcode.Hlt):X4}\n";
        SimulatorHost host = new SimulatorHost(CpuVariant.Normal);
        host.LoadHex(hex, out string text128);
        Assert.StartsWith("LOD R1, [72]", text128);
        Assert.True(Assembler.Assemble(text128, CpuVariant.Normal, 128).Success);        // antes dava erro: endereço acima de 127

        host.SetRamSize(256);
        host.LoadHex(hex, out string text256);
        Assert.StartsWith("LOD R1, [200]", text256);
        Assert.True(Assembler.Assemble(text256, CpuVariant.Normal, 256).Success);
    }
}
