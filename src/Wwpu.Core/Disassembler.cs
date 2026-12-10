using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;

namespace Wwpu.Core;

/// <summary>Desmontador de palavras de 16 bits da WWPU Mini (SPEC §5).</summary>
public static class Disassembler
{
    public static string Disassemble(ushort word, IReadOnlyDictionary<int, string>? labels = null) =>
        Disassemble(Isa.Decode(word), labels);

    public static string Disassemble(DecodedInstruction d, IReadOnlyDictionary<int, string>? labels = null)
    {
        return d.Format switch
        {
            InstructionFormat.None => d.Mnemonic,
            InstructionFormat.Alu3 => $"{d.Mnemonic} R{d.A}, R{d.B}, R{d.D}",
            InstructionFormat.RegImm => $"{d.Mnemonic} R{d.A}, {d.Imm8}",
            InstructionFormat.RamDirect => $"{d.Mnemonic} R{d.A}, [{d.Addr7}]",
            InstructionFormat.In => $"IN R{d.D}, {d.Port}",
            InstructionFormat.Out => $"OUT R{d.B}, {d.Port}",
            InstructionFormat.Mov => $"MOV R{d.A}, R{d.D}",
            InstructionFormat.Jmp => $"JMP {FormatTarget(d.Target, labels)}",
            InstructionFormat.Brc => FormatBrc(d, labels),
            InstructionFormat.Cfg => $"CFG {FormatCfgMode(d.Mode)}, {(d.State ? 1 : 0)}",
            InstructionFormat.Indirect => $"{d.Mnemonic} R{d.A}, [R{d.B}]",
            _ => $"??? 0x{d.Word:X4}"
        };
    }

    public static ImmutableArray<string> DisassembleAll(
        IReadOnlyList<ushort> words,
        IReadOnlyDictionary<int, string>? labels = null)
    {
        string[] result = new string[words.Count];
        for (int i = 0; i < words.Count; i++)
        {
            result[i] = Disassemble(words[i], labels);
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

    private static string FormatCfgMode(byte mode) => mode switch
    {
        (byte)CfgMode.ZeroReg => "ZeroReg",
        (byte)CfgMode.FlagsLock => "FlagsLock",
        (byte)CfgMode.Debug => "Debug",
        (byte)CfgMode.RomMode => "RomMode",
        (byte)CfgMode.IgnoreJmps => "IgnoreJMPs",
        (byte)CfgMode.RcwCram => "RCWCRAM",
        (byte)CfgMode.SafeMode => "SafeMode",
        _ => "Reserved"
    };

    private static string FormatTarget(byte target, IReadOnlyDictionary<int, string>? labels)
    {
        if (labels is not null && labels.TryGetValue(target, out string? label))
        {
            return label;
        }

        return target.ToString(CultureInfo.InvariantCulture);
    }
}
