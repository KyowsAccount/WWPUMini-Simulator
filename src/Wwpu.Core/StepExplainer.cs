using System;
using System.Collections.Generic;
using System.Linq;

namespace Wwpu.Core;

/// <summary>
/// Diz em português o que um passo já executado fez, com os valores reais ("R1 (5) + R2 (3) = 8. Guardou em R3.").
/// Lê só o <see cref="StepTrace"/>: não reexecuta nada e não decide regra nenhuma da CPU.
/// </summary>
public static class StepExplainer
{
    private static readonly string[] ModeNames =
        { "ZeroReg", "FlagsLock", "Debug", "RomMode", "IgnoreJMPs", "RCWCRAM", "SafeMode", "Bit7" };

    public static string Describe(StepTrace t, NumberBase numberBase, IReadOnlyDictionary<int, string>? labels = null)
    {
        if (!t.Executed)
        {
            return "A CPU está parada. Reinicie (Ctrl+R) para rodar de novo.";
        }

        DecodedInstruction d = t.Decoded;
        string Value(int v) => NumberFormatter.FormatByte((byte)v, numberBase);
        string Address(int a) => NumberFormatter.FormatAddress(a, numberBase);
        string Operand(int register, byte value) => $"R{register} ({Value(value)})";
        string Received(string discarded = "o valor") => t.RegisterWrite is { Applied: false }
            ? $"R0 está travado em 0 (ZeroReg), então {discarded} foi descartado."
            : $"R{t.RegisterWrite!.Index} recebeu {Value(t.RegisterWrite.Value)}.";

        bool indirect = d.IsDefined && d.Opcode is Opcode.Strx or Opcode.Lodx;
        if (!d.IsDefined || (indirect && t.Warnings.Any(w => w.Contains("fora da variante Network"))))
        {
            return t.HaltedAfter
                ? "Essa palavra não é uma instrução desta variante, e a CPU parou."
                : "Essa palavra não é uma instrução desta variante, então a CPU não fez nada.";
        }

        bool rcw = (t.CfgBefore & (1 << (int)CfgMode.RcwCram)) != 0;
        string calculated = indirect ? "endereço calculado" : "endereço";

        switch (d.Opcode)
        {
            case Opcode.Nop:
                return "NOP: a CPU não fez nada e foi para a próxima.";

            case Opcode.Hlt:
                return "O programa terminou (HLT).";

            case Opcode.Add or Opcode.Sub or Opcode.And or Opcode.Or or Opcode.Xor
                or Opcode.Nand or Opcode.Nor or Opcode.Xnor or Opcode.Adi or Opcode.Sui
                when t.Alu is { } alu:
                return DescribeAlu(t, alu, numberBase);

            case Opcode.Ldi:
                return Received($"o {Value(d.Imm8)}");

            case Opcode.Mov:
                return t.RegisterWrite is { Applied: false, Value: var moved }
                    ? Received($"o {Value(moved)}")
                    : $"R{d.D} recebeu {Value(t.RegisterWrite!.Value)}, copiado de R{d.A}.";

            case Opcode.Str or Opcode.Strx:
                if (t.Ram is not { } write)
                {
                    return "O endereço calculado fica fora da RAM, então nada foi guardado.";
                }

                if (!write.Applied)
                {
                    return $"Tentou guardar {Value(write.ValueIn)} na RAM, no {calculated} {Address(write.Address)}, mas ela está só para leitura (RomMode).";
                }

                return rcw
                    ? $"O modo RCWCRAM está ligado: a RAM recebeu {Value(0)} no {calculated} {Address(write.Address)}, em vez de {Value(write.ValueIn)}."
                    : $"Guardou {Value(write.ValueIn)} (de R{d.A}) na RAM, no {calculated} {Address(write.Address)}.";

            case Opcode.Lod or Opcode.Lodx:
                if (t.Ram is not { } read)
                {
                    return $"O endereço calculado fica fora da RAM. {Received()}";
                }

                return rcw
                    ? $"O modo RCWCRAM está ligado: a leitura do {calculated} {Address(read.Address)} devolveu {Value(0)}. {Received()}"
                    : $"Leu {Value(read.ValueOut)} da RAM, no {calculated} {Address(read.Address)}. {Received()}";

            case Opcode.In when t.Port is { } input:
                return input.Valid
                    ? $"Leu {Value(input.Value)} da entrada {input.Port}. {Received()}"
                    : $"A entrada {input.Port} não existe (vão de 1 a 5). {Received()}";

            case Opcode.Out when t.Port is { } output:
                if (!output.Valid)
                {
                    return $"A saída {output.Port} não existe (vão de 1 a 6), então nada foi enviado.";
                }

                return t.Gpu is { } gpu
                    ? DescribeGpu(gpu)
                    : $"Enviou {Value(output.Value)} (de R{d.B}) para a saída {output.Port}.";

            case Opcode.Jmp:
                return t.BranchTaken
                    ? $"Saltou para {Target(t.PcAfter, numberBase, labels)}."
                    : "Não saltou: o modo IgnoreJMPs está ligado.";

            case Opcode.Brc:
                return DescribeBranch(t, numberBase, labels);

            case Opcode.Cfg:
                return DescribeModes(t.CfgAfter);

            case Opcode.Page:
                return $"Os próximos saltos vão para a página {d.Imm8}.";

            case Opcode.Bank:
                return $"A RAM passou para o banco {d.Imm8}.";

            default:
                return d.Mnemonic;
        }
    }

    private static string DescribeAlu(StepTrace t, AluTrace alu, NumberBase numberBase)
    {
        DecodedInstruction d = t.Decoded;
        string Value(int v) => NumberFormatter.FormatByte((byte)v, numberBase);

        bool immediate = alu.Operation is Opcode.Adi or Opcode.Sui;
        string left = $"R{d.A} ({Value(alu.InputA)})";
        string right = immediate ? Value(alu.InputB) : $"R{d.B} ({Value(alu.InputB)})";
        string symbol = alu.Operation switch
        {
            Opcode.Add or Opcode.Adi => "+",
            Opcode.Sub or Opcode.Sui => "−",
            _ => alu.Operation.ToString().ToUpperInvariant()
        };

        string head = $"{left} {symbol} {right}";
        int sum = alu.InputA + alu.InputB;
        string text;
        if (symbol == "+" && sum > 255)
        {
            text = alu.Saturated
                ? $"{head} = {Wide(sum, numberBase)}. Passaria de {Value(255)} e o SafeMode segurou em {Value(255)}."
                : $"{head} = {Wide(sum, numberBase)}, que não cabe em 8 bits: ficou {Value(alu.WrittenByte)}.";
        }
        else if (symbol == "−" && alu.InputA < alu.InputB)
        {
            text = $"{head} dá negativo: deu a volta e ficou {Value(alu.WrittenByte)}.";
        }
        else
        {
            text = $"{head} = {Value(alu.WrittenByte)}.";
        }

        text += t.RegisterWrite is { Applied: false }
            ? " R0 está travado em 0 (ZeroReg), então o resultado foi descartado."
            : $" Guardou em R{t.RegisterWrite!.Index}.";
        return alu.FlagsUpdated ? text : text + " As flags não mudaram (FlagsLock).";
    }

    /// <summary>Soma que pode passar de 255 (9 bits), na base escolhida.</summary>
    private static string Wide(int value, NumberBase numberBase) => numberBase switch
    {
        NumberBase.Hexadecimal => $"0x{value:X3}",
        NumberBase.Binary => "0b" + Convert.ToString(value, 2).PadLeft(9, '0'),
        _ => value.ToString()
    };

    private static string Target(int address, NumberBase numberBase, IReadOnlyDictionary<int, string>? labels) =>
        labels is not null && labels.TryGetValue(address, out string? label)
            ? $"{label} ({NumberFormatter.FormatAddress(address, numberBase)})"
            : $"o endereço {NumberFormatter.FormatAddress(address, numberBase)}";

    private static string DescribeBranch(StepTrace t, NumberBase numberBase, IReadOnlyDictionary<int, string>? labels)
    {
        CpuFlags f = t.FlagsBefore;
        string? fact = (BrcCondition)t.Decoded.Cond switch
        {
            BrcCondition.Zf => (f.Zf ? "O último resultado foi zero" : "O último resultado não foi zero") + " (ZF)",
            BrcCondition.NotZf => (f.Zf ? "O último resultado foi zero" : "O último resultado não foi zero") + " (NZF)",
            BrcCondition.Of => (f.Of ? "Houve carry" : "Não houve carry") + " (OF)",
            BrcCondition.NotOf => (f.Of ? "Houve carry" : "Não houve carry") + " (NOF)",
            BrcCondition.Pf => (f.Pf ? "O bit 7 do resultado está ligado" : "O bit 7 do resultado está desligado") + " (PF)",
            BrcCondition.Nf => f.Nf ? "A flag NF está ligada" : "A flag NF está desligada",
            _ => null
        };

        if (fact is null)
        {
            return "Esse BRC usa uma flag que não existe, então seguiu em frente.";
        }

        if (t.BranchTaken)
        {
            return $"{fact}, então saltou para {Target(t.PcAfter, numberBase, labels)}.";
        }

        return f.EvaluateBrc(t.Decoded.Cond)
            ? $"{fact}, mas o modo IgnoreJMPs está ligado: seguiu em frente."
            : $"{fact}, então seguiu em frente.";
    }

    private static string DescribeModes(byte cfg)
    {
        string[] on = Enumerable.Range(0, 8).Where(bit => (cfg & (1 << bit)) != 0).Select(bit => ModeNames[bit]).ToArray();
        return on.Length switch
        {
            0 => "Todos os modos estão desligados.",
            1 => $"Modo ligado agora: {on[0]}.",
            _ => $"Modos ligados agora: {string.Join(", ", on[..^1])} e {on[^1]}."
        };
    }

    private static string DescribeGpu(GpuEvent gpu) => gpu.Kind switch
    {
        GpuCommandKind.Pnd => $"A GPU desenhou o ponto ({gpu.X0}, {gpu.Y0}). Ele aparece na tela no próximo MBS.",
        GpuCommandKind.Drw => $"A GPU desenhou uma linha de ({gpu.X0}, {gpu.Y0}) até ({gpu.X1}, {gpu.Y1}). Ela aparece na tela no próximo MBS.",
        GpuCommandKind.Mbs => "A GPU passou o desenho para a tela de lâmpadas.",
        GpuCommandKind.Mbc => "A GPU passou o texto para o display de caracteres.",
        GpuCommandKind.Csc => "A GPU apagou a tela de lâmpadas.",
        GpuCommandKind.Csb => "A GPU apagou o desenho em preparo.",
        GpuCommandKind.Cch => "A GPU apagou o display de caracteres.",
        GpuCommandKind.Ccb => "A GPU apagou o texto em preparo.",
        GpuCommandKind.Cnb => "A GPU apagou o display de número.",
        GpuCommandKind.Cev => "A GPU apagou tudo: tela, desenho e displays.",
        GpuCommandKind.Pxd => $"A GPU olhou o ponto ({gpu.X0}, {gpu.Y0}): está {(gpu.ReturnValue == 1 ? "aceso" : "apagado")}. A resposta foi para a entrada 1.",
        GpuCommandKind.Chr => "A GPU pôs um caractere no texto em preparo.",
        GpuCommandKind.Nmb => "A GPU pôs um número no display de número.",
        GpuCommandKind.Nmd => "A GPU leu o display de número. A resposta foi para a entrada 1.",
        _ => $"O comando {gpu.Command} não existe na GPU, então nada aconteceu."
    };
}
