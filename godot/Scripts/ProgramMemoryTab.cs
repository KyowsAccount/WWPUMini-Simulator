using System;
using System.Collections.Generic;
using Godot;
using Wwpu.Core;

namespace Wwpu.GodotApp;

/// <summary>
/// Aba "Programa (PM)": páginas de 256 endereços com palavra em hex e desmontagem (programas com mais de 256 palavras ganham
/// um seletor de página), linha do PC destacada, breakpoints por clique e ligação endereço ↔ linha do código-fonte.
/// </summary>
public partial class ProgramMemoryTab : VBoxContainer
{
    private SimulatorHost _host = null!;
    private NumberBase _base = NumberBase.Hexadecimal;
    private readonly TreeItem[] _rows = new TreeItem[WwpuCpu.ProgramSize];

    private CheckBox _followPcCheck = null!;
    private HBoxContainer _pageBox = null!;
    private SpinBox _pageSpin = null!;
    private int _page;
    private bool _suppressPageSignal;
    private Label _bpSummaryLabel = null!;
    private Tree _tree = null!;
    private int? _linkedAddress;
    private bool _suppressSelectionSignal;

    /// <summary>Linha do editor pedida pela PM; o segundo valor é verdadeiro quando veio do teclado (Enter) e o foco deve ir ao editor.</summary>
    public event Action<int, bool>? SourceLineRequested;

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
            List<int> copy = new List<int>(_host.Breakpoints);
            foreach (int bp in copy)
            {
                _host.ToggleBreakpoint(bp);
            }
        };

        _bpSummaryLabel = new Label { Text = "0 breakpoints", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _bpSummaryLabel.AddThemeColorOverride("font_color", UiThemeFactory.TextMuted);

        _pageBox = new HBoxContainer { Visible = false };
        _pageBox.AddThemeConstantOverride("separation", 4);
        _pageSpin = new SpinBox
        {
            AccessibilityName = "Página da memória de programa",
            TooltipText = "A memória de programa tem páginas de 256 palavras. O PAGE escolhe a página dos saltos.",
            MinValue = 0,
            MaxValue = 0,
            Step = 1,
            CustomMinimumSize = new Vector2(80, 0)
        };
        _pageSpin.ValueChanged += value =>
        {
            if (_suppressPageSignal)
            {
                return;
            }

            _page = (int)value;
            _followPcCheck.SetPressedNoSignal(false); // escolher a página à mão desliga o "Seguir PC"
            RefreshView(_base);
        };
        _pageBox.AddChild(new Label { Text = "Página:" });
        _pageBox.AddChild(_pageSpin);

        toolbar.AddChild(_followPcCheck);
        toolbar.AddChild(_pageBox);
        toolbar.AddChild(clearBpBtn);
        toolbar.AddChild(_bpSummaryLabel);
        AddChild(toolbar);

        _tree = new Tree
        {
            AccessibilityName = "Memória de programa",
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
        _tree.GuiInput += OnTreeInput;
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
        IReadOnlyDictionary<int, string>? labels = _host.GetReverseLabels();

        _bpSummaryLabel.Text = $"{_host.Breakpoints.Count} breakpoint(s)";

        int pages = Math.Max(1, snap.ProgramMemory.Length / WwpuCpu.ProgramSize);
        _pageBox.Visible = pages > 1;
        if (_followPcCheck.ButtonPressed)
        {
            _page = snap.Pc >> 8;
        }

        _page = Math.Clamp(_page, 0, pages - 1);
        _suppressPageSignal = true;
        _pageSpin.MaxValue = pages - 1;
        _pageSpin.Value = _page;
        _suppressPageSignal = false;

        // 0b11111111 e os endereços com mais de 8 bits são mais largos que 0xFF
        _tree.SetColumnCustomMinimumWidth(1, numberBase == NumberBase.Binary ? (pages > 1 ? 150 : 100) : (pages > 1 ? 68 : 56));

        for (int i = 0; i < WwpuCpu.ProgramSize; i++)
        {
            int addr = _page * WwpuCpu.ProgramSize + i;
            TreeItem item = _rows[i];
            ushort word = snap.ProgramMemory[addr];
            bool hasBp = _host.Breakpoints.Contains(addr);
            bool isPc = addr == snap.Pc;
            bool isLinked = _linkedAddress == addr;

            item.SetText(0, hasBp ? "●" : "");
            item.SetCustomColor(0, UiThemeFactory.AccentErrorRed);

            item.SetText(1, NumberFormatter.FormatAddress(addr, numberBase));
            item.SetText(2, $"0x{word:X4}");

            item.SetText(3, _host.GetSourceLine(addr) is int line ? $"L{line}" : "-");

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
            _tree.ScrollToItem(_rows[snap.Pc & 0xFF], true);
        }
    }

    public void HighlightSourceLine(int sourceLine1Based)
    {
        int? nextLinked = _host.GetProgramAddress(sourceLine1Based);
        if (nextLinked == _linkedAddress)
        {
            return;
        }

        _linkedAddress = nextLinked;
        if (!Visible)
        {
            return;
        }

        if (nextLinked.HasValue && !_followPcCheck.ButtonPressed)
        {
            _page = nextLinked.Value >> 8; // mostra a página da linha escolhida no editor
        }

        RefreshView(_base);
        if (nextLinked.HasValue && (nextLinked.Value >> 8) == _page)
        {
            _suppressSelectionSignal = true;
            try
            {
                _tree.ScrollToItem(_rows[nextLinked.Value & 0xFF], true);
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

        ActivateCell(clicked, col, fromKeyboard: false);
    }

    /// <summary>Enter na célula selecionada faz o mesmo que o clique: coluna BP alterna o breakpoint, as outras vão à linha do editor.</summary>
    private void OnTreeInput(InputEvent input)
    {
        if (input is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Enter or Key.KpEnter })
        {
            _tree.AcceptEvent();
            ActivateCell(_tree.GetSelected(), _tree.GetSelectedColumn(), fromKeyboard: true);
        }
    }

    private void ActivateCell(TreeItem? clicked, int col, bool fromKeyboard)
    {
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
            _host.ToggleBreakpoint(addr);
            return;
        }

        _linkedAddress = addr;
        if (_host.GetSourceLine(addr) is int line)
        {
            SourceLineRequested?.Invoke(line, fromKeyboard);
        }
    }

    private int FindAddress(TreeItem item)
    {
        for (int i = 0; i < _rows.Length; i++)
        {
            if (_rows[i] == item)
            {
                return _page * WwpuCpu.ProgramSize + i;
            }
        }

        return -1;
    }
}
