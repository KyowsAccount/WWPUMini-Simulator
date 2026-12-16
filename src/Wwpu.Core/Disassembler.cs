using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;

namespace Wwpu.Core;

/// <summary>Desmontador de palavras de 16 bits da WWPU Mini (SPEC §5).</summary>
public static class Disassembler
{
    /// <summary>
    /// <paramref name="ramSize"/> mascara o endereço de STR/LOD: com 128 bytes o bit 15 do campo não existe (a RAM original), então
    /// o texto fica remontável. O padrão (256) mostra o campo de 8 bits inteiro.
    /// </summary>
    public static string Disassemble(ushort word, IReadOnlyDictionary<int, string>? labels = null, int ramSize = 256) =>
        Disassemble(Isa.Decode(word), labels, ramSize);

    public static string Disassemble(DecodedInstruction d, IReadOnlyDictionary<int, string>? labels = null, int ramSize = 256)
    {
        return d.Format switch
        {
            InstructionFormat.None => d.Mnemonic,
            InstructionFormat.Alu3 => $"{d.Mnemonic} R{d.A}, R{d.B}, R{d.D}",
            InstructionFormat.RegImm => $"{d.Mnemonic} R{d.A}, {d.Imm8}",
            InstructionFormat.RamDirect => $"{d.Mnemonic} R{d.A}, [{d.Imm8 & (System.Math.Min(ramSize, 256) - 1)}]",
            InstructionFormat.In => $"IN {d.Port}, R{d.D}",
            InstructionFormat.Out => $"OUT {d.Port}, R{d.B}",
            InstructionFormat.Mov => $"MOV R{d.A}, R{d.D}",
            InstructionFormat.Jmp => $"JMP {FormatTarget(d.Target, labels)}",
            InstructionFormat.Brc => FormatBrc(d, labels),
            InstructionFormat.Cfg => $"CFG {CfgBits.Format(d.Imm8)}",
            InstructionFormat.Indirect => $"{d.Mnemonic} R{d.A}, [R{d.B}]",
            InstructionFormat.Imm8 => $"{d.Mnemonic} {d.Imm8}",
            _ => $"??? 0x{d.Word:X4}"
        };
    }

    public static ImmutableArray<string> DisassembleAll(
        IReadOnlyList<ushort> words,
        IReadOnlyDictionary<int, string>? labels = null,
        int ramSize = 256)
    {
        string[] result = new string[words.Count];
        for (int i = 0; i < words.Count; i++)
        {
            result[i] = Disassemble(words[i], labels, ramSize);
        }

        return ImmutableArray.Create(result);
    }

    private static string FormatBrc(DecodedInstruction d, IReadOnlyDictionary<int, string>? labels)
    {
        string target = FormatTarget(d.Target, labels);
        return d.Cond switch
        {
            (byte)BrcCondition.Of => $"BRC OF, {target}",
            (byte)BrcCondition.NotOf => $"BRC NOF, {target}",
            (byte)BrcCondition.Zf => $"BRC ZF, {target}",
            (byte)BrcCondition.NotZf => $"BRC NZF, {target}",
            (byte)BrcCondition.Pf => $"BRC PF, {target}",
            (byte)BrcCondition.Nf => $"BRC NF, {target}",
            _ => $"BRC {d.Cond}, {target} ; condicao reservada"
        };
    }

    private static string FormatTarget(byte target, IReadOnlyDictionary<int, string>? labels)
    {
        if (labels is not null && labels.TryGetValue(target, out string? label))
        {
            return label;
        }

        return target.ToString(CultureInfo.InvariantCulture);
    }
}
