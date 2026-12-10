using System;
using System.Collections.Generic;
using Godot;
using Wwpu.Core;

namespace Wwpu.GodotApp;

/// <summary>
/// Aba "Datapath": diagrama conceitual baseado na Figura 1 do relatório técnico,
/// destacando blocos e barramentos usados a cada passo via <see cref="StepTrace"/>.
/// </summary>
public partial class DatapathPanel : VBoxContainer
{
    private sealed partial class DatapathCanvas : Control
    {
        private SimulatorHost _host = null!;
        private NumberBase _base = NumberBase.Hexadecimal;

        public void Setup(SimulatorHost host)
        {
            _host = host;
            CustomMinimumSize = new Vector2(680, 460);
            SizeFlagsHorizontal = SizeFlags.ExpandFill;
            SizeFlagsVertical = SizeFlags.ExpandFill;
        }

        public void SetBase(NumberBase numberBase)
        {
            _base = numberBase;
            QueueRedraw();
        }

        public override void _Draw()
        {
            if (_host is null)
            {
                return;
            }

            Font font = GetThemeDefaultFont();
            Vector2 size = Size;
            float w = MathF.Max(size.X, 680f);
            float h = MathF.Max(size.Y, 460f);

            DrawRect(new Rect2(0, 0, w, h), new Color(0.082f, 0.090f, 0.114f));

            StepTrace? trace = _host.LastTrace;
            CpuSnapshot snap = _host.Cpu.Snapshot();
            bool hasStep = trace is { Executed: true };

            // Determina quais blocos e caminhos foram ativados apenas pelo StepTrace
            DecodedInstruction d = hasStep ? trace!.Decoded : Isa.Decode(snap.ProgramMemory[snap.Pc]);
            bool usedPc = hasStep;
            bool usedPm = hasStep;
            bool usedDecoder = hasStep;
            bool usedRegs = hasStep && (!trace!.RegisterReads.IsEmpty || trace.RegisterWrite is not null);
            bool usedAlu = hasStep && trace!.Alu is not null;
            bool usedStatus = hasStep && (usedAlu || d.Opcode == Opcode.Brc || d.Opcode == Opcode.Cfg || trace!.CfgBefore != trace.CfgAfter);
            bool usedRam = hasStep && trace!.Ram is not null;
            bool usedIo = hasStep && trace!.Port is not null;
            bool gpuVariant = _host.Cpu.Options.Variant == CpuVariant.Gpu;
            bool usedGpu = hasStep && gpuVariant && (trace!.Gpu is not null || (trace.Port is { Valid: true } p && ((p.Direction == PortDirection.Output && p.Port >= 2 && p.Port <= 6) || (p.Direction == PortDirection.Input && p.Port == 1))));

            // Coordenadas normalizadas sobre área útil (680 x 460 escalado)
            float sx = w / 680f;
            float sy = h / 460f;
            Rect2 R(float x, float y, float rw, float rh) => new Rect2(x * sx, y * sy, rw * sx, rh * sy);
            Vector2 P(float x, float y) => new Vector2(x * sx, y * sy);

            // Posições dos 9 blocos (Figura 1)
            Rect2 rPc = R(24, 34, 110, 58);
            Rect2 rPm = R(178, 34, 152, 58);
            Rect2 rDec = R(376, 34, 146, 58);
            Rect2 rCfg = R(554, 34, 108, 66);

            Rect2 rRegs = R(24, 162, 166, 98);
            Rect2 rAlu = R(256, 162, 162, 98);
            Rect2 rRam = R(484, 162, 178, 86);

            Rect2 rIo = R(256, 328, 178, 82);
            Rect2 rGpu = R(484, 328, 178, 82);

            Color cActiveData = UiThemeFactory.AccentWriteGreen;
            Color cActiveRead = UiThemeFactory.AccentReadBlue;
            Color cActiveCtrl = UiThemeFactory.AccentWarnAmber;
            Color cIdleWire = new Color(0.30f, 0.34f, 0.42f, 0.85f);

            // Barramentos e setas (sólidas = dados/endereço, tracejadas = controle/status)
            // PC -> PM (endereço)
            string pcVal = $"end={NumberFormatter.FormatByte(hasStep ? trace!.PcBefore : snap.Pc, _base)}";
            DrawArrow(font, P(134, 63), P(178, 63), usedPc ? cActiveRead : cIdleWire, dashed: false, pcVal);

            // PM -> Decodificador (palavra 16b)
            string wordVal = $"0x{(hasStep ? trace!.Word : snap.ProgramMemory[snap.Pc]):X4}";
            DrawArrow(font, P(330, 63), P(376, 63), usedPm ? cActiveRead : cIdleWire, dashed: false, wordVal);

            // Decodificador -> Regs (controle)
            DrawArrow(font, P(410, 92), P(130, 162), usedRegs ? cActiveCtrl : cIdleWire, dashed: true, "Ra/Rb/Rd");

            // Decodificador -> Status/CFG
            bool cfgOrBrc = hasStep && (d.Opcode == Opcode.Cfg || d.Opcode == Opcode.Brc);
            DrawArrow(font, P(522, 63), P(554, 63), cfgOrBrc ? cActiveCtrl : cIdleWire, dashed: true, "CFG/Cond");

            // Status/CFG -> PC (desvio BRC/JMP)
            bool branched = hasStep && trace!.BranchTaken;
            DrawArrow(font, P(580, 34), P(79, 34), branched ? cActiveCtrl : cIdleWire, dashed: true, branched ? $"PC←{trace!.PcAfter}" : "desvio");

            // Regs -> ALU (A e B)
            string busA = usedAlu ? $"A={NumberFormatter.FormatByte(trace!.Alu!.InputA, _base)}" : "A";
            string busB = usedAlu ? $"B={NumberFormatter.FormatByte(trace!.Alu!.InputB, _base)}" : "B";
            DrawArrow(font, P(190, 190), P(256, 190), usedAlu ? cActiveRead : cIdleWire, dashed: false, busA);
            DrawArrow(font, P(190, 230), P(256, 230), usedAlu ? cActiveRead : cIdleWire, dashed: false, busB);

            // ALU -> Status/CFG (flags + 9º bit)
            string q9 = usedAlu ? $"q9={NumberFormatter.FormatBinary9(trace!.Alu!.RawResult)}" : "9º bit/Flags";
            DrawArrow(font, P(418, 174), P(568, 100), usedAlu ? cActiveCtrl : cIdleWire, dashed: true, q9);

            // ALU -> Regs (resultado writeback)
            bool aluWrite = usedAlu && trace!.RegisterWrite is { Applied: true };
            string resTxt = usedAlu ? $"res={NumberFormatter.FormatByte(trace!.Alu!.WrittenByte, _base)}" : "writeback";
            DrawArrow(font, P(336, 260), P(107, 260), aluWrite ? cActiveData : cIdleWire, dashed: false, resTxt);

            // Regs <-> RAM
            string ramTxt = usedRam ? $"RAM[{trace!.Ram!.Address}]={NumberFormatter.FormatByte(trace.Ram.ValueOut, _base)}" : "RAM";
            if (usedRam && trace!.Ram!.Kind == RamAccessKind.Read)
            {
                DrawArrow(font, P(484, 210), P(190, 172), cActiveRead, dashed: false, ramTxt);
            }
            else
            {
                DrawArrow(font, P(190, 172), P(484, 210), usedRam ? cActiveData : cIdleWire, dashed: false, ramTxt);
            }

            // Regs <-> E/S
            string portTxt = usedIo ? $"{(trace!.Port!.Direction == PortDirection.Input ? "IN" : "OUT")}{trace.Port.Port}={NumberFormatter.FormatByte(trace.Port.Value, _base)}" : "E/S";
            if (usedIo && trace!.Port!.Direction == PortDirection.Input)
            {
                DrawArrow(font, P(256, 366), P(107, 260), cActiveRead, dashed: false, portTxt);
            }
            else
            {
                DrawArrow(font, P(107, 260), P(256, 366), usedIo ? cActiveData : cIdleWire, dashed: false, portTxt);
            }

            bool netVariant = _host.Cpu.Options.Variant == CpuVariant.Network;
            bool usedNet = hasStep && netVariant && _host.NetworkSwitch.Enabled && trace!.Port is { Valid: true, Port: 1 or 2 };
            bool usedPerif = usedGpu || usedNet;
            bool perifActive = gpuVariant || (netVariant && _host.NetworkSwitch.Enabled);

            // E/S <-> Periférico (4BAGP ou Switch Rede)
            string linkLabel = gpuVariant ? "OUT2..6/IN1" : (netVariant ? "OUT1..2/IN1..2" : "desligada");
            DrawArrow(font, P(434, 369), P(484, 369), usedPerif ? cActiveCtrl : cIdleWire, dashed: false, linkLabel);

            // Desenha blocos por cima das setas
            DrawBlock(font, rPc, "PC (8b)", $"0x{snap.Pc:X2} ({snap.Pc})", usedPc, cActiveRead);
            DrawBlock(font, rPm, "Memória Programa", "256 × 16 bits", usedPm, cActiveRead);
            DrawBlock(font, rDec, "Decodificador", d.Mnemonic, usedDecoder, cActiveCtrl);
            DrawBlock(font, rCfg, "Status / CFG", $"CFG=0x{snap.Cfg:X2}", usedStatus, cActiveCtrl);

            string regsInfo = trace?.RegisterWrite is { Applied: true } rw
                ? $"Rd←R{rw.Index}={NumberFormatter.FormatByte(rw.Value, _base)}"
                : "8 × 8 bits";
            DrawBlock(font, rRegs, "Registradores", regsInfo, usedRegs, trace?.RegisterWrite is { Applied: true } ? cActiveData : cActiveRead);

            string aluInfo = usedAlu
                ? $"q9={NumberFormatter.FormatBinary9(trace!.Alu!.RawResult)} r={trace.Alu.ByteResult}"
                : "8b + 9º bit";
            DrawBlock(font, rAlu, "ALU", aluInfo, usedAlu, cActiveData);

            string ramInfo = usedRam ? ramTxt : "128 × 8 bits";
            DrawBlock(font, rRam, "RAM Dados", ramInfo, usedRam, trace?.Ram?.Kind == RamAccessKind.Write ? cActiveData : cActiveRead);

            string ioInfo = usedIo ? portTxt : "IN 1..5 / OUT 1..6";
            DrawBlock(font, rIo, "Portas E/S", ioInfo, usedIo, trace?.Port?.Direction == PortDirection.Output ? cActiveData : cActiveRead);

            Color gpuAccent = perifActive ? cActiveCtrl : UiThemeFactory.TextMuted;
            string blockTitle = netVariant ? "Rede (Switch M6)" : "4BAGP (GPU)";
            string blockInfo = gpuVariant
                ? (trace?.Gpu is GpuEvent g ? $"{g.Name} ({g.X0},{g.Y0})→({g.X1},{g.Y1})" : $"OUT6={snap.Outputs[6] & 0xF}")
                : (netVariant
                    ? (_host.NetworkSwitch.Enabled ? $"RX0={_host.NetworkSwitch.GetRxQueueCount(0)} OUT6={snap.Outputs[6] & 0x7F}" : $"Switch OFF | OUT6={snap.Outputs[6] & 0x7F}")
                    : "Só GPU / Rede");
            DrawBlock(font, rGpu, blockTitle, blockInfo, usedPerif, gpuAccent, dimmed: !perifActive);

            // Rótulo obrigatório marcando que o diagrama é conceitual
            DrawString(font, new Vector2(14, h - 10),
                "DIAGRAMA CONCEITUAL (Figura 1 do relatório — não representa netlist física)  |  Legenda: linha contínua=dados/end., tracejada=controle/status",
                HorizontalAlignment.Left, -1, 11, UiThemeFactory.TextMuted);
        }

        private void DrawBlock(Font font, Rect2 rect, string title, string subtitle, bool active, Color accent, bool dimmed = false)
        {
            Color fill = active
                ? new Color(accent.R * 0.25f + 0.08f, accent.G * 0.25f + 0.09f, accent.B * 0.25f + 0.11f)
                : (dimmed ? new Color(0.11f, 0.12f, 0.14f) : UiThemeFactory.BgPanel);
            Color border = active ? accent : (dimmed ? new Color(0.22f, 0.24f, 0.28f) : UiThemeFactory.BorderSubtle);

            DrawRect(rect, fill, filled: true);
            DrawRect(rect, border, filled: false, width: active ? 2.5f : 1.2f);

            Color titleColor = active ? Colors.White : (dimmed ? UiThemeFactory.TextMuted : UiThemeFactory.TextPrimary);
            Color subColor = active ? accent : UiThemeFactory.TextMuted;

            DrawString(font, new Vector2(rect.Position.X + 8, rect.Position.Y + 20), title, HorizontalAlignment.Left, rect.Size.X - 16, 12, titleColor);
            DrawString(font, new Vector2(rect.Position.X + 8, rect.Position.Y + 40), subtitle, HorizontalAlignment.Left, rect.Size.X - 16, 11, subColor);
        }

        private void DrawArrow(Font font, Vector2 from, Vector2 to, Color color, bool dashed, string label)
        {
            float width = color == UiThemeFactory.TextMuted || color.A < 0.9f ? 1.3f : 2.3f;
            if (!dashed)
            {
                DrawLine(from, to, color, width, antialiased: true);
            }
            else
            {
                Vector2 diff = to - from;
                float len = diff.Length();
                if (len > 1f)
                {
                    Vector2 dir = diff / len;
                    for (float d = 0f; d < len; d += 10f)
                    {
                        float end = MathF.Min(d + 6f, len);
                        DrawLine(from + dir * d, from + dir * end, color, width, antialiased: true);
                    }
                }
            }

            // Ponta da seta
            Vector2 v = to - from;
            float length = v.Length();
            if (length > 6f)
            {
                Vector2 dir = v / length;
                Vector2 perp = new Vector2(-dir.Y, dir.X);
                Vector2 tip = to;
                Vector2 left = to - dir * 8f + perp * 4f;
                Vector2 right = to - dir * 8f - perp * 4f;
                DrawColoredPolygon(new Vector2[] { tip, left, right }, color);
            }

            if (!string.IsNullOrEmpty(label))
            {
                Vector2 mid = (from + to) * 0.5f + new Vector2(4f, -4f);
                DrawString(font, mid, label, HorizontalAlignment.Left, -1, 10, color);
            }
        }
    }

    private DatapathCanvas _canvas = null!;

    public void Initialize(SimulatorHost host)
    {
        Name = "Datapath";
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        AddThemeConstantOverride("separation", 6);

        Label banner = new Label
        {
            Text = "Datapath Conceitual (Figura 1) — valores e caminhos em tempo real via StepTrace",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        banner.AddThemeColorOverride("font_color", UiThemeFactory.AccentReadBlue);
        AddChild(banner);

        ScrollContainer scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        _canvas = new DatapathCanvas();
        _canvas.Setup(host);
        scroll.AddChild(_canvas);
        AddChild(scroll);
    }

    public void RefreshView(NumberBase numberBase) => _canvas.SetBase(numberBase);
}
