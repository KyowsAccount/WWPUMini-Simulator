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
    private CheckBox _switchEnabledCheck = null!;
    private CheckBox _switchLoopbackCheck = null!;
    private CheckBox _switchAutoEchoCheck = null!;
    private LineEdit _peerInjectInput = null!;
    private Button _sendPeerButton = null!;
    private TextEdit _networkLogEdit = null!;
    private Label _networkStateLabel = null!;

    public void Initialize(SimulatorHost host)
    {
        _host = host;
        Name = "Portas & Perif.";
        FollowFocus = true;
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

                bool fromNetwork = _host.IsNetworkInput(p);
                _inEdits[p].Editable = !fromNetwork;
                _inEdits[p].TooltipText = fromNetwork ? "Entrada controlada pelo switch virtual" : "";
                // Reset e periféricos podem mudar a entrada enquanto o campo tem foco.
                if (fromNetwork || !_inEdits[p].HasFocus() || _displayedInputs[p] != val)
                {
                    _displayedInputs[p] = val;
                    _inEdits[p].Text = NumberFormatter.FormatByte(val, _base);
                }

                for (int bit = 0; bit < 8; bit++)
                {
                    bool on = (val & (1 << bit)) != 0;
                    Button btn = _inBitButtons[p, bit];
                    btn.Disabled = fromNetwork;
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
        VBoxContainer body = CreateSection("Portas de Entrada (IN 1–5)", UiThemeFactory.AccentReadBlue, out VBoxContainer container);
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
        VBoxContainer body = CreateSection("Portas de Saída (OUT 1–6) e Histórico", UiThemeFactory.AccentWriteGreen, out VBoxContainer container);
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
        VBoxContainer body = CreateSection("GPU 4BAGP (portas mapeadas)", UiThemeFactory.AccentWarnAmber, out VBoxContainer container);
        _gpuStateLabel = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(_gpuStateLabel);
        return container;
    }

    private VBoxContainer BuildNetworkSection()
    {
        VBoxContainer body = CreateSection("Rede (variante Network)", UiThemeFactory.AccentReadBlue, out _networkSection);
        HBoxContainer modeRow = new HBoxContainer();
        modeRow.AddThemeConstantOverride("separation", 6);
        modeRow.AddChild(new Label { Text = "Modo indireto:" });
        _indirectModeOption = new OptionButton();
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

        HFlowContainer swRow = new HFlowContainer();
        swRow.AddThemeConstantOverride("h_separation", 8);
        _switchEnabledCheck = new CheckBox { Text = "Switch virtual (provisório)" };
        _switchEnabledCheck.Toggled += on =>
        {
            if (!_updatingUi) _host.SetNetworkSwitchEnabled(on);
        };
        _switchLoopbackCheck = new CheckBox { Text = "Loopback (Nó 0→0)" };
        _switchLoopbackCheck.Toggled += on =>
        {
            if (!_updatingUi) _host.SetNetworkLoopback(on);
        };
        _switchAutoEchoCheck = new CheckBox { Text = "Eco Nó 1" };
        _switchAutoEchoCheck.Toggled += on =>
        {
            if (!_updatingUi) _host.SetNetworkAutoEcho(on);
        };
        swRow.AddChild(_switchEnabledCheck);
        swRow.AddChild(_switchLoopbackCheck);
        swRow.AddChild(_switchAutoEchoCheck);
        body.AddChild(swRow);

        HFlowContainer injectRow = new HFlowContainer();
        injectRow.AddThemeConstantOverride("h_separation", 6);
        injectRow.AddChild(new Label { Text = "Enviar Nó 1 → Nó 0:" });
        _peerInjectInput = new LineEdit { Text = "0x2A", CustomMinimumSize = new Vector2(72, 0) };
        _sendPeerButton = new Button { Text = "Enviar pacote" };
        _sendPeerButton.Pressed += () =>
        {
            if (NumberFormatter.TryParseByte(_peerInjectInput.Text, out byte payload))
            {
                _host.SendFromVirtualPeer(payload);
            }
        };
        Button clearNetBtn = new Button { Text = "Limpar log" };
        clearNetBtn.Pressed += () => _host.ClearNetworkLog();
        injectRow.AddChild(_peerInjectInput);
        injectRow.AddChild(_sendPeerButton);
        injectRow.AddChild(clearNetBtn);
        body.AddChild(injectRow);

        _networkStateLabel = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(_networkStateLabel);

        _networkLogEdit = new TextEdit
        {
            Editable = false,
            CustomMinimumSize = new Vector2(0, 86),
            WrapMode = TextEdit.LineWrappingMode.None
        };
        body.AddChild(_networkLogEdit);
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
            ? $"{ev.Name}({ev.Command}) @ ({ev.X0},{ev.Y0})→({ev.X1},{ev.Y1}){(ev.IsStub ? " [stub]" : string.Empty)}"
            : "nenhum";

        _gpuStateLabel.Text =
            $"Status: {activeTag} | Porta OUT 6: {cmd} ({cmdName}) | Último disparo: {lastCmd}\n" +
            $"Coordenadas: x0={x0} (OUT 3)  y0={y0} (OUT 5)  |  x1={x1} (OUT 2)  y1={y1} (OUT 4)\n" +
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

        VirtualNetworkSwitch sw = _host.NetworkSwitch;
        _updatingUi = true;
        try
        {
            _indirectModeOption.Selected = (int)_host.Cpu.Options.IndirectMode;
            _switchEnabledCheck.ButtonPressed = sw.Enabled;
            _switchLoopbackCheck.ButtonPressed = sw.LoopbackEnabled;
            _switchAutoEchoCheck.ButtonPressed = sw.AutoEchoPeer;
            _sendPeerButton.Disabled = !sw.Enabled;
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

        _networkStateLabel.Text =
            $"Índice OUT 6: {out6} (&7F={masked}/0x{masked:X2}) | Último STRX/LODX: {lastText}\n" +
            $"Switch {(sw.Enabled ? "ATIVO" : "desligado")} (OUT1=TX, OUT2=dest, IN1=RX, IN2=status) | Filas RX: Nó0={sw.GetRxQueueCount(0)}, Nó1={sw.GetRxQueueCount(1)}";

        StringBuilder pktSb = new StringBuilder();
        for (int i = sw.Packets.Count - 1; i >= 0; i--)
        {
            NetworkPacket p = sw.Packets[i];
            string dest = p.Broadcast ? "ALL" : $"Nó{p.ToNode}";
            string drop = p.Dropped ? " [DESCARTADO]" : string.Empty;
            pktSb.AppendLine($"#{p.Sequence} (C{p.Cycle}): Nó{p.FromNode} → {dest} dado={NumberFormatter.FormatByte(p.Payload, _base)} (0x{p.Payload:X2}){drop}");
        }

        _networkLogEdit.Text = pktSb.Length > 0 ? pktSb.ToString() : "Nenhum pacote trafegado.";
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

    private static VBoxContainer CreateSection(string title, Color color, out VBoxContainer container)
    {
        container = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        PanelContainer frame = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        VBoxContainer col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 6);
        frame.AddChild(col);

        Button toggle = new Button { Text = $"▼ {title}", Alignment = HorizontalAlignment.Left };
        toggle.AddThemeColorOverride("font_color", color);
        col.AddChild(toggle);

        VBoxContainer body = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 4);
        col.AddChild(body);

        toggle.Pressed += () =>
        {
            body.Visible = !body.Visible;
            toggle.Text = (body.Visible ? "▼ " : "▶ ") + title;
        };

        container.AddChild(frame);
        return body;
    }
}
