using System;
using System.Linq;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Wwpu.Core;

public enum DiagnosticSeverity
{
    Warning,
    Error
}

/// <summary>Diagnóstico de montagem. <c>Column</c> é 1-based (0 = sem posição) e aponta o trecho com problema.</summary>
public sealed record AssemblyDiagnostic(int Line, string Message, DiagnosticSeverity Severity, int Column = 0);

public sealed record AssemblyResult(
    ImmutableArray<ushort> Words,
    ImmutableArray<int> AddressToLine,
    ImmutableDictionary<int, int> LineToAddress,
    ImmutableDictionary<string, int> Labels,
    ImmutableDictionary<string, int> Defines,
    ImmutableArray<AssemblyDiagnostic> Errors,
    ImmutableArray<AssemblyDiagnostic> Warnings)
{
    public bool Success => Errors.IsEmpty;
}

/// <summary>Assembler de 2 passos da WWPU Mini (SPEC §5).</summary>
public static class Assembler
{
    private readonly record struct PendingInstruction(int Line, int Address, string Mnemonic, string OperandsText, int Start);

    private static readonly Dictionary<string, Opcode> Mnemonics = new(StringComparer.OrdinalIgnoreCase)
    {
        ["NOP"] = Opcode.Nop,
        ["ADD"] = Opcode.Add,
        ["SUB"] = Opcode.Sub,
        ["AND"] = Opcode.And,
        ["OR"] = Opcode.Or,
        ["XOR"] = Opcode.Xor,
        ["ADI"] = Opcode.Adi,
        ["SUI"] = Opcode.Sui,
        ["NAND"] = Opcode.Nand,
        ["NOR"] = Opcode.Nor,
        ["XNOR"] = Opcode.Xnor,
        ["STR"] = Opcode.Str,
        ["LOD"] = Opcode.Lod,
        ["IN"] = Opcode.In,
        ["OUT"] = Opcode.Out,
        ["JMP"] = Opcode.Jmp,
        ["BRC"] = Opcode.Brc,
        ["LDI"] = Opcode.Ldi,
        ["MOV"] = Opcode.Mov,
        ["HLT"] = Opcode.Hlt,
        ["CFG"] = Opcode.Cfg,
        ["STRX"] = Opcode.Strx,
        ["LODX"] = Opcode.Lodx,
        ["PAGE"] = Opcode.Page,
        ["BANK"] = Opcode.Bank
    };

    private static readonly Dictionary<string, int> BrcConditions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["OF"] = (int)BrcCondition.Of,
        ["NOF"] = (int)BrcCondition.NotOf,
        ["!OF"] = (int)BrcCondition.NotOf,
        ["ZF"] = (int)BrcCondition.Zf,
        ["NZF"] = (int)BrcCondition.NotZf,
        ["!ZF"] = (int)BrcCondition.NotZf,
        ["PF"] = (int)BrcCondition.Pf,
        ["NF"] = (int)BrcCondition.Nf
    };

    private static readonly Dictionary<string, int> CfgModes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ZeroReg"] = (int)CfgMode.ZeroReg,
        ["FlagsLock"] = (int)CfgMode.FlagsLock,
        ["Debug"] = (int)CfgMode.Debug,
        ["RomMode"] = (int)CfgMode.RomMode,
        ["IgnoreJMPs"] = (int)CfgMode.IgnoreJmps,
        ["RCWCRAM"] = (int)CfgMode.RcwCram,
        ["SafeMode"] = (int)CfgMode.SafeMode,
        ["Bit7"] = (int)CfgMode.Reserved,
        ["Reserved"] = (int)CfgMode.Reserved
    };

    private static readonly HashSet<string> ReservedNames = CreateReservedNames();

    private static HashSet<string> CreateReservedNames()
    {
        HashSet<string> set = new(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < WwpuCpu.RegisterCount; i++)
        {
            set.Add($"R{i}");
        }

        foreach (string key in Mnemonics.Keys)
        {
            set.Add(key);
        }

        foreach (string key in BrcConditions.Keys)
        {
            set.Add(key);
        }

        foreach (string key in CfgModes.Keys)
        {
            set.Add(key);
        }

        set.Add("Reserved");
        return set;
    }

    /// <summary>
    /// Monta o programa. Até 256 palavras, cada instrução ocupa uma palavra e os alvos de JMP/BRC têm 8 bits (como na WWPU Mini).
    /// Passando de 256 (até 65.536, decisão do autor de 14/12/2026) o montador põe um <c>PAGE</c> antes de cada JMP/BRC, com o byte
    /// alto do alvo, e os rótulos passam a valer 0..65535. <paramref name="ramSize"/> limita o endereço direto de STR/LOD
    /// (0..ramSize-1, no máximo 255: acima disso o banco, BANK, escolhe a janela).
    /// </summary>
    public static AssemblyResult Assemble(string source, CpuVariant? variant = null, int ramSize = WwpuCpu.StandardRamSize)
    {
        string normalized = (source ?? string.Empty).Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        string[] lines = normalized.Split('\n');

        Dictionary<string, int> labels = new(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, int> defines = new(StringComparer.OrdinalIgnoreCase);
        List<PendingInstruction> pending = new();
        List<AssemblyDiagnostic> errors = new();
        List<AssemblyDiagnostic> warnings = new();
        bool overflowReported = false;

        // Passo 1: diretivas .define, rótulos e coleta de instruções
        for (int i = 0; i < lines.Length; i++)
        {
            int lineNumber = i + 1;
            string text = StripComment(lines[i]).Trim();
            if (text.Length == 0)
            {
                continue;
            }

            if (text[0] == '.')
            {
                ParseDirective(text, lineNumber, defines, labels, errors);
                continue;
            }

            if (!TryConsumeLabels(ref text, lineNumber, pending.Count, labels, defines, errors))
            {
                continue;
            }

            if (text.Length == 0)
            {
                continue;
            }

            int address = pending.Count;
            if (address >= WwpuCpu.MaxProgramSize)
            {
                if (!overflowReported)
                {
                    errors.Add(new AssemblyDiagnostic(
                        lineNumber,
                        "Programa excede o limite de 65.536 palavras da memória de programa.",
                        DiagnosticSeverity.Error));
                    overflowReported = true;
                }

                continue;
            }

            SplitMnemonic(text, out string mnemonic, out string operandsText);
            int start = Math.Max(0, StripComment(lines[i]).LastIndexOf(text, StringComparison.Ordinal));
            pending.Add(new PendingInstruction(lineNumber, address, mnemonic, operandsText, start));
        }

        // Passo 1b: passou de 256 palavras: cada JMP/BRC ganha um PAGE antes (2 palavras) e os rótulos são refeitos
        bool paged = pending.Count > WwpuCpu.ProgramSize;
        int total = pending.Count;
        int[]? indexToAddress = null;   // número da instrução -> endereço depois dos PAGE (alvos numéricos)
        if (paged)
        {
            int[] newAddress = new int[pending.Count + 1];
            int running = 0;
            for (int i = 0; i < pending.Count; i++)
            {
                newAddress[i] = running;
                running += IsJump(pending[i].Mnemonic) && ManualPage(pending, i, defines) < 0 ? 2 : 1;
            }

            newAddress[pending.Count] = running;
            indexToAddress = newAddress;
            if (running > WwpuCpu.MaxProgramSize && !overflowReported)
            {
                errors.Add(new AssemblyDiagnostic(
                    pending[^1].Line,
                    $"Programa excede o limite de 65.536 palavras da memória de programa (com os PAGE antes dos saltos, {running}).",
                    DiagnosticSeverity.Error));
            }

            foreach (string name in labels.Keys.ToList())
            {
                labels[name] = newAddress[labels[name]];
            }

            for (int i = 0; i < pending.Count; i++)
            {
                pending[i] = pending[i] with { Address = newAddress[i] };
            }

            total = running;
        }

        // Passo 2: resolução de operandos e codificação
        ushort[] words = new ushort[total];
        int[] addrToLine = new int[total];
        Dictionary<int, int> lineToAddr = new();
        int maxDirect = Math.Min(ramSize, 256) - 1;

        for (int i = 0; i < pending.Count; i++)
        {
            PendingInstruction inst = pending[i];
            addrToLine[inst.Address] = inst.Line;
            lineToAddr[inst.Line] = inst.Address;

            int manualPage = paged && IsJump(inst.Mnemonic) ? ManualPage(pending, i, defines) : -1;
            if (TryAssembleInstruction(inst, variant, labels, defines, errors, warnings, maxDirect, paged, manualPage, indexToAddress, out ushort word, out int jumpTarget))
            {
                if (paged && jumpTarget >= 0)
                {
                    words[inst.Address] = Isa.EncodePage(jumpTarget >> 8);
                    words[inst.Address + 1] = word;
                    addrToLine[inst.Address + 1] = inst.Line;
                }
                else
                {
                    words[inst.Address] = word;
                }
            }
            else if (paged && IsJump(inst.Mnemonic) && manualPage < 0)
            {
                addrToLine[inst.Address + 1] = inst.Line;
            }
        }

        FillColumns(errors, lines, pending);
        FillColumns(warnings, lines, pending);

        bool ok = errors.Count == 0;
        return new AssemblyResult(
            Words: ok ? ImmutableArray.Create(words) : ImmutableArray<ushort>.Empty,
            AddressToLine: ok ? ImmutableArray.Create(addrToLine) : ImmutableArray<int>.Empty,
            LineToAddress: ok ? lineToAddr.ToImmutableDictionary() : ImmutableDictionary<int, int>.Empty,
            Labels: labels.ToImmutableDictionary(StringComparer.OrdinalIgnoreCase),
            Defines: defines.ToImmutableDictionary(StringComparer.OrdinalIgnoreCase),
            Errors: errors.ToImmutableArray(),
            Warnings: warnings.ToImmutableArray());
    }

    private static IEnumerable<string> SymbolNames(Dictionary<string, int>? labels, Dictionary<string, int> defines)
    {
        foreach (string name in defines.Keys)
        {
            yield return name;
        }

        if (labels is not null)
        {
            foreach (string name in labels.Keys)
            {
                yield return name;
            }
        }
    }

    /// <summary>" Quis dizer 'X'?" com o candidato mais parecido (distância de edição curta), ou vazio.</summary>
    private static string Suggest(string token, IEnumerable<string> candidates)
    {
        int limit = token.Length <= 4 ? 1 : 2;
        string? best = null;
        int bestDistance = int.MaxValue;
        foreach (string candidate in candidates)
        {
            int distance = EditDistance(token.ToUpperInvariant(), candidate.ToUpperInvariant());
            if (distance <= limit
                && (distance < bestDistance
                    || (distance == bestDistance && string.CompareOrdinal(candidate, best) < 0)))
            {
                best = candidate;
                bestDistance = distance;
            }
        }

        return best is null ? string.Empty : $" Quis dizer '{best}'?";
    }

    private static int EditDistance(string a, string b)
    {
        int[] previous = new int[b.Length + 1];
        int[] current = new int[b.Length + 1];
        for (int j = 0; j <= b.Length; j++)
        {
            previous[j] = j;
        }

        for (int i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            for (int j = 1; j <= b.Length; j++)
            {
                int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + cost);
            }

            (previous, current) = (current, previous);
        }

        return previous[b.Length];
    }

    /// <summary>
    /// Coluna do trecho citado entre aspas simples na mensagem (a primeira ocorrência como palavra inteira
    /// depois do início da instrução); sem trecho citado, aponta o começo da instrução.
    /// </summary>
    private static void FillColumns(List<AssemblyDiagnostic> diagnostics, string[] lines, List<PendingInstruction> pending)
    {
        Dictionary<int, int> startByLine = new();
        foreach (PendingInstruction inst in pending)
        {
            startByLine[inst.Line] = inst.Start;
        }

        for (int i = 0; i < diagnostics.Count; i++)
        {
            AssemblyDiagnostic d = diagnostics[i];
            if (d.Column != 0 || d.Line < 1 || d.Line > lines.Length)
            {
                continue;
            }

            string raw = StripComment(lines[d.Line - 1]);
            startByLine.TryGetValue(d.Line, out int start);
            int column = start + 1;
            Match quoted = Regex.Match(d.Message, "'([^']+)'");
            if (quoted.Success)
            {
                Match hit = Regex.Match(
                    raw[start..],
                    $"(?<![A-Za-z0-9_]){Regex.Escape(quoted.Groups[1].Value)}(?![A-Za-z0-9_])",
                    RegexOptions.IgnoreCase);
                if (hit.Success)
                {
                    column = start + hit.Index + 1;
                }
            }

            diagnostics[i] = d with { Column = column };
        }
    }

    private static string StripComment(string line)
    {
        int idx = line.IndexOf(';');
        return idx >= 0 ? line[..idx] : line;
    }

    private static void ParseDirective(
        string text,
        int lineNumber,
        Dictionary<string, int> defines,
        Dictionary<string, int> labels,
        List<AssemblyDiagnostic> errors)
    {
        SplitMnemonic(text, out string directive, out string rest);
        if (!directive.Equals(".define", StringComparison.OrdinalIgnoreCase))
        {
            errors.Add(new AssemblyDiagnostic(lineNumber, $"Diretiva desconhecida: '{directive}'.", DiagnosticSeverity.Error));
            return;
        }

        string[] parts = rest.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2)
        {
            errors.Add(new AssemblyDiagnostic(lineNumber, "Uso esperado: .define NOME valor.", DiagnosticSeverity.Error));
            return;
        }

        string name = parts[0];
        if (!IsValidIdentifier(name))
        {
            errors.Add(new AssemblyDiagnostic(lineNumber, $"Nome inválido em .define: '{name}'.", DiagnosticSeverity.Error));
            return;
        }

        if (ReservedNames.Contains(name))
        {
            errors.Add(new AssemblyDiagnostic(lineNumber, $"Nome reservado não pode ser usado em .define: '{name}'.", DiagnosticSeverity.Error));
            return;
        }

        if (defines.ContainsKey(name) || labels.ContainsKey(name))
        {
            errors.Add(new AssemblyDiagnostic(lineNumber, $"Símbolo duplicado: '{name}'.", DiagnosticSeverity.Error));
            return;
        }

        if (!TryParseIntegerLiteral(parts[1], out int value, out string literalError))
        {
            errors.Add(new AssemblyDiagnostic(lineNumber, literalError, DiagnosticSeverity.Error));
            return;
        }

        defines[name] = value;
    }

    private static bool TryConsumeLabels(
        ref string text,
        int lineNumber,
        int currentAddress,
        Dictionary<string, int> labels,
        Dictionary<string, int> defines,
        List<AssemblyDiagnostic> errors)
    {
        while (true)
        {
            int colon = text.IndexOf(':');
            if (colon < 0)
            {
                return true;
            }

            string rawName = text[..colon].Trim();
            if (rawName.Length == 0 || rawName.IndexOfAny(new[] { ' ', '\t', ',', '[', ']' }) >= 0)
            {
                errors.Add(new AssemblyDiagnostic(lineNumber, $"Rótulo inválido antes de ':': '{rawName}'.", DiagnosticSeverity.Error));
                return false;
            }

            if (!IsValidIdentifier(rawName))
            {
                errors.Add(new AssemblyDiagnostic(lineNumber, $"Nome de rótulo inválido: '{rawName}'.", DiagnosticSeverity.Error));
                return false;
            }

            if (ReservedNames.Contains(rawName))
            {
                errors.Add(new AssemblyDiagnostic(lineNumber, $"Nome reservado não pode ser rótulo: '{rawName}'.", DiagnosticSeverity.Error));
                return false;
            }

            if (labels.ContainsKey(rawName) || defines.ContainsKey(rawName))
            {
                errors.Add(new AssemblyDiagnostic(lineNumber, $"Rótulo ou símbolo duplicado: '{rawName}'.", DiagnosticSeverity.Error));
                return false;
            }

            labels[rawName] = currentAddress;
            text = text[(colon + 1)..].Trim();
            if (text.Length == 0)
            {
                return true;
            }
        }
    }

    private static void SplitMnemonic(string text, out string mnemonic, out string rest)
    {
        int spaceIdx = text.IndexOfAny(new[] { ' ', '\t' });
        if (spaceIdx < 0)
        {
            mnemonic = text;
            rest = string.Empty;
        }
        else
        {
            mnemonic = text[..spaceIdx];
            rest = text[(spaceIdx + 1)..].Trim();
        }
    }

    /// <summary>
    /// Se a instrução anterior é um <c>PAGE n</c> escrito à mão (n literal ou .define), devolve n: o salto que vem depois dele
    /// já tem a página e o montador não insere outro PAGE (assim a desmontagem de um .hex grande volta a montar igual).
    /// </summary>
    private static int ManualPage(List<PendingInstruction> pending, int index, Dictionary<string, int> defines)
    {
        if (index == 0 || !pending[index - 1].Mnemonic.Equals("PAGE", StringComparison.OrdinalIgnoreCase))
        {
            return -1;
        }

        string operand = pending[index - 1].OperandsText.Trim();
        int page;
        bool known = defines.TryGetValue(operand, out page) || TryParseIntegerLiteral(operand, out page, out _);
        return known && page is >= 0 and <= 255 ? page : -1;
    }

    private static bool IsJump(string mnemonic) =>
        mnemonic.Equals("JMP", StringComparison.OrdinalIgnoreCase) || mnemonic.Equals("BRC", StringComparison.OrdinalIgnoreCase);

    private static bool TryAssembleInstruction(
        PendingInstruction inst,
        CpuVariant? variant,
        Dictionary<string, int> labels,
        Dictionary<string, int> defines,
        List<AssemblyDiagnostic> errors,
        List<AssemblyDiagnostic> warnings,
        int maxDirectAddress,
        bool paged,
        int manualPage,
        int[]? indexToAddress,
        out ushort word,
        out int jumpTarget)
    {
        word = 0;
        jumpTarget = -1; // só JMP/BRC devolvem o alvo completo (o PAGE vem do byte alto dele)
        int maxTarget = paged ? WwpuCpu.MaxProgramSize - 1 : 255;

        if (!Mnemonics.TryGetValue(inst.Mnemonic, out Opcode op))
        {
            errors.Add(new AssemblyDiagnostic(
                inst.Line,
                $"Instrução desconhecida: '{inst.Mnemonic}'.{Suggest(inst.Mnemonic, Mnemonics.Keys)}",
                DiagnosticSeverity.Error));
            return false;
        }

        if (!TrySplitOperands(inst.OperandsText, inst.Line, errors, out string[] ops))
        {
            return false;
        }

        switch (op)
        {
            case Opcode.Nop:
            case Opcode.Hlt:
                if (!ExpectCount(ops, 0, inst, errors))
                {
                    return false;
                }

                word = Isa.EncodeSimple(op);
                return true;

            case Opcode.Add:
            case Opcode.Sub:
            case Opcode.And:
            case Opcode.Or:
            case Opcode.Xor:
            case Opcode.Nand:
            case Opcode.Nor:
            case Opcode.Xnor:
                if (!ExpectCount(ops, 3, inst, errors))
                {
                    return false;
                }

                if (!TryParseRegister(ops[0], inst.Line, errors, out int a)
                    || !TryParseRegister(ops[1], inst.Line, errors, out int b)
                    || !TryParseRegister(ops[2], inst.Line, errors, out int d))
                {
                    return false;
                }

                word = Isa.EncodeAlu(op, a, b, d);
                return true;

            case Opcode.Adi:
            case Opcode.Sui:
            case Opcode.Ldi:
                if (!ExpectCount(ops, 2, inst, errors))
                {
                    return false;
                }

                if (!TryParseRegister(ops[0], inst.Line, errors, out int ra)
                    || !TryResolveValue(ops[1], 0, 255, true, inst.Line, labels, defines, errors, out int imm))
                {
                    return false;
                }

                word = Isa.EncodeImmediate(op, ra, imm);
                return true;

            case Opcode.Str:
            case Opcode.Lod:
                if (!ExpectCount(ops, 2, inst, errors))
                {
                    return false;
                }

                if (!TryParseRegister(ops[0], inst.Line, errors, out int rMem)
                    || !TryParseBracketedValue(ops[1], 0, maxDirectAddress, inst.Line, defines, errors, out int addr))
                {
                    return false;
                }

                word = Isa.EncodeMemory(op, rMem, addr);
                return true;

            case Opcode.In:
                if (!ExpectCount(ops, 2, inst, errors))
                {
                    return false;
                }

                if (!TryParsePort(ops[0], "IN", "Rd", 1, WwpuCpu.InputPortCount, inst.Line, defines, errors, out int inPort)
                    || !TryParseRegisterOrDigit(ops[1], inst.Line, errors, out int inDest))
                {
                    return false;
                }

                word = Isa.EncodeIn(inPort, inDest);
                return true;

            case Opcode.Out:
                if (!ExpectCount(ops, 2, inst, errors))
                {
                    return false;
                }

                if (!TryParsePort(ops[0], "OUT", "Rb", 1, WwpuCpu.OutputPortCount, inst.Line, defines, errors, out int outPort)
                    || !TryParseRegisterOrDigit(ops[1], inst.Line, errors, out int outSrc))
                {
                    return false;
                }

                word = Isa.EncodeOut(outPort, outSrc);
                return true;

            case Opcode.Mov:
                if (!ExpectCount(ops, 2, inst, errors))
                {
                    return false;
                }

                if (!TryParseRegister(ops[0], inst.Line, errors, out int src)
                    || !TryParseRegister(ops[1], inst.Line, errors, out int dst))
                {
                    return false;
                }

                word = Isa.EncodeMov(src, dst);
                return true;

            case Opcode.Jmp:
                if (!ExpectCount(ops, 1, inst, errors))
                {
                    return false;
                }

                if (!TryResolveValue(ops[0], 0, maxTarget, true, inst.Line, labels, defines, errors, out int jmpTarget))
                {
                    return false;
                }

                if (!CheckManualPage(inst, ops[0], jmpTarget, manualPage, labels, errors)
                    || !TryRemapNumericTarget(inst, ops[0], ref jmpTarget, manualPage, labels, indexToAddress, errors))
                {
                    return false;
                }

                jumpTarget = manualPage >= 0 ? -1 : jmpTarget; // com PAGE manual o PAGE automático não entra
                word = Isa.EncodeJmp(jmpTarget & 0xFF);
                return true;

            case Opcode.Brc:
                if (!ExpectCount(ops, 2, inst, errors))
                {
                    return false;
                }

                if (!BrcConditions.TryGetValue(ops[0], out int cond)
                    && !((defines.TryGetValue(ops[0], out cond) || TryParseIntegerLiteral(ops[0], out cond, out _))
                         && cond >= 1 && cond <= 6))
                {
                    errors.Add(new AssemblyDiagnostic(
                        inst.Line,
                        $"Condição BRC inválida: '{ops[0]}' (esperado 1..6 ou PF, NF, ZF, NZF, NOF, OF).{Suggest(ops[0], BrcConditions.Keys)}",
                        DiagnosticSeverity.Error));
                    return false;
                }

                if (!TryResolveValue(ops[1], 0, maxTarget, true, inst.Line, labels, defines, errors, out int brcTarget))
                {
                    return false;
                }

                if (!CheckManualPage(inst, ops[1], brcTarget, manualPage, labels, errors)
                    || !TryRemapNumericTarget(inst, ops[1], ref brcTarget, manualPage, labels, indexToAddress, errors))
                {
                    return false;
                }

                jumpTarget = manualPage >= 0 ? -1 : brcTarget;
                word = Isa.EncodeBrc(cond, brcTarget & 0xFF);
                return true;

            case Opcode.Cfg:
                if (!TryParseCfgValue(ops, inst.Line, labels, defines, errors, out int cfgValue))
                {
                    return false;
                }

                word = Isa.EncodeCfg(cfgValue);
                return true;

            case Opcode.Page:
            case Opcode.Bank:
                if (!ExpectCount(ops, 1, inst, errors))
                {
                    return false;
                }

                if (!TryResolveValue(ops[0], 0, 255, false, inst.Line, null, defines, errors, out int pageOrBank))
                {
                    return false;
                }

                word = op == Opcode.Page ? Isa.EncodePage(pageOrBank) : Isa.EncodeBank(pageOrBank);
                return true;

            case Opcode.Strx:
            case Opcode.Lodx:
                if (ops.Length != 1 && ops.Length != 2)
                {
                    errors.Add(new AssemblyDiagnostic(
                        inst.Line,
                        $"{inst.Mnemonic} espera 1 ou 2 operandos (recebido {ops.Length}).",
                        DiagnosticSeverity.Error));
                    return false;
                }

                if (!TryParseRegister(ops[0], inst.Line, errors, out int indRegA))
                {
                    return false;
                }

                int indRegB = 0;
                if (ops.Length == 2 && !TryParseBracketedRegister(ops[1], inst.Line, errors, out indRegB))
                {
                    return false;
                }

                if (variant.HasValue && variant.Value != CpuVariant.Network)
                {
                    warnings.Add(new AssemblyDiagnostic(
                        inst.Line,
                        $"{inst.Mnemonic} só é executada na variante Network (atual: {variant.Value}).",
                        DiagnosticSeverity.Warning));
                }

                word = Isa.EncodeIndirect(op, indRegA, indRegB);
                return true;

            default:
                errors.Add(new AssemblyDiagnostic(inst.Line, $"Instrução não suportada: '{inst.Mnemonic}'.", DiagnosticSeverity.Error));
                return false;
        }
    }

    /// <summary>
    /// Em programa com mais de 256 palavras os PAGE automáticos deslocam os endereços. Um alvo numérico (ou .define) sem PAGE manual
    /// continua sendo o número da instrução, como num programa curto, e vira o endereço novo; rótulos já foram refeitos.
    /// </summary>
    private static bool TryRemapNumericTarget(
        PendingInstruction inst,
        string token,
        ref int target,
        int manualPage,
        Dictionary<string, int> labels,
        int[]? indexToAddress,
        List<AssemblyDiagnostic> errors)
    {
        if (indexToAddress is null || manualPage >= 0 || labels.ContainsKey(token))
        {
            return true;
        }

        if (target >= indexToAddress.Length)
        {
            errors.Add(new AssemblyDiagnostic(
                inst.Line,
                $"Em um programa com mais de 256 palavras o alvo numérico é o número da instrução (0..{indexToAddress.Length - 1}); recebeu {target}. Use um rótulo para saltar para um lugar certo.",
                DiagnosticSeverity.Error));
            return false;
        }

        target = indexToAddress[target];
        return true;
    }

    /// <summary>Depois de um PAGE manual o alvo é o byte baixo: número até 255, ou rótulo da mesma página.</summary>
    private static bool CheckManualPage(
        PendingInstruction inst,
        string token,
        int target,
        int manualPage,
        Dictionary<string, int> labels,
        List<AssemblyDiagnostic> errors)
    {
        if (manualPage < 0)
        {
            return true;
        }

        bool isLabel = labels.ContainsKey(token);
        if (isLabel ? (target >> 8) != manualPage : target > 255)
        {
            errors.Add(new AssemblyDiagnostic(
                inst.Line,
                isLabel
                    ? $"O rótulo '{token}' está na página {target >> 8}, mas o PAGE logo antes escolhe a página {manualPage}."
                    : $"Depois de um PAGE o alvo é o byte baixo (0..255); recebido {target}.",
                DiagnosticSeverity.Error));
            return false;
        }

        return true;
    }

    private static bool TrySplitOperands(
        string operandsText,
        int lineNumber,
        List<AssemblyDiagnostic> errors,
        out string[] operands)
    {
        // Operandos separados por vírgula e/ou espaço; o conteúdo de [ ] é um token só (espaços dentro somem).
        List<string> tokens = new();
        System.Text.StringBuilder current = new();
        bool inBracket = false;
        bool lastWasComma = false;

        bool Flush()
        {
            if (current.Length == 0)
            {
                return false;
            }

            tokens.Add(current.ToString());
            current.Clear();
            lastWasComma = false;
            return true;
        }

        foreach (char c in operandsText)
        {
            if (inBracket)
            {
                inBracket = c != ']';
                if (!char.IsWhiteSpace(c))
                {
                    current.Append(c);
                }

                continue;
            }

            if (c == ',')
            {
                bool hadToken = Flush();
                if (lastWasComma || (!hadToken && tokens.Count == 0))
                {
                    return EmptyOperand(lineNumber, errors, out operands);
                }

                lastWasComma = true;
            }
            else if (char.IsWhiteSpace(c))
            {
                Flush();
            }
            else
            {
                inBracket = c == '[';
                current.Append(c);
            }
        }

        Flush();
        if (lastWasComma)
        {
            return EmptyOperand(lineNumber, errors, out operands);
        }

        operands = tokens.ToArray();
        return true;
    }

    private static bool EmptyOperand(int lineNumber, List<AssemblyDiagnostic> errors, out string[] operands)
    {
        errors.Add(new AssemblyDiagnostic(lineNumber, "Operando vazio ou vírgula extra.", DiagnosticSeverity.Error));
        operands = Array.Empty<string>();
        return false;
    }

    /// <summary>Porta de E/S vem primeiro (ordem dos campos). Um registrador no lugar da porta ganha dica.</summary>
    private static bool TryParsePort(
        string token,
        string mnemonic,
        string registerName,
        int min,
        int max,
        int lineNumber,
        Dictionary<string, int> defines,
        List<AssemblyDiagnostic> errors,
        out int port)
    {
        if (token.Length == 2 && (token[0] == 'R' || token[0] == 'r') && char.IsAsciiDigit(token[1]))
        {
            errors.Add(new AssemblyDiagnostic(
                lineNumber,
                $"{mnemonic} espera a porta primeiro: {mnemonic} porta, {registerName} (ex.: {mnemonic} 1, R2).",
                DiagnosticSeverity.Error));
            port = 0;
            return false;
        }

        return TryResolveValue(token, min, max, false, lineNumber, null, defines, errors, out port);
    }

    /// <summary>Registrador como R0..R7 ou, onde só cabe registrador (IN/OUT), apenas o dígito 0..7.</summary>
    private static bool TryParseRegisterOrDigit(string token, int lineNumber, List<AssemblyDiagnostic> errors, out int reg)
    {
        if (token.Length == 1 && token[0] >= '0' && token[0] <= '7')
        {
            reg = token[0] - '0';
            return true;
        }

        return TryParseRegister(token, lineNumber, errors, out reg);
    }

    private static bool ExpectCount(string[] ops, int expected, PendingInstruction inst, List<AssemblyDiagnostic> errors)
    {
        if (ops.Length == expected)
        {
            return true;
        }

        errors.Add(new AssemblyDiagnostic(
            inst.Line,
            $"{inst.Mnemonic} espera {expected} operando(s), mas recebeu {ops.Length}.",
            DiagnosticSeverity.Error));
        return false;
    }

    private static bool TryParseRegister(string token, int lineNumber, List<AssemblyDiagnostic> errors, out int reg)
    {
        if (token.Length == 2
            && (token[0] == 'R' || token[0] == 'r')
            && token[1] >= '0'
            && token[1] <= '7')
        {
            reg = token[1] - '0';
            return true;
        }

        errors.Add(new AssemblyDiagnostic(lineNumber, $"Registrador inválido: '{token}' (esperado R0..R7).", DiagnosticSeverity.Error));
        reg = 0;
        return false;
    }

    private static bool TryParseBracketedRegister(string token, int lineNumber, List<AssemblyDiagnostic> errors, out int reg)
    {
        if (token.Length < 3 || token[0] != '[' || token[^1] != ']')
        {
            errors.Add(new AssemblyDiagnostic(lineNumber, $"Registrador indireto deve estar entre colchetes: '{token}'.", DiagnosticSeverity.Error));
            reg = 0;
            return false;
        }

        string inner = token[1..^1].Trim();
        return TryParseRegister(inner, lineNumber, errors, out reg);
    }

    private static bool TryParseBracketedValue(
        string token,
        int min,
        int max,
        int lineNumber,
        Dictionary<string, int> defines,
        List<AssemblyDiagnostic> errors,
        out int value)
    {
        if (token.Length < 3 || token[0] != '[' || token[^1] != ']')
        {
            errors.Add(new AssemblyDiagnostic(lineNumber, $"Endereço de RAM deve estar entre colchetes, ex.: [5] (recebido '{token}').", DiagnosticSeverity.Error));
            value = 0;
            return false;
        }

        string inner = token[1..^1].Trim();
        return TryResolveValue(inner, min, max, false, lineNumber, null, defines, errors, out value);
    }

    /// <summary>
    /// CFG é um imediato de 8 bits: cada bit ligado liga um modo. Aceita número (decimal, 0x, 0b), constante .define, nomes de
    /// modos e combinações com "|" (ZeroReg|SafeMode, 0x01|0x40). Vários nomes soltos (ZeroReg, SafeMode) também se somam.
    /// </summary>
    private static bool TryParseCfgValue(
        string[] ops,
        int lineNumber,
        Dictionary<string, int>? labels,
        Dictionary<string, int> defines,
        List<AssemblyDiagnostic> errors,
        out int value)
    {
        value = 0;
        if (ops.Length == 0)
        {
            errors.Add(new AssemblyDiagnostic(lineNumber,
                "CFG espera um valor: um imediato de 8 bits em que cada bit liga um modo (ex.: CFG ZeroReg|SafeMode ou CFG 0x41; CFG 0 desliga todos).",
                DiagnosticSeverity.Error));
            return false;
        }

        List<string> groups = GroupAroundPipes(ops);
        bool allNames = groups.SelectMany(g => g.Split('|', StringSplitOptions.RemoveEmptyEntries)).All(p => CfgModes.ContainsKey(p.Trim()));
        if (groups.Count > 1 && !allNames)
        {
            string hint = "";
            if (groups.Count == 2 && (groups[1] == "0" || groups[1] == "1")
                && (CfgModes.TryGetValue(groups[0], out int oldBit) || (TryParseIntegerLiteral(groups[0], out oldBit, out _) && oldBit is >= 0 and <= 7)))
            {
                hint = groups[1] == "1"
                    ? $" Para ligar só esse modo escreva CFG {CfgBits.Format(1 << oldBit)}."
                    : " Para desligar todos escreva CFG 0 (para manter outros ligados, liste só os que devem ficar ligados).";
            }

            errors.Add(new AssemblyDiagnostic(lineNumber,
                "CFG não tem mais a forma \"modo, estado\": ele recebe um único imediato de 8 bits, em que cada bit ligado liga um modo e o resto desliga " +
                $"(ex.: CFG ZeroReg|SafeMode ou CFG 0x41; CFG 0 desliga todos).{hint}",
                DiagnosticSeverity.Error));
            return false;
        }

        foreach (string group in groups)
        {
            foreach (string raw in group.Split('|', StringSplitOptions.RemoveEmptyEntries))
            {
                string part = raw.Trim();
                if (CfgModes.TryGetValue(part, out int bit))
                {
                    value |= 1 << bit;
                }
                else if (IsValidIdentifier(part) && !defines.ContainsKey(part))
                {
                    errors.Add(new AssemblyDiagnostic(lineNumber, $"Modo CFG inválido: '{part}'.{Suggest(part, CfgModes.Keys)}", DiagnosticSeverity.Error));
                    return false;
                }
                else if (TryResolveValue(part, 0, 255, false, lineNumber, labels, defines, errors, out int numeric))
                {
                    value |= numeric;
                }
                else
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>Junta os operandos separados por espaço em volta de "|" (ZeroReg | SafeMode vira um grupo só).</summary>
    private static List<string> GroupAroundPipes(string[] ops)
    {
        List<string> groups = new();
        bool glue = false;
        foreach (string op in ops)
        {
            if (groups.Count > 0 && (glue || op.StartsWith('|')))
            {
                groups[^1] += op;
            }
            else
            {
                groups.Add(op);
            }

            glue = op.EndsWith('|');
        }

        return groups;
    }

    private static bool TryResolveValue(
        string token,
        int min,
        int max,
        bool allowLabels,
        int lineNumber,
        Dictionary<string, int>? labels,
        Dictionary<string, int> defines,
        List<AssemblyDiagnostic> errors,
        out int value)
    {
        if (defines.TryGetValue(token, out int defVal))
        {
            value = defVal;
        }
        else if (allowLabels && labels is not null && labels.TryGetValue(token, out int labelAddr))
        {
            value = labelAddr;
        }
        else if (!TryParseIntegerLiteral(token, out value, out string literalError))
        {
            string msg = IsValidIdentifier(token)
                ? $"Símbolo ou rótulo indefinido: '{token}'.{Suggest(token, SymbolNames(allowLabels ? labels : null, defines))}"
                : literalError;
            errors.Add(new AssemblyDiagnostic(lineNumber, msg, DiagnosticSeverity.Error));
            value = 0;
            return false;
        }

        if (value < min || value > max)
        {
            errors.Add(new AssemblyDiagnostic(lineNumber, $"Valor '{token}'{(token == value.ToString(CultureInfo.InvariantCulture) ? string.Empty : $" (= {value})")} fora do intervalo permitido ({min}..{max}).", DiagnosticSeverity.Error));
            value = 0;
            return false;
        }

        return true;
    }

    private static bool TryParseIntegerLiteral(string token, out int value, out string error)
    {
        value = 0;
        error = $"Número inválido: '{token}'.";
        if (string.IsNullOrEmpty(token))
        {
            return false;
        }

        if (token[0] == '-')
        {
            error = $"Números negativos não são suportados: '{token}'.";
            return false;
        }

        if (token.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            string digits = token[2..];
            if (!TryStripUnderscores(digits, out string clean)
                || clean.Length > 8
                || !long.TryParse(clean, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out long hexVal)
                || hexVal > int.MaxValue)
            {
                return false;
            }

            value = (int)hexVal;
            return true;
        }

        if (token.StartsWith("0b", StringComparison.OrdinalIgnoreCase))
        {
            string digits = token[2..];
            if (!TryStripUnderscores(digits, out string clean))
            {
                return false;
            }

            long acc = 0;
            for (int i = 0; i < clean.Length; i++)
            {
                char c = clean[i];
                if (c != '0' && c != '1')
                {
                    return false;
                }

                acc = (acc << 1) | (uint)(c - '0');
                if (acc > int.MaxValue)
                {
                    error = $"Literal binário muito grande: '{token}'.";
                    return false;
                }
            }

            value = (int)acc;
            return true;
        }

        if (!TryStripUnderscores(token, out string decClean) || !int.TryParse(decClean, NumberStyles.None, CultureInfo.InvariantCulture, out value))
        {
            return false;
        }

        return true;
    }

    private static bool TryStripUnderscores(string raw, out string clean)
    {
        clean = string.Empty;
        if (raw.Length == 0 || raw[0] == '_' || raw[^1] == '_')
        {
            return false;
        }

        Span<char> buffer = raw.Length <= 64 ? stackalloc char[raw.Length] : new char[raw.Length];
        int len = 0;
        bool prevUnderscore = false;
        for (int i = 0; i < raw.Length; i++)
        {
            char c = raw[i];
            if (c == '_')
            {
                if (prevUnderscore)
                {
                    return false;
                }

                prevUnderscore = true;
                continue;
            }

            prevUnderscore = false;
            buffer[len++] = c;
        }

        if (len == 0)
        {
            return false;
        }

        clean = new string(buffer[..len]);
        return true;
    }

    private static bool IsValidIdentifier(string name)
    {
        if (name.Length == 0 || !(char.IsAsciiLetter(name[0]) || name[0] == '_'))
        {
            return false;
        }

        for (int i = 1; i < name.Length; i++)
        {
            char c = name[i];
            if (!(char.IsAsciiLetterOrDigit(c) || c == '_'))
            {
                return false;
            }
        }

        return true;
    }
}
