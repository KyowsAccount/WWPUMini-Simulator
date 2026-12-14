using System.Linq;
using Wwpu.Core;
using Xunit;

namespace Wwpu.Tests;

public sealed class AssemblerTests
{
    [Fact]
    public void Assemble_All23Instructions_MatchIsaEncoding()
    {
        const string source = """
            NOP
            ADD R1, R2, R3
            SUB R4, R5, R6
            AND R0, R1, R2
            OR  R2, R3, R4
            XOR R5, R6, R7
            ADI R1, 10
            SUI R2, 20
            NAND R1, R2, R3
            NOR R2, R3, R4
            XNOR R3, R4, R5
            STR R1, [5]
            LOD R2, [127]
            IN  3, R1
            OUT 4, R2
            JMP 42
            BRC ZF, 99
            LDI R7, 255
            MOV R3, R4
            HLT
            CFG SafeMode
            STRX R1, [R2]
            LODX R3, [R4]
            """;

        AssemblyResult res = Assembler.Assemble(source, CpuVariant.Network);
        Assert.True(res.Success);
        Assert.Empty(res.Warnings);
        Assert.Equal(23, res.Words.Length);

        Assert.Equal(Isa.EncodeSimple(Opcode.Nop), res.Words[0]);
        Assert.Equal(Isa.EncodeAlu(Opcode.Add, 1, 2, 3), res.Words[1]);
        Assert.Equal(Isa.EncodeAlu(Opcode.Sub, 4, 5, 6), res.Words[2]);
        Assert.Equal(Isa.EncodeAlu(Opcode.And, 0, 1, 2), res.Words[3]);
        Assert.Equal(Isa.EncodeAlu(Opcode.Or, 2, 3, 4), res.Words[4]);
        Assert.Equal(Isa.EncodeAlu(Opcode.Xor, 5, 6, 7), res.Words[5]);
        Assert.Equal(Isa.EncodeImmediate(Opcode.Adi, 1, 10), res.Words[6]);
        Assert.Equal(Isa.EncodeImmediate(Opcode.Sui, 2, 20), res.Words[7]);
        Assert.Equal(Isa.EncodeAlu(Opcode.Nand, 1, 2, 3), res.Words[8]);
        Assert.Equal(Isa.EncodeAlu(Opcode.Nor, 2, 3, 4), res.Words[9]);
        Assert.Equal(Isa.EncodeAlu(Opcode.Xnor, 3, 4, 5), res.Words[10]);
        Assert.Equal(Isa.EncodeMemory(Opcode.Str, 1, 5), res.Words[11]);
        Assert.Equal(Isa.EncodeMemory(Opcode.Lod, 2, 127), res.Words[12]);
        Assert.Equal(Isa.EncodeIn(3, 1), res.Words[13]);
        Assert.Equal(Isa.EncodeOut(4, 2), res.Words[14]);
        Assert.Equal(Isa.EncodeJmp(42), res.Words[15]);
        Assert.Equal(Isa.EncodeBrc((int)BrcCondition.Zf, 99), res.Words[16]);
        Assert.Equal(Isa.EncodeImmediate(Opcode.Ldi, 7, 255), res.Words[17]);
        Assert.Equal(Isa.EncodeMov(3, 4), res.Words[18]);
        Assert.Equal(Isa.EncodeSimple(Opcode.Hlt), res.Words[19]);
        Assert.Equal(Isa.EncodeCfg(1 << (int)CfgMode.SafeMode), res.Words[20]);
        Assert.Equal(Isa.EncodeIndirect(Opcode.Strx, 1, 2), res.Words[21]);
        Assert.Equal(Isa.EncodeIndirect(Opcode.Lodx, 3, 4), res.Words[22]);
    }

    [Fact]
    public void Assemble_FixedIsaWords_IndependentOfEncoder_AndHexExportPreservesCpuState()
    {
        AssemblyResult fixedWords = Assembler.Assemble("NOP\nLDI R1, 0x2A\nHLT");
        Assert.True(fixedWords.Success);
        Assert.Equal(new ushort[] { 0x0000, 0x2A31, 0x0013 }, fixedWords.Words);

        // Cenário de exportação .hex após 1 passo: PC=1 e R1=42 permanecem intactos
        AssemblyResult program = Assembler.Assemble("LDI R1, 42\nHLT");
        Assert.True(program.Success);
        WwpuCpu cpu = new WwpuCpu();
        cpu.LoadProgram(program.Words);
        StepTrace step1 = cpu.Step();

        AssemblyResult exportRes = Assembler.Assemble("LDI R1, 42\nHLT", cpu.Options.Variant);
        Assert.True(exportRes.Success);
        string hex = HexLoader.Export(exportRes.Words);

        Assert.Equal("2A31\n0013", hex);
        Assert.True(step1.Executed);
        Assert.Equal(1, cpu.Pc);
        Assert.Equal(42, cpu.GetRegister(1));
        Assert.Equal(1, cpu.Cycles);
    }

    [Theory]
    [InlineData("PF", 1)]
    [InlineData("NF", 2)]
    [InlineData("ZF", 3)]
    [InlineData("NZF", 4)]
    [InlineData("NOF", 5)]
    [InlineData("OF", 6)]
    public void Assemble_BrcNames_UseAuthorSelectorCodes(string condText, int selector)
    {
        AssemblyResult res = Assembler.Assemble($"BRC {condText}, 12");
        Assert.True(res.Success);
        Assert.Equal(selector, Isa.Decode(res.Words[0]).Cond);
    }

    [Theory]
    [InlineData("OF", BrcCondition.Of)]
    [InlineData("NOF", BrcCondition.NotOf)]
    [InlineData("!OF", BrcCondition.NotOf)]
    [InlineData("ZF", BrcCondition.Zf)]
    [InlineData("NZF", BrcCondition.NotZf)]
    [InlineData("!ZF", BrcCondition.NotZf)]
    [InlineData("PF", BrcCondition.Pf)]
    [InlineData("NF", BrcCondition.Nf)]
    public void Assemble_BrcConditions_AllAliasesSupported(string condText, BrcCondition expected)
    {
        AssemblyResult res = Assembler.Assemble($"BRC {condText}, 12");
        Assert.True(res.Success);
        Assert.Equal(Isa.EncodeBrc((int)expected, 12), Assert.Single(res.Words));
    }

    [Theory]
    [InlineData("ZeroReg", 0x01)]
    [InlineData("FlagsLock", 0x02)]
    [InlineData("Debug", 0x04)]
    [InlineData("RomMode", 0x08)]
    [InlineData("IgnoreJMPs", 0x10)]
    [InlineData("RCWCRAM", 0x20)]
    [InlineData("SafeMode", 0x40)]
    [InlineData("Bit7", 0x80)]
    [InlineData("6", 6)]
    [InlineData("0x41", 0x41)]
    [InlineData("0", 0)]
    public void Assemble_CfgImmediate_NamedAndNumeric(string valueText, int expected)
    {
        AssemblyResult res = Assembler.Assemble($"cfg {valueText}");
        Assert.True(res.Success);
        Assert.Equal(Isa.EncodeCfg(expected), Assert.Single(res.Words));
    }

    [Fact]
    public void Assemble_CaseInsensitive_Comments_Defines_And_Labels()
    {
        const string source = """
            ; Programa de teste com .define e rótulos
            .define PORTA_SAIDA 4
            .define VALOR_HEX 0x1A
            .define MASCARA 0b1010_0101

            inicio: ldi r1, VALOR_HEX ; comentário no fim
                ldi r2, MASCARA
                jmp fim
            meio:
                nop
            fim: out PORTA_SAIDA, r1
                hlt
            """;

        AssemblyResult res = Assembler.Assemble(source.Replace("\r\n", "\n"));
        Assert.True(res.Success);
        Assert.Equal(6, res.Words.Length);
        Assert.Equal(0, res.Labels["INICIO"]);
        Assert.Equal(3, res.Labels["meio"]);
        Assert.Equal(4, res.Labels["FIM"]);
        Assert.Equal(0x1A, res.Defines["valor_hex"]);
        Assert.Equal(0b1010_0101, res.Defines["MASCARA"]);
        Assert.Equal(Isa.EncodeJmp(4), res.Words[2]);
        Assert.Equal(Isa.EncodeOut(4, 1), res.Words[4]);
    }

    [Fact]
    public void Assemble_StrxLodx_ShortFormAndNonNetworkWarning()
    {
        const string source = "STRX R1\nLODX R2";
        AssemblyResult warn = Assembler.Assemble(source, CpuVariant.Normal);
        Assert.True(warn.Success);
        Assert.Equal(2, warn.Warnings.Length);
        Assert.Equal(1, warn.Warnings[0].Line);
        Assert.Equal(2, warn.Warnings[1].Line);
        Assert.Equal(Isa.EncodeIndirect(Opcode.Strx, 1, 0), warn.Words[0]);
        Assert.Equal(Isa.EncodeIndirect(Opcode.Lodx, 2, 0), warn.Words[1]);

        AssemblyResult net = Assembler.Assemble(source, CpuVariant.Network);
        Assert.True(net.Success);
        Assert.Empty(net.Warnings);
    }

    [Fact]
    public void Assemble_AddressToLineAndLineToAddressMapping()
    {
        const string source = """
            ; linha 1 comentário
            .define X 7

            start:
                LDI R1, X ; linha 5 -> addr 0
                loop: ADI R1, 1 ; linha 6 -> addr 1
                HLT ; linha 7 -> addr 2
            """;

        AssemblyResult res = Assembler.Assemble(source);
        Assert.True(res.Success);
        Assert.Equal(new[] { 5, 6, 7 }, res.AddressToLine.ToArray());
        Assert.Equal(0, res.LineToAddress[5]);
        Assert.Equal(1, res.LineToAddress[6]);
        Assert.Equal(2, res.LineToAddress[7]);
    }

    // Sintaxe na ordem dos campos da instrução (autor, 12/12/2026): porta/flag primeiro, depois o registrador ou o alvo.
    [Theory]
    [InlineData("OUT 1 7")]
    [InlineData("OUT 1, R7")]
    [InlineData("OUT 1, 7")]
    [InlineData("out 1 r7")]
    public void Assemble_Out_PortFirstThenRegisterB(string source)
    {
        AssemblyResult res = Assembler.Assemble(source);
        Assert.True(res.Success);
        Assert.Equal(Isa.EncodeOut(1, 7), res.Words[0]);
    }

    [Theory]
    [InlineData("IN 2, R5")]
    [InlineData("IN 2 5")]
    [InlineData("in 2 r5")]
    public void Assemble_In_PortFirstThenWriteRegister(string source)
    {
        AssemblyResult res = Assembler.Assemble(source);
        Assert.True(res.Success);
        Assert.Equal(Isa.EncodeIn(2, 5), res.Words[0]);
    }

    [Theory]
    [InlineData("BRC 3 127", 3)]
    [InlineData("BRC 3, 127", 3)]
    [InlineData("BRC ZF, 127", 3)]
    [InlineData("BRC PF 127", 1)]
    [InlineData("BRC 2 127", 2)]
    [InlineData("BRC !ZF 127", 4)]
    [InlineData("BRC NOF 127", 5)]
    [InlineData("BRC 6 127", 6)]
    public void Assemble_Brc_AcceptsFlagNumberOrNameWithCommaOrSpace(string source, int selector)
    {
        AssemblyResult res = Assembler.Assemble(source);
        Assert.True(res.Success);
        Assert.Equal(Isa.EncodeBrc(selector, 127), res.Words[0]);
    }

    [Theory]
    [InlineData("BRC 0, 1")]
    [InlineData("BRC 7, 1")]
    [InlineData("BRC 9, 1")]
    public void Assemble_Brc_RejectsFlagOutsideOneToSix(string source)
    {
        Assert.False(Assembler.Assemble(source).Success);
    }

    [Theory]
    [InlineData("OUT R7, 1", "OUT")]
    [InlineData("IN R5, 2", "IN")]
    public void Assemble_OldOperandOrder_GetsHintAboutPortFirst(string source, string mnemonic)
    {
        AssemblyResult res = Assembler.Assemble(source);
        Assert.False(res.Success);
        Assert.Contains(res.Errors, e => e.Line == 1 && e.Message.Contains($"{mnemonic} espera a porta primeiro"));
    }

    [Fact]
    public void Assemble_SpaceSeparatedOperands_WorkForEveryOperandShape()
    {
        AssemblyResult res = Assembler.Assemble(
            "ADD r1 r2 r3\nLDI R1 0x7F\nSTR R1 [5]\nLOD R2 [ 127 ]\nMOV R3 R4\nCFG SafeMode\nADI R1 10\nJMP 9");
        Assert.True(res.Success);
        Assert.Equal(
            new[]
            {
                Isa.EncodeAlu(Opcode.Add, 1, 2, 3), Isa.EncodeImmediate(Opcode.Ldi, 1, 0x7F),
                Isa.EncodeMemory(Opcode.Str, 1, 5), Isa.EncodeMemory(Opcode.Lod, 2, 127),
                Isa.EncodeMov(3, 4), Isa.EncodeCfg(1 << (int)CfgMode.SafeMode),
                Isa.EncodeImmediate(Opcode.Adi, 1, 10), Isa.EncodeJmp(9)
            },
            res.Words.ToArray());
    }

    [Theory]
    [InlineData("ADD R1,,R2, R3")]
    [InlineData("JMP 5,")]
    [InlineData("ADD ,R1, R2, R3")]
    public void Assemble_EmptyOperandOrStrayComma_IsAnError(string source)
    {
        Assert.False(Assembler.Assemble(source).Success);
    }

    // Coluna (1-based) do trecho com problema, para o editor apontar o lugar exato.
    [Theory]
    [InlineData("    FOO R1", 5)]
    [InlineData("loop: FOO R1", 7)]
    [InlineData("ADD R1, R2, R9", 13)]
    [InlineData("LDI R1, 256", 9)]
    [InlineData("JMP nowhere", 5)]
    [InlineData("BRC XYZ, 0", 5)]
    [InlineData("OUT 1, R9", 8)]
    [InlineData("ADD R1, R2", 1)]
    public void Assemble_ErrorsCarryTheColumnOfTheOffendingText(string source, int column)
    {
        AssemblyResult res = Assembler.Assemble(source);
        Assert.False(res.Success);
        Assert.Equal(column, res.Errors[0].Column);
    }

    [Fact]
    public void Assemble_UnknownMnemonic_SuggestsTheClosestOne()
    {
        AssemblyDiagnostic error = Assert.Single(Assembler.Assemble("ADDD R1, R2, R3").Errors);
        Assert.Contains("Quis dizer 'ADD'?", error.Message);
    }

    [Fact]
    public void Assemble_UndefinedLabel_SuggestsDefinedLabelsAndDefines()
    {
        AssemblyResult res = Assembler.Assemble("inicio:\n    JMP inicioo\n.define LIMITE 5\n    LDI R1, LIMTE");
        Assert.Contains(res.Errors, e => e.Line == 2 && e.Message.Contains("Quis dizer 'inicio'?"));
        Assert.Contains(res.Errors, e => e.Line == 4 && e.Message.Contains("Quis dizer 'LIMITE'?"));
    }

    [Fact]
    public void Assemble_UnknownFlagAndCfgMode_SuggestNames()
    {
        AssemblyResult res = Assembler.Assemble("BRC ZFF, 0\nCFG SafeMod");
        Assert.Contains(res.Errors, e => e.Line == 1 && e.Message.Contains("Quis dizer 'ZF'?"));
        Assert.Contains(res.Errors, e => e.Line == 2 && e.Message.Contains("Quis dizer 'SafeMode'?"));
    }

    [Fact]
    public void Assemble_NothingCloseEnough_AddsNoSuggestion()
    {
        AssemblyDiagnostic error = Assert.Single(Assembler.Assemble("XYZZY R1").Errors);
        Assert.DoesNotContain("Quis dizer", error.Message);
    }

    [Theory]
    [InlineData("FOO R1, R2", 1)]
    [InlineData("ADD R1, R2", 1)]
    [InlineData("ADD R1, R2, R8", 1)]
    [InlineData("LDI R1, 256", 1)]
    [InlineData("STR R1, [128]", 1)]
    [InlineData("STR R1, 5", 1)]
    [InlineData("IN 0, R1", 1)]
    [InlineData("IN 6, R1", 1)]
    [InlineData("OUT 7, R1", 1)]
    [InlineData("BRC XYZ, 0", 1)]
    [InlineData("CFG InvalidMode", 1)]
    [InlineData("CFG SafeMode, 2", 1)]
    [InlineData("CFG 256", 1)]
    [InlineData("JMP indefinido", 1)]
    [InlineData("NOP\nl1:\nl1: HLT", 3)]
    [InlineData(".define A 1\n.define A 2", 2)]
    [InlineData(".define R1 5", 1)]
    [InlineData("ADD R1, , R2", 1)]
    public void Assemble_ErrorsIncludeExactLineNumber(string source, int expectedLine)
    {
        AssemblyResult res = Assembler.Assemble(source);
        Assert.False(res.Success);
        Assert.Contains(res.Errors, e => e.Line == expectedLine && e.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void Assemble_MoreThan65536Words_ReturnsErrorAtLine65537()
    {
        string source = string.Join("\n", Enumerable.Repeat("NOP", 65537));
        AssemblyResult res = Assembler.Assemble(source);
        Assert.False(res.Success);
        Assert.Contains(res.Errors, e => e.Line == 65537 && e.Message.Contains("65.536"));
    }

    [Fact]
    public void Assemble_257Words_NoLongerErrors_AndAddsNoPageWithoutJumps()
    {
        AssemblyResult res = Assembler.Assemble(string.Join("\n", Enumerable.Repeat("NOP", 257)));
        Assert.True(res.Success);
        Assert.Equal(257, res.Words.Length);
    }

    [Fact]
    public void AssembleAndRun_A7Case15Program()
    {
        const string source = """
            LDI R1, 127
            LDI R2, 1
            ADD R1, R2, R3
            HLT
            """;

        AssemblyResult res = Assembler.Assemble(source);
        Assert.True(res.Success);

        WwpuCpu cpu = new WwpuCpu();
        cpu.LoadProgram(res.Words);
        T.RunToHalt(cpu);

        Assert.True(cpu.Halted);
        Assert.Equal(128, cpu.GetRegister(3));
        Assert.False(cpu.Flags.Of);
        Assert.True(cpu.Flags.Pf);
        Assert.False(cpu.Flags.Zf);
    }

    [Fact]
    public void AssembleAndRun_LoopWithLabelAndBrcNzf_SumsOneToFive()
    {
        const string source = """
                LDI R1, 5       ; contador
                LDI R2, 0       ; acumulador
            loop:
                ADD R2, R1, R2  ; R2 += R1
                SUI R1, 1       ; R1 -= 1 (atualiza ZF)
                BRC NZF, loop
                HLT
            """;

        AssemblyResult res = Assembler.Assemble(source);
        Assert.True(res.Success);

        WwpuCpu cpu = new WwpuCpu();
        cpu.LoadProgram(res.Words);
        T.RunToHalt(cpu);

        Assert.True(cpu.Halted);
        Assert.Equal(15, cpu.GetRegister(2));
        Assert.Equal(0, cpu.GetRegister(1));
    }
}
