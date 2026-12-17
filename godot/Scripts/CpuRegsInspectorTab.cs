using System;
using Godot;
using Wwpu.Core;

namespace Wwpu.GodotApp;

/// <summary>
/// Aba central "CPU": próxima instrução, último passo, registradores e flags em lâmpadas (<see cref="CpuLampsView"/>),
/// contadores, última operação da ULA e CFG (modo bancada).
/// </summary>
public partial class CpuRegsInspectorTab : ScrollContainer
{
    /// <summary>Com o programa correndo, os valores são redesenhados neste intervalo, para dar tempo de ler.</summary>
    private const ulong ReadableIntervalMs = 100;

    private SimulatorHost _host = null!;
    private bool _isRunning;
    private NumberBase _base = NumberBase.Hexadecimal;
    private ulong _lastRefreshMs;

    private CpuLampsView _lamps = null!;
    private Label _countersLabel = null!;
    private Label _aluDetailLabel = null!;

    // CFG
    private CheckBox _benchModeCheck = null!;
    private readonly CheckBox[] _cfgChecks = new CheckBox[8];
    private bool _updatingCfgUi;

    public void Initialize(SimulatorHost host)
    {
        _host = host;
        Name = "CPU & Regs";
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        HorizontalScrollMode = ScrollMode.Disabled;

        VBoxContainer root = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        root.AddThemeConstantOverride("separation", 8);
        AddChild(root);

        _lamps = new CpuLampsView();
        _lamps.Initialize();
        root.AddChild(_lamps);

        // textos que mudam a cada instrução: cortados, para o comprimento deles não mexer no layout
        _countersLabel = new Label
        {
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            MouseFilter = MouseFilterEnum.Pass
        };
        _countersLabel.AddThemeColorOverride("font_color", UiThemeFactory.TextMuted);
        root.AddChild(_countersLabel);

        VBoxContainer aluBody = InspectorSection.Create("Última operação da ULA", out VBoxContainer aluContainer);
        _aluDetailLabel = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            ClipText = true,
            CustomMinimumSize = new Vector2(0, 76)
        };
        aluBody.AddChild(_aluDetailLabel);
        root.AddChild(aluContainer);

        root.AddChild(BuildCfgSection());
    }

    /// <param name="fast">Programa correndo rápido demais para acompanhar instrução por instrução.</param>
    public void RefreshView(NumberBase numberBase, bool isRunning, double effectiveHz, bool fast)
    {
        ulong now = Time.GetTicksMsec();
        if (fast && numberBase == _base && now - _lastRefreshMs < ReadableIntervalMs)
        {
            return;
        }

        _lastRefreshMs = now;
        _base = numberBase;
        _isRunning = isRunning;

        CpuSnapshot snap = _host.Cpu.Snapshot();
        StepTrace? last = _host.LastTrace;
        var labels = _host.GetReverseLabels();

        string position = $"PC {NumberFormatter.FormatAddress(snap.Pc, _base)}";
        if (snap.Halted)
        {
            position += "   parou no HLT";
        }
        else if (_host.GetCurrentPcLine1Based() is int line)
        {
            position += $"   linha {line}";
        }

        string explanation;
        if (fast)
        {
            explanation = "Rodando. Pause (Espaço) ou desça o clock para acompanhar cada instrução.";
        }
        else if (last is null)
        {
            explanation = "Aperte Passo (F10) e aqui aparece o que a instrução fez.";
        }
        else
        {
            explanation = StepExplainer.Describe(last, _base, labels);
        }

        string mnemonic = Disassembler.Disassemble(Isa.Decode(snap.ProgramMemory[snap.Pc]), labels);
        _lamps.Display(snap, mnemonic, position, explanation, _base, fast ? null : last);

        string hzText = effectiveHz > 0.0 ? $"{effectiveHz:0.0} Hz" : "0 Hz";
        _countersLabel.Text = $"Ciclos: {snap.Cycles}   |   Instruções: {snap.Instructions}   |   Efetivo: {hzText}";
        _countersLabel.TooltipText = _countersLabel.Text;

        RefreshAluDetail();
        RefreshCfgSection(snap, fast ? null : last);
    }

    private VBoxContainer BuildCfgSection()
    {
        VBoxContainer body = InspectorSection.Create("CFG (modos de configuração)", out VBoxContainer container);

        _benchModeCheck = new CheckBox { Text = "Modo bancada (editar CFG à mão quando pausado)" };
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
            "7: Bit7 (sem função)"
        };

        for (int bit = 0; bit < 8; bit++)
        {
            int capturedBit = bit;
            CheckBox cb = new CheckBox
            {
                Text = labels[bit],
                Disabled = true
            };
            cb.Toggled += pressed =>
            {
                if (_updatingCfgUi)
                {
                    return;
                }

                _host.SetBenchCfg((CfgMode)capturedBit, pressed);
            };

            grid.AddChild(cb);
            _cfgChecks[bit] = cb;
        }

        body.AddChild(grid);
        return container;
    }

    private void RefreshAluDetail()
    {
        StepTrace? aluStep = _host.LastAluTrace;
        if (aluStep?.Alu is AluTrace alu)
        {
            string destText = aluStep.RegisterWrite is { Index: var idx, Applied: var applied }
                ? (applied ? $"R{idx}" : $"R{idx} (ignorado por ZeroReg)")
                : "-";
            string satText = alu.Saturated ? " [SATURADO SafeMode]" : string.Empty;
            _aluDetailLabel.Text =
                $"#{aluStep.Cycle} {alu.Operation}: A={NumberFormatter.FormatByte(alu.InputA, _base)}, " +
                $"B={NumberFormatter.FormatByte(alu.InputB, _base)}, " +
                $"q(9b)={NumberFormatter.FormatBinary9(alu.RawResult)}, " +
                $"r={NumberFormatter.FormatByte(alu.ByteResult, _base)}, " +
                $"gravado={NumberFormatter.FormatByte(alu.WrittenByte, _base)}{satText}, destino={destText}";
        }
        else
        {
            _aluDetailLabel.Text = "Nenhuma operação desde o Reiniciar.";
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
        for (int bit = 0; bit < 8; bit++)
        {
            _cfgChecks[bit].Disabled = !editable;
        }
    }

}
