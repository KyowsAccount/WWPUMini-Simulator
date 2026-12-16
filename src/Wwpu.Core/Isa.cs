using System;
using System.Collections.Generic;

namespace Wwpu.Core;

/// <summary>Opcodes de 5 bits da WWPU Mini (SPEC §2). STRX/LODX existem só na variante Network.</summary>
public enum Opcode : byte
{
    Nop = 0,
    Add = 1,
    Sub = 2,
    And = 3,
    Or = 4,
    Xor = 5,
    Adi = 6,
    Sui = 7,
    Nand = 8,
    Nor = 9,
    Xnor = 10,
    Str = 11,
    Lod = 12,
    In = 13,
    Out = 14,
    Jmp = 15,
    Brc = 16,
    Ldi = 17,
    Mov = 18,
    Hlt = 19,
    Cfg = 20,
    Strx = 21,
    Lodx = 22,
    /// <summary>Extensão do simulador (decisão do autor, 14/12/2026): byte alto dos alvos de JMP/BRC (memória de programa sem limite).</summary>
    Page = 23,
    /// <summary>Extensão do simulador (decisão do autor, 14/12/2026): banco de 256 bytes da RAM (RAM com mais de 256 bytes).</summary>
    Bank = 24
}

/// <summary>Formato de campos da palavra de instrução (SPEC §5).</summary>
public enum InstructionFormat
{
    /// <summary>NOP/HLT: sem operandos.</summary>
    None,
    /// <summary>ALU de 3 registradores: A, B, D.</summary>
    Alu3,
    /// <summary>ADI/SUI/LDI: A e imm8.</summary>
    RegImm,
    /// <summary>STR/LOD: A e endereço de 8 bits (a RAM padrão de 128 bytes ignora o bit 15).</summary>
    RamDirect,
    /// <summary>IN: porta [7:5] e destino D [13:11].</summary>
    In,
    /// <summary>OUT: porta [7:5] e Rb [10:8].</summary>
    Out,
    /// <summary>MOV: A e D.</summary>
    Mov,
    /// <summary>JMP: alvo de 8 bits.</summary>
    Jmp,
    /// <summary>BRC: condição de 3 bits e alvo de 8 bits.</summary>
    Brc,
    /// <summary>CFG: modo de 3 bits e estado de 1 bit.</summary>
    Cfg,
    /// <summary>STRX/LODX: A e B.</summary>
    Indirect,
    /// <summary>PAGE/BANK: imediato de 8 bits em [15:8].</summary>
    Imm8,
    /// <summary>Opcode não definido (executa como NOP com aviso).</summary>
    Undefined
}

/// <summary>Seletores de condição do BRC definidos pelo autor: 1=PF 2=NF 3=ZF 4=!ZF 5=!OF 6=OF; 0 e 7 nunca desviam.</summary>
public enum BrcCondition : byte
{
    Pf = 1,
    Nf = 2,
    Zf = 3,
    NotZf = 4,
    NotOf = 5,
    Of = 6
}

/// <summary>
/// Instrução decodificada. Todos os campos são extraídos da palavra independentemente do formato;
/// <see cref="Format"/> indica quais são significativos.
/// </summary>
public sealed record DecodedInstruction(
    ushort Word,
    byte OpcodeValue,
    InstructionFormat Format,
    byte A,
    byte B,
    byte D,
    byte Imm8,
    byte Addr7,
    byte Port,
    byte Cond,
    byte Target)
{
    /// <summary>Opcode (valores fora do enum quando <see cref="IsDefined"/> é falso).</summary>
    public Opcode Opcode => (Opcode)OpcodeValue;

    /// <summary>Verdadeiro quando o opcode está no conjunto 00000..10110.</summary>
    public bool IsDefined => Isa.IsDefinedOpcode(OpcodeValue);

    /// <summary>Mnemônico em maiúsculas, ou "???" para opcode indefinido.</summary>
    public string Mnemonic => IsDefined ? Opcode.ToString().ToUpperInvariant() : "???";
}

/// <summary>Papel de um campo da palavra de 16 bits (a UI só mapeia o tipo para uma cor).</summary>
public enum FieldKind
{
    Opcode,
    RegA,
    RegB,
    RegD,
    Port,
    Flag,
    Mode,
    State,
    Immediate,
    Target,
    RamAddress,
    Unused
}

/// <summary>Trecho contíguo [Hi:Lo] da palavra de instrução.</summary>
public readonly record struct FieldSpan(string Name, int Hi, int Lo, FieldKind Kind);

/// <summary>
/// Codificação de instruções (layout definido pelo autor em 12/12/2026, bit 0 = LSB):
/// opcode [4:0]; A / porta / flag / modo [7:5]; B [10:8]; registrador de escrita D [13:11];
/// imediato, alvo do PC ou endereço da RAM [15:8] (a RAM tem 128 endereços: 7 bits, [14:8]).
/// Cada instrução lê só os campos que usa; os demais bits são ignorados e gravados como 0.
/// TODA a codificação fica aqui: para trocar o layout basta alterar este arquivo.
/// </summary>
public static class Isa
{
    public const int OpcodeMask = 0x1F;
    public const int FieldAShift = 5;
    public const int FieldBShift = 8;
    public const int FieldDShift = 11;
    /// <summary>Imediato de 8 bits, alvo do PC e endereço da RAM começam aqui (e se sobrepõem a B e D).</summary>
    public const int HighByteShift = 8;

    /// <summary>Maior opcode definido (BANK = 11000).</summary>
    public const byte MaxDefinedOpcode = (byte)Opcode.Bank;

    public static bool IsDefinedOpcode(byte value) => value <= MaxDefinedOpcode;

    /// <summary>Verdadeiro para as 10 instruções ALU (ADD..XNOR, incluindo ADI e SUI).</summary>
    public static bool IsAlu(Opcode op) => op >= Opcode.Add && op <= Opcode.Xnor;

    public static InstructionFormat GetFormat(byte opcodeValue)
    {
        if (!IsDefinedOpcode(opcodeValue))
        {
            return InstructionFormat.Undefined;
        }

        Opcode op = (Opcode)opcodeValue;
        return op switch
        {
            Opcode.Nop or Opcode.Hlt => InstructionFormat.None,
            Opcode.Adi or Opcode.Sui or Opcode.Ldi => InstructionFormat.RegImm,
            Opcode.Str or Opcode.Lod => InstructionFormat.RamDirect,
            Opcode.In => InstructionFormat.In,
            Opcode.Out => InstructionFormat.Out,
            Opcode.Mov => InstructionFormat.Mov,
            Opcode.Jmp => InstructionFormat.Jmp,
            Opcode.Brc => InstructionFormat.Brc,
            Opcode.Cfg => InstructionFormat.Cfg,
            Opcode.Strx or Opcode.Lodx => InstructionFormat.Indirect,
            Opcode.Page or Opcode.Bank => InstructionFormat.Imm8,
            _ => InstructionFormat.Alu3
        };
    }

    public static DecodedInstruction Decode(ushort word)
    {
        byte opcodeValue = (byte)(word & OpcodeMask);
        byte a = (byte)((word >> FieldAShift) & 0x7);
        return new DecodedInstruction(
            Word: word,
            OpcodeValue: opcodeValue,
            Format: GetFormat(opcodeValue),
            A: a,
            B: (byte)((word >> FieldBShift) & 0x7),
            D: (byte)((word >> FieldDShift) & 0x7),
            Imm8: (byte)(word >> HighByteShift),
            Addr7: (byte)((word >> HighByteShift) & 0x7F),
            Port: a,
            Cond: a,
            Target: (byte)(word >> HighByteShift));
    }

    /// <summary>ADD, SUB, AND, OR, XOR, NAND, NOR, XNOR: op[4:0] A[7:5] B[10:8] D[13:11].</summary>
    public static ushort EncodeAlu(Opcode op, int a, int b, int d)
    {
        if (!IsAlu(op) || op == Opcode.Adi || op == Opcode.Sui)
        {
            throw new ArgumentException("Opcode não é ALU de 3 registradores.", nameof(op));
        }

        return Pack(op, Reg(a), (Reg(b) << FieldBShift) | (Reg(d) << FieldDShift));
    }

    /// <summary>ADI, SUI, LDI: op[4:0] A[7:5] imm8[15:8].</summary>
    public static ushort EncodeImmediate(Opcode op, int a, int imm)
    {
        if (op != Opcode.Adi && op != Opcode.Sui && op != Opcode.Ldi)
        {
            throw new ArgumentException("Opcode não usa imediato de 8 bits.", nameof(op));
        }

        return Pack(op, Reg(a), Range(imm, 0, 255, nameof(imm)) << HighByteShift);
    }

    /// <summary>STR, LOD: op[4:0] A[7:5] endereço[15:8] (8 bits; a RAM padrão de 128 bytes ignora o bit 15).</summary>
    public static ushort EncodeMemory(Opcode op, int a, int address)
    {
        if (op != Opcode.Str && op != Opcode.Lod)
        {
            throw new ArgumentException("Opcode não é STR/LOD.", nameof(op));
        }

        return Pack(op, Reg(a), Range(address, 0, 255, nameof(address)) << HighByteShift);
    }

    /// <summary>IN: op[4:0] porta[7:5] D[13:11].</summary>
    public static ushort EncodeIn(int port, int d) =>
        Pack(Opcode.In, Range(port, 0, 7, nameof(port)), Reg(d) << FieldDShift);

    /// <summary>OUT: op[4:0] porta[7:5] B[10:8].</summary>
    public static ushort EncodeOut(int port, int b) =>
        Pack(Opcode.Out, Range(port, 0, 7, nameof(port)), Reg(b) << FieldBShift);

    /// <summary>MOV: op[4:0] A[7:5] D[13:11].</summary>
    public static ushort EncodeMov(int a, int d) =>
        Pack(Opcode.Mov, Reg(a), Reg(d) << FieldDShift);

    /// <summary>JMP: op[4:0] alvo[15:8].</summary>
    public static ushort EncodeJmp(int target) =>
        Pack(Opcode.Jmp, 0, Range(target, 0, 255, nameof(target)) << HighByteShift);

    /// <summary>BRC: op[4:0] flag[7:5] alvo[15:8].</summary>
    public static ushort EncodeBrc(int cond, int target) =>
        Pack(Opcode.Brc, Range(cond, 0, 7, nameof(cond)), Range(target, 0, 255, nameof(target)) << HighByteShift);

    /// <summary>CFG: op[4:0] imediato[15:8]. Cada bit do imediato liga (1) ou desliga (0) um modo; o CFG inteiro é substituído.</summary>
    public static ushort EncodeCfg(int value) =>
        Pack(Opcode.Cfg, 0, Range(value, 0, 255, nameof(value)) << HighByteShift);

    /// <summary>PAGE: op[4:0] imediato[15:8]. O imediato vira o byte alto dos alvos de JMP/BRC seguintes (memória de programa sem limite).</summary>
    public static ushort EncodePage(int value) =>
        Pack(Opcode.Page, 0, Range(value, 0, 255, nameof(value)) << HighByteShift);

    /// <summary>BANK: op[4:0] imediato[15:8]. O imediato escolhe a janela de 256 bytes da RAM (RAM com mais de 256 bytes).</summary>
    public static ushort EncodeBank(int value) =>
        Pack(Opcode.Bank, 0, Range(value, 0, 255, nameof(value)) << HighByteShift);

    /// <summary>STRX/LODX: op[4:0] A[7:5] B[10:8].</summary>
    public static ushort EncodeIndirect(Opcode op, int a, int b)
    {
        if (op != Opcode.Strx && op != Opcode.Lodx)
        {
            throw new ArgumentException("Opcode não é STRX/LODX.", nameof(op));
        }

        return Pack(op, Reg(a), Reg(b) << FieldBShift);
    }

    /// <summary>NOP e HLT: só o opcode, demais bits 0.</summary>
    public static ushort EncodeSimple(Opcode op)
    {
        if (op != Opcode.Nop && op != Opcode.Hlt)
        {
            throw new ArgumentException("Opcode não é NOP/HLT.", nameof(op));
        }

        return Pack(op, 0, 0);
    }

    /// <summary>
    /// Campos de cada formato, do bit 15 ao bit 0, cobrindo a palavra inteira sem sobreposição.
    /// A UI usa esta tabela para colorir bits e montar a legenda, sem conhecer posições.
    /// </summary>
    public static IReadOnlyList<FieldSpan> FieldSpans(InstructionFormat format) => format switch
    {
        InstructionFormat.Alu3 => new[] { Unused(15, 14), RegD(13, 11), RegB(10, 8), RegA(7, 5), OpcodeSpan },
        InstructionFormat.RegImm => new[] { new FieldSpan("imm", 15, 8, FieldKind.Immediate), RegA(7, 5), OpcodeSpan },
        InstructionFormat.RamDirect => new[] { new FieldSpan("end. RAM", 15, 8, FieldKind.RamAddress), RegA(7, 5), OpcodeSpan },
        InstructionFormat.In => new[] { Unused(15, 14), RegD(13, 11), Unused(10, 8), new FieldSpan("porta", 7, 5, FieldKind.Port), OpcodeSpan },
        InstructionFormat.Out => new[] { Unused(15, 11), RegB(10, 8), new FieldSpan("porta", 7, 5, FieldKind.Port), OpcodeSpan },
        InstructionFormat.Mov => new[] { Unused(15, 14), RegD(13, 11), Unused(10, 8), RegA(7, 5), OpcodeSpan },
        InstructionFormat.Jmp => new[] { new FieldSpan("alvo", 15, 8, FieldKind.Target), Unused(7, 5), OpcodeSpan },
        InstructionFormat.Brc => new[] { new FieldSpan("alvo", 15, 8, FieldKind.Target), new FieldSpan("flag", 7, 5, FieldKind.Flag), OpcodeSpan },
        InstructionFormat.Cfg => new[] { new FieldSpan("modos", 15, 8, FieldKind.Mode), Unused(7, 5), OpcodeSpan },
        InstructionFormat.Indirect => new[] { Unused(15, 11), RegB(10, 8), RegA(7, 5), OpcodeSpan },
        InstructionFormat.Imm8 => new[] { new FieldSpan("imm", 15, 8, FieldKind.Immediate), Unused(7, 5), OpcodeSpan },
        _ => new[] { Unused(15, 5), OpcodeSpan }
    };

    private static readonly FieldSpan OpcodeSpan = new FieldSpan("opcode", 4, 0, FieldKind.Opcode);

    private static FieldSpan Unused(int hi, int lo) => new FieldSpan("n/u", hi, lo, FieldKind.Unused);

    private static FieldSpan RegA(int hi, int lo) => new FieldSpan("A", hi, lo, FieldKind.RegA);

    private static FieldSpan RegB(int hi, int lo) => new FieldSpan("B", hi, lo, FieldKind.RegB);

    private static FieldSpan RegD(int hi, int lo) => new FieldSpan("D", hi, lo, FieldKind.RegD);

    private static ushort Pack(Opcode op, int fieldA, int high) =>
        (ushort)((int)op | (fieldA << FieldAShift) | high);

    private static int Reg(int value) => Range(value, 0, 7, "registrador");

    private static int Range(int value, int min, int max, string name)
    {
        if (value < min || value > max)
        {
            throw new ArgumentOutOfRangeException(name, value, $"Esperado {min}..{max}.");
        }

        return value;
    }
}
