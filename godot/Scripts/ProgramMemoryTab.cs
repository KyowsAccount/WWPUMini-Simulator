using System;
using System.Collections.Generic;
using Godot;
using Wwpu.Core;

namespace Wwpu.GodotApp;

/// <summary>
/// Aba "Programa (PM)": 256 endereços com palavra em hex e desmontagem,
/// linha do PC destacada, breakpoints por clique e ligação endereço ↔ linha do código-fonte.
/// </summary>
public partial class ProgramMemoryTab : VBoxContainer
{
    private SimulatorHost _host = null!;
    private NumberBase _base = NumberBase.Hexadecimal;
    private readonly TreeItem[] _rows = new TreeItem[WwpuCpu.ProgramSize];

    private CheckBox _followPcCheck = null!;
    private Label _bpSummaryLabel = null!;
    private Tree _tree = null!;
    private int? _linkedAddress;
    private bool _suppressSelectionSignal;

    public event Action<int>? SourceLineRequested;

    public void Initialize(SimulatorHost host)
    {
        _host = host;
        Name = "Programa (PM)";
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        AddThemeConstantOverride("separation", 6);

        HFlowContainer toolbar = new HFlowContainer();
        toolbar.AddThemeConstantOverride("h_separation", 8);

        _followPcCheck = new CheckBox { Text = "Seguir PC", ButtonPressed = true };
        Button clearBpBtn = new Button { Text = "Limpar breakpoints" };
        clearBpBtn.Pressed += () =>
        {
            List<byte> copy = new List<byte>(_host.Breakpoints);
            foreach (byte bp in copy)
            {
                _host.ToggleBreakpoint(bp);
            }
        };

        _bpSummaryLabel = new Label { Text = "0 breakpoints", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _bpSummaryLabel.AddThemeColorOverride("font_color", UiThemeFactory.TextMuted);

        toolbar.AddChild(_followPcCheck);
        toolbar.AddChild(clearBpBtn);
        toolbar.AddChild(_bpSummaryLabel);
        AddChild(toolbar);

        _tree = new Tree
        {
            Columns = 5,
            ColumnTitlesVisible = true,
            HideRoot = true,
            SelectMode = Tree.SelectModeEnum.Single,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        _tree.SetColumnTitle(0, "BP");
        _tree.SetColumnCustomMinimumWidth(0, 34);
        _tree.SetColumnExpand(0, false);

        _tree.SetColumnTitle(1, "End.");
        _tree.SetColumnCustomMinimumWidth(1, 56);
        _tree.SetColumnExpand(1, false);

        _tree.SetColumnTitle(2, "Hex");
        _tree.SetColumnCustomMinimumWidth(2, 62);
        _tree.SetColumnExpand(2, false);

        _tree.SetColumnTitle(3, "Linha");
        _tree.SetColumnCustomMinimumWidth(3, 52);
        _tree.SetColumnExpand(3, false);

        _tree.SetColumnTitle(4, "Desmontagem");
        _tree.SetColumnExpand(4, true);

        TreeItem root = _tree.CreateItem();
        for (int addr = 0; addr < WwpuCpu.ProgramSize; addr++)
        {
            TreeItem item = _tree.CreateItem(root);
            item.SetText(1, $"0x{addr:X2}");
            _rows[addr] = item;
        }

        _tree.ItemMouseSelected += OnItemMouseSelected;
        AddChild(_tree);

        Label hint = new Label { Text = "Clique na coluna BP para alternar breakpoint; clique na instrução para ir à linha no editor.", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        hint.AddThemeColorOverride("font_color", UiThemeFactory.TextMuted);
        hint.AddThemeFontSizeOverride("font_size", 11);
        AddChild(hint);
    }

    public void RefreshView(NumberBase numberBase)
    {
        _base = numberBase;
        CpuSnapshot snap = _host.Cpu.Snapshot();
        AssemblyResult? asm = _host.LastAssembly;
        IReadOnlyDictionary<int, string>? labels = _host.GetReverseLabels();

        _bpSummaryLabel.Text = $"{_host.Breakpoints.Count} breakpoint(s)";

        for (int addr = 0; addr < WwpuCpu.ProgramSize; addr++)
        {
            TreeItem item = _rows[addr];
            ushort word = snap.ProgramMemory[addr];
            bool hasBp = _host.Breakpoints.Contains((byte)addr);
            bool isPc = addr == snap.Pc;
            bool isLinked = _linkedAddress == addr;

            item.SetText(0, hasBp ? "●" : "");
            item.SetCustomColor(0, UiThemeFactory.AccentErrorRed);

            item.SetText(1, numberBase == NumberBase.Decimal ? $"{addr,3}" : $"0x{addr:X2}");
            item.SetText(2, $"0x{word:X4}");

            string lineText = asm is { Success: true } && addr < asm.AddressToLine.Length
                ? $"L{asm.AddressToLine[addr]}"
                : "-";
            item.SetText(3, lineText);

            string disasm = Disassembler.Disassemble(word, labels);
            if (labels is not null && labels.TryGetValue(addr, out string? lbl))
            {
                disasm = $"{lbl}: {disasm}";
            }

            item.SetText(4, disasm);

            Color? bg = isPc
                ? UiThemeFactory.EditorCurrentPcLine
                : (isLinked ? new Color(0.24f, 0.24f, 0.34f, 0.55f) : null);

            for (int c = 0; c < 5; c++)
            {
                if (bg.HasValue)
                {
                    item.SetCustomBgColor(c, bg.Value);
                }
                else
                {
                    item.ClearCustomBgColor(c);
                }

                if (c > 0)
                {
                    Color fg = isPc
                        ? Colors.White
                        : (word == 0 ? UiThemeFactory.TextMuted : UiThemeFactory.TextPrimary);
                    item.SetCustomColor(c, fg);
                }
            }
        }

        if (_followPcCheck.ButtonPressed)
        {
            _tree.ScrollToItem(_rows[snap.Pc], true);
        }
    }

    public void HighlightSourceLine(int sourceLine1Based)
    {
        if (_host.LastAssembly is not { Success: true } asm)
        {
            return;
        }

        int? nextLinked = asm.LineToAddress.TryGetValue(sourceLine1Based, out int addr) ? addr : null;
        if (nextLinked == _linkedAddress)
        {
            return;
        }

        _linkedAddress = nextLinked;
        if (!Visible)
        {
            return;
        }

        RefreshView(_base);
        if (nextLinked.HasValue)
        {
            _suppressSelectionSignal = true;
            try
            {
                _tree.ScrollToItem(_rows[nextLinked.Value], true);
            }
            finally
            {
                _suppressSelectionSignal = false;
            }
        }
    }

    private void OnItemMouseSelected(Vector2 mousePosition, long mouseButtonIndex)
    {
        if (_suppressSelectionSignal || mouseButtonIndex != (long)MouseButton.Left)
        {
            return;
        }

        TreeItem? clicked = _tree.GetItemAtPosition(mousePosition) ?? _tree.GetSelected();
        int col = _tree.GetColumnAtPosition(mousePosition);
        if (col < 0)
        {
            col = _tree.GetSelectedColumn();
        }

        if (clicked is null)
        {
            return;
        }

        int addr = FindAddress(clicked);
        if (addr < 0)
        {
            return;
        }

        if (col == 0)
        {
            _host.ToggleBreakpoint((byte)addr);
            return;
        }

        _linkedAddress = addr;
        if (_host.LastAssembly is { Success: true } asm && addr < asm.AddressToLine.Length)
        {
            SourceLineRequested?.Invoke(asm.AddressToLine[addr]);
        }
    }

    private int FindAddress(TreeItem item)
    {
        for (int i = 0; i < _rows.Length; i++)
        {
            if (_rows[i] == item)
            {
                return i;
            }
        }

        return -1;
    }
}
