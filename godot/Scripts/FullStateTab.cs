using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Godot;
using Wwpu.Core;

namespace Wwpu.GodotApp;

/// <summary>
/// Aba "Estado completo": tabela única com todos os elementos da CPU
/// (nome, dec, hex, bin, mudou/lido), com botão para copiar como texto.
/// </summary>
public partial class FullStateTab : VBoxContainer
{
    private sealed record StateRow(string Name, string Dec, string Hex, string Bin, string Status, Color? Highlight);

    private SimulatorHost _host = null!;
    private CheckBox _includeRamCheck = null!;
    private Label _copyFeedbackLabel = null!;
    private Tree _tree = null!;
    private readonly List<StateRow> _currentRows = new List<StateRow>();

    public void Initialize(SimulatorHost host)
    {
        _host = host;
        Name = "Estado completo";
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        AddThemeConstantOverride("separation", 6);

        HBoxContainer toolbar = new HBoxContainer();
        toolbar.AddThemeConstantOverride("separation", 8);

        Button copyBtn = new Button { Text = "Copiar como texto" };
        copyBtn.Pressed += OnCopyPressed;

        _includeRamCheck = new CheckBox { Text = "Incluir RAM (128 bytes)", ButtonPressed = true };
        _includeRamCheck.Toggled += _ => RefreshView();

        _copyFeedbackLabel = new Label { Text = string.Empty, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _copyFeedbackLabel.AddThemeColorOverride("font_color", UiThemeFactory.AccentWriteGreen);

        toolbar.AddChild(copyBtn);
        toolbar.AddChild(_includeRamCheck);
        toolbar.AddChild(_copyFeedbackLabel);
        AddChild(toolbar);

        _tree = new Tree
        {
            AccessibilityName = "Estado completo",
            Columns = 5,
            ColumnTitlesVisible = true,
            HideRoot = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        _tree.SetColumnTitle(0, "Elemento");
        _tree.SetColumnCustomMinimumWidth(0, 150);
        _tree.SetColumnExpand(0, true);

        _tree.SetColumnTitle(1, "Dec");
        _tree.SetColumnCustomMinimumWidth(1, 70);
        _tree.SetColumnExpand(1, false);

        _tree.SetColumnTitle(2, "Hex");
        _tree.SetColumnCustomMinimumWidth(2, 70);
        _tree.SetColumnExpand(2, false);

        _tree.SetColumnTitle(3, "Binário");
        _tree.SetColumnCustomMinimumWidth(3, 130);
        _tree.SetColumnExpand(3, true);

        _tree.SetColumnTitle(4, "Mudou?");
        _tree.SetColumnCustomMinimumWidth(4, 96);
        _tree.SetColumnExpand(4, false);

        AddChild(_tree);
    }

    public void RefreshView()
    {
        CpuSnapshot snap = _host.Cpu.Snapshot();
        CpuSnapshot? prev = _host.PreviousSnapshot;
        StepTrace? last = _host.LastTrace;
        _copyFeedbackLabel.Text = string.Empty;

        _currentRows.Clear();

        ushort word = snap.ProgramMemory[snap.Pc];
        bool pcChanged = prev is not null && prev.Pc != snap.Pc;
        _currentRows.Add(ByteRow("PC", (byte)(snap.Pc & 0xFF), pcChanged ? "SIM" : "não", pcChanged ? UiThemeFactory.AccentWriteGreen : null));
        if (snap.ProgramMemory.Length > WwpuCpu.ProgramSize || snap.Page != 0)
        {
            _currentRows.Add(ByteRow("PAGE", snap.Page, snap.ProgramMemory.Length > WwpuCpu.ProgramSize ? $"PC completo = {snap.Pc}" : "-", null));
        }

        if (snap.Ram.Length > 128 || snap.Bank != 0)
        {
            _currentRows.Add(ByteRow("BANK", snap.Bank, $"RAM de {snap.Ram.Length} bytes", null));
        }

        _currentRows.Add(new StateRow(
            "Palavra(PC)",
            word.ToString(CultureInfo.InvariantCulture),
            $"0x{word:X4}",
            NumberFormatter.FormatBinary16(word),
            Disassembler.Disassemble(word, _host.GetReverseLabels()),
            null));

        bool haltChanged = prev is not null && prev.Halted != snap.Halted;
        _currentRows.Add(new StateRow("Halted", snap.Halted ? "1" : "0", snap.Halted ? "0x01" : "0x00", snap.Halted ? "1" : "0", haltChanged ? "SIM" : "não", haltChanged ? UiThemeFactory.AccentWarnAmber : null));
        _currentRows.Add(new StateRow("Ciclos", snap.Cycles.ToString(CultureInfo.InvariantCulture), $"0x{snap.Cycles:X}", "-", last is { Executed: true } ? "+1" : "não", null));
        _currentRows.Add(new StateRow("Instruções", snap.Instructions.ToString(CultureInfo.InvariantCulture), $"0x{snap.Instructions:X}", "-", last is { Executed: true } ? "+1" : "não", null));

        // Flags
        bool flagsUpdated = last?.Alu is { FlagsUpdated: true };
        AddFlagRow("Flag OF", snap.Flags.Of, prev?.Flags.Of, flagsUpdated);
        AddFlagRow("Flag !OF", snap.Flags.NotOf, prev?.Flags.NotOf, flagsUpdated);
        AddFlagRow("Flag ZF", snap.Flags.Zf, prev?.Flags.Zf, flagsUpdated);
        AddFlagRow("Flag !ZF", snap.Flags.NotZf, prev?.Flags.NotZf, flagsUpdated);
        AddFlagRow("Flag PF", snap.Flags.Pf, prev?.Flags.Pf, flagsUpdated);
        AddFlagRow("Flag NF", snap.Flags.Nf, prev?.Flags.Nf, flagsUpdated);

        // CFG + 8 bits
        bool cfgChanged = prev is not null && prev.Cfg != snap.Cfg;
        _currentRows.Add(ByteRow("CFG (vetor)", snap.Cfg, cfgChanged ? "SIM" : "não", cfgChanged ? UiThemeFactory.AccentWriteGreen : null));
        for (int bit = 0; bit < 8; bit++)
        {
            bool curBit = (snap.Cfg & (1 << bit)) != 0;
            bool bitChanged = prev is not null && (((prev.Cfg ^ snap.Cfg) & (1 << bit)) != 0);
            _currentRows.Add(new StateRow(
                $"CFG.{bit} ({(CfgMode)bit})",
                curBit ? "1" : "0",
                curBit ? "0x01" : "0x00",
                curBit ? "1" : "0",
                bitChanged ? "SIM" : "não",
                bitChanged ? UiThemeFactory.AccentWriteGreen : null));
        }

        // Registradores R0..R7
        for (int r = 0; r < WwpuCpu.RegisterCount; r++)
        {
            bool written = last?.RegisterWrite is { Index: var wi, Applied: true, R0Latched: var r0L }
                && (wi == r || (r == 0 && r0L));
            bool read = false;
            if (last is not null)
            {
                foreach (RegisterRead rr in last.RegisterReads)
                {
                    if (rr.Index == r) { read = true; break; }
                }
            }

            string status = written ? "ESCRITO" : (read ? "LIDO" : "não");
            Color? hi = written ? UiThemeFactory.AccentWriteGreen : (read ? UiThemeFactory.AccentReadBlue : null);
            _currentRows.Add(ByteRow($"R{r}", snap.Registers[r], status, hi));
        }

        // IN 1..5 e OUT 1..6 (sempre índice 1-based)
        for (int p = 1; p <= WwpuCpu.InputPortCount; p++)
        {
            bool read = last?.Port is { Direction: PortDirection.Input, Valid: true } lp && lp.Port == p;
            _currentRows.Add(ByteRow($"IN {p}", snap.Inputs[p], read ? "LIDO" : "não", read ? UiThemeFactory.AccentReadBlue : null));
        }

        for (int p = 1; p <= WwpuCpu.OutputPortCount; p++)
        {
            bool written = last?.Port is { Direction: PortDirection.Output, Valid: true } lp && lp.Port == p;
            _currentRows.Add(ByteRow($"OUT {p}", snap.Outputs[p], written ? "ESCRITO" : "não", written ? UiThemeFactory.AccentWriteGreen : null));
        }

        // GPU / Rede contextual
        if (_host.Cpu.Options.Variant == CpuVariant.Gpu)
        {
            _currentRows.Add(ByteRow("GPU x0 (OUT3&F)", (byte)(snap.Outputs[3] & 0xF), "-", null));
            _currentRows.Add(ByteRow("GPU y0 (OUT5&F)", (byte)(snap.Outputs[5] & 0xF), "-", null));
            _currentRows.Add(ByteRow("GPU x1 (OUT2&F)", (byte)(snap.Outputs[2] & 0xF), "-", null));
            _currentRows.Add(ByteRow("GPU y1 (OUT4&F)", (byte)(snap.Outputs[4] & 0xF), "-", null));
            _currentRows.Add(ByteRow("GPU cmd (OUT6&F)", (byte)(snap.Outputs[6] & 0xF), _host.Cpu.Gpu.LastEvent?.Name ?? "-", last?.Gpu is not null ? UiThemeFactory.AccentWriteGreen : null));
            _currentRows.Add(ByteRow("GPU ret (IN1)", snap.Inputs[1], "-", last?.Gpu?.ReturnValue.HasValue == true ? UiThemeFactory.AccentWriteGreen : null));
        }
        else if (_host.Cpu.Options.Variant == CpuVariant.Network)
        {
            _currentRows.Add(ByteRow("Rede OUT1 (controle)", snap.Outputs[1], "-", null));
            _currentRows.Add(ByteRow("Rede OUT2 (dado)", snap.Outputs[2], "-", null));
            _currentRows.Add(ByteRow("Rede OUT3 (IP)", snap.Outputs[3], "-", null));
            _currentRows.Add(ByteRow("Rede OUT6 (&7F)", (byte)(snap.Outputs[6] & 0x7F), _host.Cpu.Options.IndirectMode.ToString(), null));
            _currentRows.Add(ByteRow("Rede IN1 (usuário)", snap.Inputs[1], "-", null));
            _currentRows.Add(ByteRow("Rede IN2 (rede)", snap.Inputs[2], "-", null));
        }

        // RAM: com 128 bytes a RAM inteira; com mais, a janela de 256 bytes do banco atual da CPU (BANK)
        if (_includeRamCheck.ButtonPressed)
        {
            RamAccess? lastRam = last?.Ram;
            int windowStart = snap.Ram.Length <= 256 ? 0 : (snap.Bank * 256) & (snap.Ram.Length - 1);
            int windowEnd = Math.Min(snap.Ram.Length, windowStart + 256);
            for (int addr = windowStart; addr < windowEnd; addr++)
            {
                bool isWritten = lastRam is { Kind: RamAccessKind.Write, Applied: true } && lastRam.Address == addr;
                bool isRead = lastRam is { Kind: RamAccessKind.Read } && lastRam.Address == addr;
                string status = isWritten ? "ESCRITO" : (isRead ? "LIDO" : "não");
                Color? hi = isWritten ? UiThemeFactory.AccentWriteGreen : (isRead ? UiThemeFactory.AccentReadBlue : null);
                _currentRows.Add(ByteRow(snap.Ram.Length > 256 ? $"RAM[0x{addr:X4}]" : $"RAM[0x{addr:X2}]", snap.Ram[addr], status, hi));
            }
        }

        // Renderiza na Tree
        _tree.Clear();
        TreeItem root = _tree.CreateItem();
        foreach (StateRow row in _currentRows)
        {
            TreeItem item = _tree.CreateItem(root);
            item.SetText(0, row.Name);
            item.SetText(1, row.Dec);
            item.SetText(2, row.Hex);
            item.SetText(3, row.Bin);
            item.SetText(4, row.Status);

            if (row.Highlight.HasValue)
            {
                Color c = row.Highlight.Value;
                for (int col = 0; col < 5; col++)
                {
                    item.SetCustomColor(col, c);
                    item.SetCustomBgColor(col, new Color(c.R, c.G, c.B, 0.14f));
                }
            }
        }
    }

    private void AddFlagRow(string name, bool current, bool? previous, bool aluUpdated)
    {
        bool changed = previous.HasValue && previous.Value != current;
        string status = changed ? "MUDOU" : (aluUpdated ? "atualizado" : "não");
        Color? hi = changed ? UiThemeFactory.AccentWriteGreen : (aluUpdated ? UiThemeFactory.AccentReadBlue : null);
        _currentRows.Add(new StateRow(name, current ? "1" : "0", current ? "0x01" : "0x00", current ? "1" : "0", status, hi));
    }

    private static StateRow ByteRow(string name, byte value, string status, Color? highlight) =>
        new StateRow(
            name,
            value.ToString(CultureInfo.InvariantCulture),
            $"0x{value:X2}",
            NumberFormatter.FormatBinary8(value),
            status,
            highlight);

    private void OnCopyPressed()
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("Elemento\tDec\tHex\tBinario\tMudou");
        foreach (StateRow row in _currentRows)
        {
            sb.Append(row.Name).Append('\t')
              .Append(row.Dec).Append('\t')
              .Append(row.Hex).Append('\t')
              .Append(row.Bin).Append('\t')
              .AppendLine(row.Status);
        }

        DisplayServer.ClipboardSet(sb.ToString());
        _copyFeedbackLabel.Text = $"Copiado ({_currentRows.Count} linhas)!";
    }
}
