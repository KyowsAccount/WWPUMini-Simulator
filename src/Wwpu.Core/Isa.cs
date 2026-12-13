using System;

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
    Lodx = 22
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
    /// <summary>STR/LOD: A e endereço de 7 bits.</summary>
    RamDirect,
    /// <summary>IN: porta [10:8] e destino D.</summary>
    In,
    /// <summary>OUT: porta [10:8] e Rb.</summary>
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
    byte Mode,
    bool State,
    byte Target)
{
    /// <summary>Opcode (valores fora do enum quando <see cref="IsDefined"/> é falso).</summary>
    public Opcode Opcode => (Opcode)OpcodeValue;

    /// <summary>Verdadeiro quando o opcode está no conjunto 00000..10110.</summary>
    public bool IsDefined => Isa.IsDefinedOpcode(OpcodeValue);

    /// <summary>Mnemônico em maiúsculas, ou "???" para opcode indefinido.</summary>
    public string Mnemonic => IsDefined ? Opcode.ToString().ToUpperInvariant() : "???";
}

/// <summary>
/// Codificação de instruções do simulador (hipótese B1). TODA a codificação fica aqui:
/// para trocar o layout de bits basta alterar este arquivo.
/// </summary>
public static class Isa
{
    public const int OpcodeShift = 11;
    public const int FieldAShift = 8;
    public const int FieldBShift = 5;
    public const int FieldDShift = 2;

    /// <summary>Maior opcode definido (LODX = 10110).</summary>
    public const byte MaxDefinedOpcode = (byte)Opcode.Lodx;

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
            _ => InstructionFormat.Alu3
        };
    }

    public static DecodedInstruction Decode(ushort word)
    {
        byte opcodeValue = (byte)(word >> OpcodeShift);
        byte a = (byte)((word >> FieldAShift) & 0x7);
        return new DecodedInstruction(
            Word: word,
            OpcodeValue: opcodeValue,
            Format: GetFormat(opcodeValue),
            A: a,
            B: (byte)((word >> FieldBShift) & 0x7),
            D: (byte)((word >> FieldDShift) & 0x7),
            Imm8: (byte)(word & 0xFF),
            Addr7: (byte)(word & 0x7F),
            Port: a,
            Cond: a,
            Mode: a,
            State: (word & 0x1) != 0,
            Target: (byte)(word & 0xFF));
    }

    /// <summary>ADD, SUB, AND, OR, XOR, NAND, NOR, XNOR: [15:11]=op [10:8]=A [7:5]=B [4:2]=D.</summary>
    public static ushort EncodeAlu(Opcode op, int a, int b, int d)
    {
        if (!IsAlu(op) || op == Opcode.Adi || op == Opcode.Sui)
        {
            throw new ArgumentException("Opcode não é ALU de 3 registradores.", nameof(op));
        }

        return Pack(op, Reg(a), (Reg(b) << FieldBShift) | (Reg(d) << FieldDShift));
    }

    /// <summary>ADI, SUI, LDI: [15:11]=op [10:8]=A [7:0]=imm8.</summary>
    public static ushort EncodeImmediate(Opcode op, int a, int imm)
    {
        if (op != Opcode.Adi && op != Opcode.Sui && op != Opcode.Ldi)
        {
            throw new ArgumentException("Opcode não usa imediato de 8 bits.", nameof(op));
        }

        return Pack(op, Reg(a), Range(imm, 0, 255, nameof(imm)));
    }

    /// <summary>STR, LOD: [15:11]=op [10:8]=A [6:0]=endereço.</summary>
    public static ushort EncodeMemory(Opcode op, int a, int address)
    {
        if (op != Opcode.Str && op != Opcode.Lod)
        {
            throw new ArgumentException("Opcode não é STR/LOD.", nameof(op));
        }

        return Pack(op, Reg(a), Range(address, 0, 127, nameof(address)));
    }

    /// <summary>IN: [15:11]=op [10:8]=porta [4:2]=D.</summary>
    public static ushort EncodeIn(int port, int d) =>
        Pack(Opcode.In, Range(port, 0, 7, nameof(port)), Reg(d) << FieldDShift);

    /// <summary>OUT: [15:11]=op [10:8]=porta [7:5]=B.</summary>
    public static ushort EncodeOut(int port, int b) =>
        Pack(Opcode.Out, Range(port, 0, 7, nameof(port)), Reg(b) << FieldBShift);

    /// <summary>MOV: [15:11]=op [10:8]=A [4:2]=D.</summary>
    public static ushort EncodeMov(int a, int d) =>
        Pack(Opcode.Mov, Reg(a), Reg(d) << FieldDShift);

    /// <summary>JMP: [15:11]=op [7:0]=alvo.</summary>
    public static ushort EncodeJmp(int target) =>
        Pack(Opcode.Jmp, 0, Range(target, 0, 255, nameof(target)));

    /// <summary>BRC: [15:11]=op [10:8]=condição [7:0]=alvo.</summary>
    public static ushort EncodeBrc(int cond, int target) =>
        Pack(Opcode.Brc, Range(cond, 0, 7, nameof(cond)), Range(target, 0, 255, nameof(target)));

    /// <summary>CFG: [15:11]=op [10:8]=modo [0]=estado.</summary>
    public static ushort EncodeCfg(int mode, bool state) =>
        Pack(Opcode.Cfg, Range(mode, 0, 7, nameof(mode)), state ? 1 : 0);

    /// <summary>STRX/LODX: [15:11]=op [10:8]=A [7:5]=B.</summary>
    public static ushort EncodeIndirect(Opcode op, int a, int b)
    {
        if (op != Opcode.Strx && op != Opcode.Lodx)
        {
            throw new ArgumentException("Opcode não é STRX/LODX.", nameof(op));
        }

        return Pack(op, Reg(a), Reg(b) << FieldBShift);
    }

    /// <summary>NOP e HLT: [15:11]=op, demais bits 0.</summary>
    public static ushort EncodeSimple(Opcode op)
    {
        if (op != Opcode.Nop && op != Opcode.Hlt)
        {
            throw new ArgumentException("Opcode não é NOP/HLT.", nameof(op));
        }

        return Pack(op, 0, 0);
    }

    private static ushort Pack(Opcode op, int fieldA, int low) =>
        (ushort)(((int)op << OpcodeShift) | (fieldA << FieldAShift) | low);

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
