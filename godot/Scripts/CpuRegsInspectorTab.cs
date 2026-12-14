using System;
using Godot;
using Wwpu.Core;

namespace Wwpu.GodotApp;

/// <summary>
/// Aba central "CPU &amp; Regs": CPU interna (PC, palavra 16b colorida, ciclos/Hz),
/// Flags (LEDs + última ALU + aviso FlagsLock), Registradores R0–R7 (Ra/Rb/Rd) e CFG (modo bancada).
/// </summary>
public partial class CpuRegsInspectorTab : ScrollContainer
{
    private SimulatorHost _host = null!;
    private bool _isRunning;
    private NumberBase _base = NumberBase.Hexadecimal;
    private double _effectiveHz;

    // CPU Interna
    private Label _pcLabel = null!;
    private Label _stateLabel = null!;
    private Label _countersLabel = null!;
    private Label _mnemonicLabel = null!;
    private RichTextLabel _wordBitsLabel = null!;

    // Flags & ALU
    private readonly PanelContainer[] _flagPanels = new PanelContainer[6];
    private readonly Label[] _flagValueLabels = new Label[6];
    private Label _flagsLockWarnLabel = null!;
    private Label _aluDetailLabel = null!;

    // Registradores R0..R7
    private readonly PanelContainer[] _regPanels = new PanelContainer[WwpuCpu.RegisterCount];
    private readonly Label[] _regValueLabels = new Label[WwpuCpu.RegisterCount];
    private readonly Label[] _regRoleLabels = new Label[WwpuCpu.RegisterCount];
    private Label _r0StateLabel = null!;

    // CFG
    private CheckBox _benchModeCheck = null!;
    private readonly CheckBox[] _cfgChecks = new CheckBox[8];
    private bool _updatingCfgUi;

    public void Initialize(SimulatorHost host)
    {
        _host = host;
        Name = "CPU & Regs";
        FollowFocus = true;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;

        VBoxContainer root = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        root.AddThemeConstantOverride("separation", 8);
        AddChild(root);

        root.AddChild(BuildCpuSection());
        root.AddChild(BuildFlagsSection());
        root.AddChild(BuildRegistersSection());
        root.AddChild(BuildCfgSection());
    }

    public void RefreshView(NumberBase numberBase, bool isRunning, double effectiveHz)
    {
        _base = numberBase;
        _isRunning = isRunning;
        _effectiveHz = effectiveHz;

        CpuSnapshot snap = _host.Cpu.Snapshot();
        StepTrace? last = _host.LastTrace;
        RefreshCpuSection(snap);
        RefreshFlagsSection(snap, last);
        RefreshRegistersSection(snap, last);
        RefreshCfgSection(snap, last);
    }

    private VBoxContainer BuildCpuSection()
    {
        VBoxContainer body = CreateCollapsibleSection("CPU Interna", UiThemeFactory.AccentReadBlue, out VBoxContainer container);

        HBoxContainer rowTop = new HBoxContainer();
        rowTop.AddThemeConstantOverride("separation", 12);
        _pcLabel = new Label();
        _stateLabel = new Label();
        rowTop.AddChild(_pcLabel);
        rowTop.AddChild(_stateLabel);
        body.AddChild(rowTop);

        _countersLabel = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _countersLabel.AddThemeColorOverride("font_color", UiThemeFactory.TextMuted);
        body.AddChild(_countersLabel);

        _mnemonicLabel = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(_mnemonicLabel);

        _wordBitsLabel = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            ScrollActive = false
        };
        body.AddChild(_wordBitsLabel);

        Label legend = new Label
        {
            Text = "Campos: [15:11]=opcode (azul) | [10:8]=A/porta/cond/modo (ciano) | [7:5]=B (laranja) | [4:2]=D (verde) | imm/addr (amarelo)"
        };
        legend.AddThemeColorOverride("font_color", UiThemeFactory.TextMuted);
        legend.AddThemeFontSizeOverride("font_size", 11);
        legend.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        body.AddChild(legend);

        return container;
    }

    private VBoxContainer BuildFlagsSection()
    {
        VBoxContainer body = CreateCollapsibleSection("Flags e Última ALU", UiThemeFactory.AccentWarnAmber, out VBoxContainer container);

        HBoxContainer ledRow = new HBoxContainer();
        ledRow.AddThemeConstantOverride("separation", 6);
        string[] names = new string[] { "OF", "!OF", "ZF", "!ZF", "PF", "NF" };
        for (int i = 0; i < 6; i++)
        {
            PanelContainer led = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            VBoxContainer col = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            Label nameLbl = new Label { Text = names[i], HorizontalAlignment = HorizontalAlignment.Center };
            nameLbl.AddThemeFontSizeOverride("font_size", 11);
            nameLbl.AddThemeColorOverride("font_color", UiThemeFactory.TextMuted);
            Label valLbl = new Label { Text = "0", HorizontalAlignment = HorizontalAlignment.Center };
            col.AddChild(nameLbl);
            col.AddChild(valLbl);
            led.AddChild(col);
            ledRow.AddChild(led);

            _flagPanels[i] = led;
            _flagValueLabels[i] = valLbl;
        }

        body.AddChild(ledRow);

        _flagsLockWarnLabel = new Label
        {
            Visible = false,
            Text = "AVISO: FlagsLock ativo — instruções ALU não atualizam os flags armazenados."
        };
        _flagsLockWarnLabel.AddThemeColorOverride("font_color", UiThemeFactory.AccentWarnAmber);
        _flagsLockWarnLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        body.AddChild(_flagsLockWarnLabel);

        _aluDetailLabel = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(_aluDetailLabel);

        return container;
    }

    private VBoxContainer BuildRegistersSection()
    {
        VBoxContainer body = CreateCollapsibleSection("Registradores (R0–R7)", UiThemeFactory.AccentWriteGreen, out VBoxContainer container);

        _r0StateLabel = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _r0StateLabel.AddThemeFontSizeOverride("font_size", 11);
        body.AddChild(_r0StateLabel);

        GridContainer grid = new GridContainer
        {
            Columns = 2,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        grid.AddThemeConstantOverride("h_separation", 8);
        grid.AddThemeConstantOverride("v_separation", 4);

        for (int r = 0; r < WwpuCpu.RegisterCount; r++)
        {
            PanelContainer cell = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            HBoxContainer row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 6);

            Label nameLbl = new Label { Text = $"R{r}", CustomMinimumSize = new Vector2(28, 0) };
            Label valLbl = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            Label roleLbl = new Label { HorizontalAlignment = HorizontalAlignment.Right };
            roleLbl.AddThemeFontSizeOverride("font_size", 11);

            row.AddChild(nameLbl);
            row.AddChild(valLbl);
            row.AddChild(roleLbl);
            cell.AddChild(row);
            grid.AddChild(cell);

            _regPanels[r] = cell;
            _regValueLabels[r] = valLbl;
            _regRoleLabels[r] = roleLbl;
        }

        body.AddChild(grid);
        return container;
    }

    private VBoxContainer BuildCfgSection()
    {
        VBoxContainer body = CreateCollapsibleSection("CFG (Modos de Configuração)", UiThemeFactory.TextPrimary, out VBoxContainer container);

        _benchModeCheck = new CheckBox { Text = "Modo bancada (editar CFG em pausa)" };
        _benchModeCheck.Toggled += _ => RefreshCfgEditability();
        body.AddChild(_benchModeCheck);

        GridContainer grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 10);
        grid.AddThemeConstantOverride("v_separation", 2);

        string[] labels = new string[]
        {
            "0: ZeroReg",
            "1: FlagsLock",
            "2: Debug",
            "3: RomMode",
            "4: IgnoreJMPs",
            "5: RCWCRAM",
            "6: SafeMode",
            "7: Reserved"
        };

        for (int bit = 0; bit < 8; bit++)
        {
            int capturedBit = bit;
            CheckBox cb = new CheckBox
            {
                Text = labels[bit],
                Disabled = true
            };
            if (capturedBit < 7)
            {
                cb.Toggled += pressed =>
                {
                    if (_updatingCfgUi)
                    {
                        return;
                    }

                    _host.SetBenchCfg((CfgMode)capturedBit, pressed);
                };
            }

            grid.AddChild(cb);
            _cfgChecks[bit] = cb;
        }

        body.AddChild(grid);
        return container;
    }

    private static VBoxContainer CreateCollapsibleSection(string title, Color titleColor, out VBoxContainer outerContainer)
    {
        outerContainer = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        outerContainer.AddThemeConstantOverride("separation", 4);

        PanelContainer frame = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        VBoxContainer frameCol = new VBoxContainer();
        frameCol.AddThemeConstantOverride("separation", 6);
        frame.AddChild(frameCol);

        Button toggleBtn = new Button
        {
            Text = $"▼ {title}",
            Alignment = HorizontalAlignment.Left
        };
        toggleBtn.AddThemeColorOverride("font_color", titleColor);
        frameCol.AddChild(toggleBtn);

        VBoxContainer body = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 4);
        frameCol.AddChild(body);

        toggleBtn.Pressed += () =>
        {
            body.Visible = !body.Visible;
            toggleBtn.Text = (body.Visible ? "▼ " : "▶ ") + title;
        };

        outerContainer.AddChild(frame);
        return body;
    }

    private void RefreshCpuSection(CpuSnapshot snap)
    {
        ushort word = snap.ProgramMemory[snap.Pc];
        DecodedInstruction decoded = Isa.Decode(word);
        string disasm = Disassembler.Disassemble(decoded, _host.GetReverseLabels());

        _pcLabel.Text = $"PC: {NumberFormatter.FormatByte(snap.Pc, _base)} (0x{snap.Pc:X2})";
        _stateLabel.Text = snap.Halted ? "Estado: HALT (HLT)" : (_isRunning ? "Estado: Executando" : "Estado: Pausada");
        _stateLabel.AddThemeColorOverride("font_color", snap.Halted ? UiThemeFactory.AccentWarnAmber : UiThemeFactory.TextPrimary);

        string hzText = _effectiveHz > 0.0 ? $"{_effectiveHz:0.0} Hz" : "0 Hz";
        _countersLabel.Text = $"Ciclos: {snap.Cycles} | Instruções: {snap.Instructions} | Efetivo: {hzText}";
        _mnemonicLabel.Text = $"Decodificada: {disasm}   (0x{word:X4})";
        _wordBitsLabel.Text = $"Palavra 16b: {FormatColoredInstructionBits(word, decoded)}";
    }

    private void RefreshFlagsSection(CpuSnapshot snap, StepTrace? last)
    {
        bool[] values = new bool[]
        {
            snap.Flags.Of,
            snap.Flags.NotOf,
            snap.Flags.Zf,
            snap.Flags.NotZf,
            snap.Flags.Pf,
            snap.Flags.Nf
        };
        bool updated = last?.Alu is { FlagsUpdated: true };

        for (int i = 0; i < 6; i++)
        {
            _flagValueLabels[i].Text = values[i] ? "1" : "0";
            Color color = updated
                ? UiThemeFactory.AccentWriteGreen
                : (values[i] ? UiThemeFactory.AccentWarnAmber : UiThemeFactory.TextMuted);
            _flagValueLabels[i].AddThemeColorOverride("font_color", color);
        }

        _flagsLockWarnLabel.Visible = CfgBits.IsOn(snap.Cfg, CfgMode.FlagsLock);

        StepTrace? aluStep = _host.LastAluTrace;
        if (aluStep?.Alu is AluTrace alu)
        {
            string destText = aluStep.RegisterWrite is { Index: var idx, Applied: var applied }
                ? (applied ? $"R{idx}" : $"R{idx} (ignorado por ZeroReg)")
                : "-";
            string satText = alu.Saturated ? " [SATURADO SafeMode]" : string.Empty;
            _aluDetailLabel.Text =
                $"Última ALU (#{aluStep.Cycle} {alu.Operation}): A={NumberFormatter.FormatByte(alu.InputA, _base)}, " +
                $"B={NumberFormatter.FormatByte(alu.InputB, _base)}, " +
                $"q(9b)={NumberFormatter.FormatBinary9(alu.RawResult)}, " +
                $"r={NumberFormatter.FormatByte(alu.ByteResult, _base)}, " +
                $"gravado={NumberFormatter.FormatByte(alu.WrittenByte, _base)}{satText}, destino={destText}";
        }
        else
        {
            _aluDetailLabel.Text = "Última ALU: nenhuma operação executada desde o Reset.";
        }
    }

    private void RefreshRegistersSection(CpuSnapshot snap, StepTrace? last)
    {
        bool zeroReg = CfgBits.IsOn(snap.Cfg, CfgMode.ZeroReg);
        _r0StateLabel.Text = zeroReg
            ? $"Estado de R0: ZeroReg ATIVO (leitura=0, byte guardado={NumberFormatter.FormatByte(snap.Registers[0], _base)})"
            : "Estado de R0: Normal (leitura/escrita comum)";
        _r0StateLabel.AddThemeColorOverride("font_color", zeroReg ? UiThemeFactory.AccentWarnAmber : UiThemeFactory.TextMuted);

        (int? ra, int? rb, int? rd) = GetInstructionRoles(last);
        for (int r = 0; r < WwpuCpu.RegisterCount; r++)
        {
            byte raw = snap.Registers[r];
            string formatted = _base == NumberBase.Hexadecimal
                ? $"{NumberFormatter.FormatByte(raw, _base)} ({raw})"
                : $"{NumberFormatter.FormatByte(raw, _base)} (0x{raw:X2})";
            _regValueLabels[r].Text = formatted;

            string roles = string.Empty;
            if (ra == r) roles += "[Ra]";
            if (rb == r) roles += "[Rb]";
            if (rd == r) roles += "[Rd]";
            _regRoleLabels[r].Text = roles;

            bool isWritten = last?.RegisterWrite is { Index: var wi, Applied: var wa, R0Latched: var r0L }
                && ((wi == r && wa) || (r == 0 && r0L));
            bool isWriteBlocked = last?.RegisterWrite is { Index: var wbi, Applied: false } && wbi == r;
            bool isRead = false;
            if (last is not null)
            {
                foreach (RegisterRead rr in last.RegisterReads)
                {
                    if (rr.Index == r)
                    {
                        isRead = true;
                        break;
                    }
                }
            }

            Color textColor = UiThemeFactory.TextPrimary;
            if (isWritten) textColor = UiThemeFactory.AccentWriteGreen;
            else if (isWriteBlocked) textColor = UiThemeFactory.AccentWarnAmber;
            else if (isRead) textColor = UiThemeFactory.AccentReadBlue;

            _regValueLabels[r].AddThemeColorOverride("font_color", textColor);
            _regRoleLabels[r].AddThemeColorOverride("font_color", textColor);
        }
    }

    private void RefreshCfgSection(CpuSnapshot snap, StepTrace? last)
    {
        _updatingCfgUi = true;
        try
        {
            byte diff = last is not null ? (byte)(last.CfgBefore ^ last.CfgAfter) : (byte)0;
            for (int bit = 0; bit < 8; bit++)
            {
                bool on = (snap.Cfg & (1 << bit)) != 0;
                _cfgChecks[bit].ButtonPressed = on;
                bool changed = (diff & (1 << bit)) != 0;
                Color c = changed ? UiThemeFactory.AccentWriteGreen : (on ? UiThemeFactory.AccentWarnAmber : UiThemeFactory.TextPrimary);
                _cfgChecks[bit].AddThemeColorOverride("font_color", c);
            }

            RefreshCfgEditability();
        }
        finally
        {
            _updatingCfgUi = false;
        }
    }

    private void RefreshCfgEditability()
    {
        bool editable = _benchModeCheck.ButtonPressed && !_isRunning;
        for (int bit = 0; bit < 7; bit++)
        {
            _cfgChecks[bit].Disabled = !editable;
        }

        _cfgChecks[7].Disabled = true; // bit 7 sempre reservado
    }

    private static (int? Ra, int? Rb, int? Rd) GetInstructionRoles(StepTrace? last)
    {
        if (last is null || !last.Executed || (last.RegisterReads.IsEmpty && last.RegisterWrite is null))
        {
            return (null, null, null);
        }

        DecodedInstruction d = last.Decoded;
        return d.Format switch
        {
            InstructionFormat.Alu3 => (d.A, d.B, d.D),
            InstructionFormat.RegImm => d.Opcode == Opcode.Ldi ? (null, null, d.A) : (d.A, null, d.A),
            InstructionFormat.RamDirect => d.Opcode == Opcode.Str ? (d.A, null, null) : (null, null, d.A),
            InstructionFormat.In => (null, null, d.D),
            InstructionFormat.Out => (null, d.B, null),
            InstructionFormat.Mov => (d.A, null, d.D),
            InstructionFormat.Indirect => d.Opcode == Opcode.Strx
                ? (d.A, last.RegisterReads.Length > 1 ? d.B : null, null)
                : (null, last.RegisterReads.Length > 0 ? d.B : null, d.A),
            _ => (null, null, null)
        };
    }

    private static string FormatColoredInstructionBits(ushort word, DecodedInstruction d)
    {
        string bits = Convert.ToString(word, 2).PadLeft(16, '0');
        string opBits = $"[color=#82aaff]{bits[..5]}[/color]";
        string aBits = bits[5..8];
        string bBits = bits[8..11];
        string dBits = bits[11..14];
        string restBits = bits[14..];

        return d.Format switch
        {
            InstructionFormat.Alu3 =>
                $"{opBits} [color=#7fdbca]{aBits}[/color] [color=#f78c6c]{bBits}[/color] [color=#54d17a]{dBits}[/color] [color=#949eb2]{restBits}[/color]",
            InstructionFormat.RegImm =>
                $"{opBits} [color=#7fdbca]{aBits}[/color] [color=#f6c177]{bits[8..]}[/color]",
            InstructionFormat.RamDirect =>
                $"{opBits} [color=#7fdbca]{aBits}[/color] [color=#949eb2]{bits[8]}[/color][color=#f6c177]{bits[9..]}[/color]",
            InstructionFormat.In =>
                $"{opBits} [color=#7fdbca]{aBits}[/color] [color=#949eb2]{bBits}[/color] [color=#54d17a]{dBits}[/color] [color=#949eb2]{restBits}[/color]",
            InstructionFormat.Out or InstructionFormat.Indirect =>
                $"{opBits} [color=#7fdbca]{aBits}[/color] [color=#f78c6c]{bBits}[/color] [color=#949eb2]{bits[11..]}[/color]",
            InstructionFormat.Mov =>
                $"{opBits} [color=#7fdbca]{aBits}[/color] [color=#949eb2]{bBits}[/color] [color=#54d17a]{dBits}[/color] [color=#949eb2]{restBits}[/color]",
            InstructionFormat.Jmp =>
                $"{opBits} [color=#949eb2]{aBits}[/color] [color=#f6c177]{bits[8..]}[/color]",
            InstructionFormat.Brc =>
                $"{opBits} [color=#7fdbca]{aBits}[/color] [color=#f6c177]{bits[8..]}[/color]",
            InstructionFormat.Cfg =>
                $"{opBits} [color=#7fdbca]{aBits}[/color] [color=#949eb2]{bits[8..15]}[/color][color=#f6c177]{bits[15]}[/color]",
            _ =>
                $"{opBits} [color=#949eb2]{bits[5..]}[/color]"
        };
    }
}
