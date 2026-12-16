using System;
using System.Text;
using Godot;
using Wwpu.Core;

namespace Wwpu.GodotApp;

/// <summary>
/// Aba "Portas &amp; Perif.": IN 1–5 editáveis (numérico + 8 chaves de bit),
/// OUT 1–6 com histórico de escritas, estado GPU (4BAGP) e estado Rede (só na variante Network).
/// </summary>
public partial class PortsPeripheralsTab : ScrollContainer
{
    private SimulatorHost _host = null!;
    private NumberBase _base = NumberBase.Hexadecimal;
    private bool _updatingUi;

    private readonly LineEdit[] _inEdits = new LineEdit[WwpuCpu.InputPortCount + 1];
    private readonly byte[] _displayedInputs = new byte[WwpuCpu.InputPortCount + 1];
    private readonly Button[,] _inBitButtons = new Button[WwpuCpu.InputPortCount + 1, 8];
    private readonly Label[] _inTitleLabels = new Label[WwpuCpu.InputPortCount + 1];

    private readonly Label[] _outTitleLabels = new Label[WwpuCpu.OutputPortCount + 1];
    private readonly Label[] _outValueLabels = new Label[WwpuCpu.OutputPortCount + 1];
    private TextEdit _outHistoryEdit = null!;

    private Label _gpuStateLabel = null!;
    private VBoxContainer _networkSection = null!;
    private OptionButton _indirectModeOption = null!;
    private Label _networkStateLabel = null!;

    public void Initialize(SimulatorHost host)
    {
        _host = host;
        Name = "Portas & Perif.";
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;

        VBoxContainer root = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        root.AddThemeConstantOverride("separation", 8);
        AddChild(root);

        root.AddChild(BuildInputsSection());
        root.AddChild(BuildOutputsSection());
        root.AddChild(BuildGpuSection());
        root.AddChild(BuildNetworkSection());
    }

    public void RefreshView(NumberBase numberBase)
    {
        _base = numberBase;
        CpuSnapshot snap = _host.Cpu.Snapshot();
        PortAccess? lastPort = _host.LastTrace?.Port;

        _updatingUi = true;
        try
        {
            for (int p = 1; p <= WwpuCpu.InputPortCount; p++)
            {
                byte val = snap.Inputs[p];
                bool isRead = lastPort is { Direction: PortDirection.Input, Valid: true } lp && lp.Port == p;
                _inTitleLabels[p].AddThemeColorOverride("font_color", isRead ? UiThemeFactory.AccentReadBlue : UiThemeFactory.TextPrimary);

                // Com o campo em foco o texto só é preservado enquanto a entrada não mudou por fora (Reset, teclado):
                // senão, ao sair do campo, o valor antigo seria regravado na CPU.
                if (!_inEdits[p].HasFocus() || _displayedInputs[p] != val)
                {
                    _displayedInputs[p] = val;
                    _inEdits[p].Text = NumberFormatter.FormatByte(val, _base);
                }

                for (int bit = 0; bit < 8; bit++)
                {
                    bool on = (val & (1 << bit)) != 0;
                    Button btn = _inBitButtons[p, bit];
                    btn.ButtonPressed = on;
                    btn.Text = on ? "1" : "0";
                    btn.AddThemeColorOverride("font_color", on ? UiThemeFactory.AccentWarnAmber : UiThemeFactory.TextMuted);
                }
            }
        }
        finally
        {
            _updatingUi = false;
        }

        for (int p = 1; p <= WwpuCpu.OutputPortCount; p++)
        {
            byte val = snap.Outputs[p];
            bool isWritten = lastPort is { Direction: PortDirection.Output, Valid: true } lp && lp.Port == p;
            Color color = isWritten ? UiThemeFactory.AccentWriteGreen : UiThemeFactory.TextPrimary;
            _outTitleLabels[p].AddThemeColorOverride("font_color", color);
            _outValueLabels[p].AddThemeColorOverride("font_color", color);
            _outValueLabels[p].Text = $"{NumberFormatter.FormatByte(val, _base)}  (0x{val:X2} | {NumberFormatter.FormatBinary8(val)})";
        }

        StringBuilder hist = new StringBuilder();
        foreach (OutHistoryEntry entry in _host.OutHistory)
        {
            hist.AppendLine($"#{entry.Cycle,4}  PC:0x{entry.Pc:X2}  OUT{entry.Port} ← {NumberFormatter.FormatByte(entry.Value, _base)} (0x{entry.Value:X2})");
        }

        _outHistoryEdit.Text = hist.Length > 0 ? hist.ToString() : "Nenhuma escrita em OUT ainda.";

        RefreshGpuSection(snap);
        RefreshNetworkSection(snap);
    }

    private VBoxContainer BuildInputsSection()
    {
        VBoxContainer body = InspectorSection.Create("Portas de entrada (IN 1–5)", out VBoxContainer container);
        for (int p = 1; p <= WwpuCpu.InputPortCount; p++)
        {
            int port = p;
            HBoxContainer row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 4);

            Label nameLbl = new Label { Text = $"IN {port}", CustomMinimumSize = new Vector2(44, 0) };
            LineEdit edit = new LineEdit { AccessibilityName = $"Valor de IN {port}", CustomMinimumSize = new Vector2(88, 0), PlaceholderText = "0x00" };
            edit.TextSubmitted += text => CommitInputText(port, text);
            edit.FocusExited += () => CommitInputText(port, edit.Text);

            row.AddChild(nameLbl);
            row.AddChild(edit);
            _inTitleLabels[port] = nameLbl;
            _inEdits[port] = edit;

            for (int bit = 7; bit >= 0; bit--)
            {
                int capturedBit = bit;
                Button bitBtn = new Button
                {
                    Text = "0",
                    ToggleMode = true,
                    AccessibilityName = $"Bit {capturedBit} de IN {port}",
                    CustomMinimumSize = new Vector2(24, 0),
                    TooltipText = $"Bit {capturedBit} de IN {port}"
                };
                bitBtn.AddThemeFontSizeOverride("font_size", 11);
                bitBtn.Toggled += pressed =>
                {
                    if (_updatingUi)
                    {
                        return;
                    }

                    byte cur = _host.Cpu.GetInput(port);
                    byte next = pressed ? (byte)(cur | (1 << capturedBit)) : (byte)(cur & ~(1 << capturedBit));
                    _host.SetInputPort(port, next);
                };
                row.AddChild(bitBtn);
                _inBitButtons[port, capturedBit] = bitBtn;
            }

            body.AddChild(row);
        }

        return container;
    }

    private VBoxContainer BuildOutputsSection()
    {
        VBoxContainer body = InspectorSection.Create("Portas de saída (OUT 1–6) e histórico", out VBoxContainer container);
        for (int p = 1; p <= WwpuCpu.OutputPortCount; p++)
        {
            HBoxContainer row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 8);
            Label title = new Label { Text = $"OUT {p}", CustomMinimumSize = new Vector2(48, 0) };
            Label val = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            row.AddChild(title);
            row.AddChild(val);
            body.AddChild(row);
            _outTitleLabels[p] = title;
            _outValueLabels[p] = val;
        }

        Label histTitle = new Label { Text = "Últimas escritas:" };
        histTitle.AddThemeColorOverride("font_color", UiThemeFactory.TextMuted);
        histTitle.AddThemeFontSizeOverride("font_size", 11);
        body.AddChild(histTitle);

        _outHistoryEdit = new TextEdit
        {
            Editable = false,
            CustomMinimumSize = new Vector2(0, 95),
            WrapMode = TextEdit.LineWrappingMode.None
        };
        body.AddChild(_outHistoryEdit);
        return container;
    }

    private VBoxContainer BuildGpuSection()
    {
        VBoxContainer body = InspectorSection.Create("GPU 4BAGP (portas mapeadas)", out VBoxContainer container);
        _gpuStateLabel = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(_gpuStateLabel);
        return container;
    }

    private VBoxContainer BuildNetworkSection()
    {
        VBoxContainer body = InspectorSection.Create("Rede (variante Network)", out _networkSection);
        HBoxContainer modeRow = new HBoxContainer();
        modeRow.AddThemeConstantOverride("separation", 6);
        modeRow.AddChild(new Label { Text = "Modo indireto:" });
        _indirectModeOption = new OptionButton { AccessibilityName = "Modo de endereço indireto", TooltipText = "Como STRX/LODX recebem o endereço: pela porta OUT 6 (hardware) ou por um registrador." };
        _indirectModeOption.AddItem("OUT 6 (padrão hardware)", (int)IndirectAddressMode.Port6);
        _indirectModeOption.AddItem("Registrador Rj (relatório)", (int)IndirectAddressMode.Register);
        _indirectModeOption.ItemSelected += index =>
        {
            if (_updatingUi) return;
            IndirectAddressMode mode = (IndirectAddressMode)(int)_indirectModeOption.GetItemId((int)index);
            _host.SetIndirectMode(mode);
        };
        modeRow.AddChild(_indirectModeOption);
        body.AddChild(modeRow);

        _networkStateLabel = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(_networkStateLabel);

        return _networkSection;
    }

    private void RefreshGpuSection(CpuSnapshot snap)
    {
        byte x1 = (byte)(snap.Outputs[2] & 0xF);
        byte x0 = (byte)(snap.Outputs[3] & 0xF);
        byte y1 = (byte)(snap.Outputs[4] & 0xF);
        byte y0 = (byte)(snap.Outputs[5] & 0xF);
        byte cmd = (byte)(snap.Outputs[6] & 0xF);
        (_, string cmdName) = _host.Cpu.Gpu.CommandTable.Resolve(cmd);
        if (cmd == 0)
        {
            cmdName = "Nenhum";
        }

        byte ret = snap.Inputs[1];
        int screenLit = CountLit(_host.ScreenPixels);
        int bufferLit = CountLit(_host.VideoBufferPixels);
        string activeTag = _host.Cpu.Options.Variant == CpuVariant.Gpu ? "Ativa" : $"Inativa (variante {_host.Cpu.Options.Variant})";
        GpuEvent? ev = _host.Cpu.Gpu.LastEvent;
        string lastCmd = ev is not null
            ? $"{ev.Name}({ev.Command}) [{GpuCommandCatalog.Describe(ev.Kind)}] @ ({ev.X0},{ev.Y0})→({ev.X1},{ev.Y1}){(ev.IsStub ? " [formato provisório]" : string.Empty)}"
            : "nenhum";
        Gpu4Bagp gpu = _host.Cpu.Gpu;

        _gpuStateLabel.Text =
            $"Status: {activeTag} | Porta OUT 6: {cmd} ({cmdName}) | Último disparo: {lastCmd}\n" +
            $"Coordenadas: x0={x0} (OUT 3)  y0={y0} (OUT 5)  |  x1={x1} (OUT 2)  y1={y1} (OUT 4)\n" +
            $"Caracteres: buffer=\"{gpu.CharBufferText}\"  display=\"{gpu.CharDisplayText}\"  |  Número (sem buffer): {(gpu.NumberDisplayValue.HasValue ? gpu.NumberDisplayValue.Value.ToString() : "—")}\n" +
            $"Retorno (IN 1): {NumberFormatter.FormatByte(ret, _base)} | Pixels acesos: Tela={screenLit}/256, Buffer={bufferLit}/256";
    }

    private void RefreshNetworkSection(CpuSnapshot snap)
    {
        bool isNet = _host.Cpu.Options.Variant == CpuVariant.Network;
        _networkSection.Visible = isNet;
        if (!isNet)
        {
            return;
        }

        _updatingUi = true;
        try
        {
            _indirectModeOption.Selected = (int)_host.Cpu.Options.IndirectMode;
        }
        finally
        {
            _updatingUi = false;
        }

        byte out6 = snap.Outputs[6];
        byte masked = (byte)(out6 & 0x7F);
        RamAccess? lastInd = _host.LastTrace?.Ram is { Indirect: true } r ? r : null;
        string lastText = lastInd is not null
            ? $"{lastInd.Kind} RAM[0x{lastInd.Address:X2}] = {NumberFormatter.FormatByte(lastInd.ValueOut, _base)}"
            : "nenhum";

        string F(byte v) => NumberFormatter.FormatByte(v, _base);
        _networkStateLabel.Text =
            $"Índice OUT 6: {out6} (&7F={masked}/0x{masked:X2}) | Último STRX/LODX: {lastText}\n" +
            $"Saídas: OUT 1 controle={F(snap.Outputs[1])} | OUT 2 dado de rede={F(snap.Outputs[2])} | OUT 3 IP={F(snap.Outputs[3])}\n" +
            $"Entradas: IN 1 usuário={F(snap.Inputs[1])} | IN 2 rede={F(snap.Inputs[2])}\n" +
            "255 em OUT 1 limpa IN 1 e IN 2. Mensagem: até 16 bytes, terminada por Enter (250).";
    }

    private void CommitInputText(int port, string text)
    {
        if (_updatingUi)
        {
            return;
        }

        if (NumberFormatter.TryParseByte(text, out byte value))
        {
            _host.SetInputPort(port, value);
        }
        else
        {
            RefreshView(_base);
        }
    }

    private static int CountLit(ReadOnlySpan<bool> pixels)
    {
        int count = 0;
        for (int i = 0; i < pixels.Length; i++)
        {
            if (pixels[i]) count++;
        }

        return count;
    }
}

