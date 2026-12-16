using System.Collections.Generic;
using System.Linq;
using Wwpu.Core;
using Xunit;

namespace Wwpu.Tests;

/// <summary>Programas com mais de 256 palavras: o montador põe PAGE antes de cada JMP/BRC e tudo continua funcionando.</summary>
public sealed class LongProgramTests
{
    private static string Fillers(int count) => string.Join("\n", Enumerable.Repeat("    NOP", count));

    private static WwpuCpu Run(AssemblyResult result, SimulatorOptions? options = null, int maxSteps = 200_000)
    {
        Assert.True(result.Success, string.Join("; ", result.Errors.Select(e => $"L{e.Line}: {e.Message}")));
        WwpuCpu cpu = new WwpuCpu(options);
        cpu.LoadProgram(result.Words);
        return T.RunToHalt(cpu, maxSteps);
    }

    [Fact]
    public void JumpOverALongBlock_AssemblesWithPage_AndLandsOnTheLabel()
    {
        string source = $"    LDI R1, 1\n    JMP fim\n{Fillers(400)}\nfim:\n    LDI R2, 9\n    HLT";
        AssemblyResult result = Assembler.Assemble(source);
        Assert.True(result.Success);
        Assert.Equal(1 + 2 + 400 + 2, result.Words.Length); // o JMP ganhou um PAGE antes
        Assert.Equal(Opcode.Page, Isa.Decode(result.Words[1]).Opcode);
        Assert.Equal(Opcode.Jmp, Isa.Decode(result.Words[2]).Opcode);
        WwpuCpu cpu = Run(result);
        Assert.Equal((1, 9), (cpu.GetRegister(1), cpu.GetRegister(2)));
        Assert.Equal(404, cpu.Pc); // HLT fica no último endereço: 1 + 2 + 400 + 1
    }

    [Fact]
    public void NumericJumpTargets_StayTheInstructionNumber_WhenPageWordsShiftTheAddresses()
    {
        // instrução 0: LDI, 1: JMP 303 (a instrução OUT), 2..301: NOPs, 302: LDI R1, 7 (pulada), 303: OUT, 304: HLT
        string jmp = $"    LDI R1, 1\n    JMP 303\n{Fillers(300)}\n    LDI R1, 7\n    OUT 1, R1\n    HLT";
        WwpuCpu a = Run(Assembler.Assemble(jmp));
        Assert.Equal(1, a.GetRegister(1));                       // o JMP pulou o LDI R1, 7

        string brc = $"    LDI R1, 1\n    SUB R1, R1, R2\n    BRC ZF, 304\n{Fillers(300)}\n    LDI R1, 7\n    OUT 1, R1\n    HLT";
        WwpuCpu b = Run(Assembler.Assemble(brc));
        Assert.Equal(1, b.GetRegister(1));                       // ZF ligado: o BRC pulou o LDI R1, 7

        string defined = $".define ALVO 303\n    LDI R1, 1\n    JMP ALVO\n{Fillers(300)}\n    LDI R1, 7\n    OUT 1, R1\n    HLT";
        Assert.Equal(1, Run(Assembler.Assemble(defined)).GetRegister(1));
    }

    [Fact]
    public void NumericJumpTarget_BeyondTheProgram_IsRefusedInAPagedProgram()
    {
        AssemblyResult result = Assembler.Assemble($"    JMP 9999\n{Fillers(300)}\n    HLT");
        Assert.False(result.Success);
        Assert.Contains(result.Errors, e => e.Message.Contains("rótulo", System.StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void LoopsAndBranchesAcrossPages_ComputeTheSameAsAShortProgram()
    {
        // conta de 1 a 10 com um BRC que volta e um bloco longo no meio do laço (o corpo passa de 256 palavras)
        string source = $"""
            LDI R1, 0
            LDI R2, 10
        laco:
            ADI R1, 1
            JMP corpo
        volta:
            SUI R2, 1
            BRC NZF, laco
            HLT
        corpo:
        {Fillers(300)}
            JMP volta
        """;
        WwpuCpu cpu = Run(Assembler.Assemble(source));
        Assert.Equal(10, cpu.GetRegister(1));
        Assert.Equal(0, cpu.GetRegister(2));
    }

    [Fact]
    public void ProgramsUpTo256Words_AreAssembledExactlyAsBefore_WithoutPage()
    {
        string source = "    LDI R1, 3\nloop:\n    SUI R1, 1\n    BRC NZF, loop\n    HLT";
        AssemblyResult result = Assembler.Assemble(source);
        Assert.Equal(new[] { T.Ldi(1, 3), T.Sui(1, 1), T.Brc(BrcCondition.NotZf, 1), T.Hlt() }, result.Words.ToArray());
    }

    [Fact]
    public void PageAndBank_AreWordsOfTheirOwn_AndLinesMapToTheFirstWord()
    {
        string source = $"    PAGE 2\n    BANK 3\n    JMP fim\n{Fillers(300)}\nfim:\n    HLT";
        AssemblyResult result = Assembler.Assemble(source);
        Assert.True(result.Success);
        Assert.Equal(Isa.EncodePage(2), result.Words[0]);
        Assert.Equal(Isa.EncodeBank(3), result.Words[1]);
        // o JMP (linha 3) é o único salto: tem PAGE automático e as duas palavras apontam para a linha 3
        Assert.Equal(3, result.AddressToLine[2]);
        Assert.Equal(3, result.AddressToLine[3]);
        Assert.Equal(2, result.LineToAddress[3]);
        Assert.Equal(Opcode.Jmp, Isa.Decode(result.Words[3]).Opcode);
    }

    [Fact]
    public void LabelsHold16BitAddresses_InPagedPrograms()
    {
        string source = $"    JMP fim\n{Fillers(600)}\nfim:\n    HLT";
        AssemblyResult result = Assembler.Assemble(source);
        Assert.Equal(2 + 600, result.Labels["fim"]);
        Assert.Equal(602 >> 8, Isa.Decode(result.Words[0]).Imm8); // PAGE 2
        Assert.Equal(602 & 0xFF, Isa.Decode(result.Words[1]).Imm8);
    }

    [Fact]
    public void DisassemblingALongProgram_AndReassembling_GivesTheSameWords()
    {
        // O .hex de um programa grande mostra "PAGE n" seguido de "JMP baixo": ao remontar, o PAGE escrito à mão vale
        // e o montador não põe outro por cima.
        string source = $"""
            LDI R1, 1
            JMP a
        {Fillers(260)}
        a:
            ADI R1, 1
            BRC NZF, b
            HLT
        {Fillers(100)}
        b:
            LDI R3, 7
            HLT
        """;
        AssemblyResult original = Assembler.Assemble(source);
        Assert.True(original.Success);
        string text = string.Join("\n", Disassembler.DisassembleAll(original.Words.ToArray()));
        AssemblyResult again = Assembler.Assemble(text);
        Assert.True(again.Success, string.Join("; ", again.Errors.Select(e => $"L{e.Line}: {e.Message}")));
        Assert.Equal(original.Words.ToArray(), again.Words.ToArray());
    }

    [Fact]
    public void ManualPage_ThenALabelOnAnotherPage_IsAnError()
    {
        string source = $"    PAGE 0\n    JMP fim\n{Fillers(400)}\nfim:\n    HLT";
        AssemblyResult result = Assembler.Assemble(source);
        Assert.False(result.Success);
        Assert.Contains(result.Errors, e => e.Line == 2 && e.Message.Contains("página"));
    }

    [Fact]
    public void ProgramOf65536Words_Fits_AndTheNextWordDoesNot()
    {
        Assert.True(Assembler.Assemble(Fillers(65536)).Success);
        AssemblyResult tooBig = Assembler.Assemble(Fillers(65537));
        Assert.False(tooBig.Success);
        // com PAGE antes de cada salto o tamanho cresce: 65.535 NOPs + 1 JMP = 65.537 palavras
        AssemblyResult withJump = Assembler.Assemble($"    JMP x\n{Fillers(65534)}\nx:\n    HLT");
        Assert.False(withJump.Success);
        Assert.Contains(withJump.Errors, e => e.Message.Contains("PAGE"));
    }

    [Theory]
    [InlineData(128, 127, true)]
    [InlineData(128, 128, false)]   // como antes: a RAM padrão só tem 0..127
    [InlineData(256, 255, true)]
    [InlineData(1024, 255, true)]
    [InlineData(1024, 256, false)]  // o campo direto tem 8 bits: acima disso é BANK
    public void DirectRamAddress_RangeFollowsTheRamSizeUpTo255(int ramSize, int address, bool ok)
    {
        AssemblyResult result = Assembler.Assemble($"    STR R1, [{address}]", ramSize: ramSize);
        Assert.Equal(ok, result.Success);
    }

    [Fact]
    public void PageAndBank_RejectValuesAbove255()
    {
        Assert.False(Assembler.Assemble("    PAGE 256").Success);
        Assert.False(Assembler.Assemble("    BANK 300").Success);
        Assert.True(Assembler.Assemble("    PAGE 255\n    BANK 0").Success);
    }

    [Fact]
    public void HostBreakpointsAndLines_WorkBeyondAddress255()
    {
        SimulatorHost host = new SimulatorHost(CpuVariant.Normal);
        AssemblyResult result = host.AssembleAndLoad($"    JMP fim\n{Fillers(300)}\nfim:\n    LDI R1, 5\n    HLT");
        Assert.True(result.Success);
        int target = result.Labels["fim"];
        Assert.True(target > 255);
        host.ToggleBreakpoint(target);
        BatchResult batch = host.RunBatch(10_000, stopOnBreakpoint: true, stopOnDebugMode: false);
        Assert.Equal((StopReason.Breakpoint, target), (batch.Reason, host.Cpu.Pc));
        Assert.Equal(303, host.GetSourceLine(target)); // linha 1: JMP; 2..301: NOP; 302: fim:; 303: LDI R1, 5
        host.RunBatch(10, true, false);
        Assert.Equal(5, host.Cpu.GetRegister(1));
    }
}
