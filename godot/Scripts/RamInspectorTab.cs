using System;
using System.Text;
using Godot;
using Wwpu.Core;

namespace Wwpu.GodotApp;

/// <summary>
/// Aba "RAM": grade 16×8 (128 bytes) em hexadecimal + coluna ASCII, último acesso destacado,
/// busca por endereço e edição por duplo clique.
/// </summary>
public partial class RamInspectorTab : VBoxContainer
{
    private const int RowCount = 16;
    private const int ColBytes = 8;

    private SimulatorHost _host = null!;
    private NumberBase _base = NumberBase.Hexadecimal;
    private readonly TreeItem[] _rows = new TreeItem[RowCount];

    private LineEdit _searchEdit = null!;
    private Label _lastAccessLabel = null!;
    private Label _selectedCellLabel = null!;
    private Tree _tree = null!;

    private ConfirmationDialog _editDialog = null!;
    private LineEdit _editValueInput = null!;
    private byte _editingAddress;
    private byte? _selectedAddress;

    public void Initialize(SimulatorHost host)
    {
        _host = host;
        Name = "RAM";
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        AddThemeConstantOverride("separation", 6);

        HBoxContainer toolbar = new HBoxContainer();
        toolbar.AddThemeConstantOverride("separation", 6);
        Label searchLbl = new Label { Text = "Buscar end.:" };
        _searchEdit = new LineEdit
        {
            AccessibilityName = "Endereço de RAM",
            PlaceholderText = "0..127 / 0x..",
            CustomMinimumSize = new Vector2(115, 0)
        };
        _searchEdit.TextSubmitted += _ => OnSearchAddress();

        Button goBtn = new Button { Text = "Ir" };
        goBtn.Pressed += OnSearchAddress;

        _lastAccessLabel = new Label
        {
            Text = "Último acesso: -",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(100, 0),
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _lastAccessLabel.AddThemeColorOverride("font_color", UiThemeFactory.TextMuted);

        toolbar.AddChild(searchLbl);
        toolbar.AddChild(_searchEdit);
        toolbar.AddChild(goBtn);
        toolbar.AddChild(_lastAccessLabel);
        AddChild(toolbar);

        _tree = new Tree
        {
            Columns = 10,
            ColumnTitlesVisible = true,
            HideRoot = true,
            SelectMode = Tree.SelectModeEnum.Single,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        _tree.SetColumnTitle(0, "End.");
        _tree.SetColumnCustomMinimumWidth(0, 52);
        _tree.SetColumnExpand(0, false);

        for (int c = 0; c < ColBytes; c++)
        {
            int col = c + 1;
            _tree.SetColumnTitle(col, $"+{c}");
            _tree.SetColumnCustomMinimumWidth(col, 34);
            _tree.SetColumnExpand(col, true);
        }

        _tree.SetColumnTitle(9, "ASCII");
        _tree.SetColumnCustomMinimumWidth(9, 86);
        _tree.SetColumnExpand(9, false);

        TreeItem root = _tree.CreateItem();
        for (int r = 0; r < RowCount; r++)
        {
            TreeItem item = _tree.CreateItem(root);
            item.SetText(0, $"0x{r * ColBytes:X2}");
            item.SetCustomColor(0, UiThemeFactory.TextMuted);
            _rows[r] = item;
        }

        _tree.CellSelected += OnCellSelected;
        _tree.ItemActivated += OnCellActivated;
        AddChild(_tree);

        _selectedCellLabel = new Label
        {
            Text = "Enter ou duplo clique na célula para editar (0..255, 0x.. ou 0b..).",
            CustomMinimumSize = new Vector2(320, 0),
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _selectedCellLabel.AddThemeColorOverride("font_color", UiThemeFactory.TextMuted);
        _selectedCellLabel.AddThemeFontSizeOverride("font_size", 11);
        AddChild(_selectedCellLabel);

        BuildEditDialog();
    }

    public void RefreshView(NumberBase numberBase)
    {
        _base = numberBase;
        CpuSnapshot snap = _host.Cpu.Snapshot();
        RamAccess? lastRam = _host.LastTrace?.Ram;

        if (lastRam is not null)
        {
            string kind = lastRam.Kind == RamAccessKind.Write ? "Escrita" : "Leitura";
            string indirectTag = lastRam.Indirect ? " (indireto)" : string.Empty;
            string blockedTag = lastRam.Kind == RamAccessKind.Write && !lastRam.Applied ? " [bloqueada]" : string.Empty;
            _lastAccessLabel.Text = $"Último acesso: {kind}{indirectTag} [0x{lastRam.Address:X2}] = {NumberFormatter.FormatByte(lastRam.ValueOut, _base)}{blockedTag}";
            _lastAccessLabel.AddThemeColorOverride(
                "font_color",
                lastRam.Kind == RamAccessKind.Write
                    ? (lastRam.Applied ? UiThemeFactory.AccentWriteGreen : UiThemeFactory.AccentWarnAmber)
                    : UiThemeFactory.AccentReadBlue);
        }
        else
        {
            _lastAccessLabel.Text = "Último acesso: -";
            _lastAccessLabel.AddThemeColorOverride("font_color", UiThemeFactory.TextMuted);
        }

        for (int r = 0; r < RowCount; r++)
        {
            TreeItem item = _rows[r];
            StringBuilder ascii = new StringBuilder(ColBytes);
            for (int c = 0; c < ColBytes; c++)
            {
                int addr = r * ColBytes + c;
                byte val = snap.Ram[addr];
                int col = c + 1;
                item.SetText(col, $"{val:X2}");
                ascii.Append(NumberFormatter.ToAsciiChar(val));

                if (lastRam is not null && lastRam.Address == addr)
                {
                    Color color = lastRam.Kind == RamAccessKind.Write
                        ? (lastRam.Applied ? UiThemeFactory.AccentWriteGreen : UiThemeFactory.AccentWarnAmber)
                        : UiThemeFactory.AccentReadBlue;
                    item.SetCustomColor(col, color);
                    item.SetCustomBgColor(col, new Color(color.R, color.G, color.B, 0.18f));
                }
                else
                {
                    item.SetCustomColor(col, val == 0 ? UiThemeFactory.TextMuted : UiThemeFactory.TextPrimary);
                    item.ClearCustomBgColor(col);
                }
            }

            item.SetText(9, ascii.ToString());
        }

        UpdateSelectedSummary(snap);
    }

    private void OnSearchAddress()
    {
        if (!NumberFormatter.TryParseByte(_searchEdit.Text, out byte addr) || addr >= WwpuCpu.RamSize)
        {
            _selectedCellLabel.Text = "Endereço inválido para busca (esperado 0..127 ou 0x00..0x7F).";
            _selectedCellLabel.AddThemeColorOverride("font_color", UiThemeFactory.AccentErrorRed);
            return;
        }

        int row = addr / ColBytes;
        int col = (addr % ColBytes) + 1;
        _selectedAddress = addr;
        _rows[row].Select(col);
        _tree.ScrollToItem(_rows[row], true);
        UpdateSelectedSummary(_host.Cpu.Snapshot());
    }

    private void OnCellSelected()
    {
        TreeItem? selected = _tree.GetSelected();
        int col = _tree.GetSelectedColumn();
        if (selected is null || col < 1 || col > ColBytes)
        {
            return;
        }

        int row = FindRowIndex(selected);
        if (row >= 0)
        {
            _selectedAddress = (byte)(row * ColBytes + (col - 1));
            UpdateSelectedSummary(_host.Cpu.Snapshot());
        }
    }

    private void OnCellActivated()
    {
        TreeItem? selected = _tree.GetSelected();
        int col = _tree.GetSelectedColumn();
        if (selected is null || col < 1 || col > ColBytes)
        {
            return;
        }

        int row = FindRowIndex(selected);
        if (row < 0)
        {
            return;
        }

        _editingAddress = (byte)(row * ColBytes + (col - 1));
        byte current = _host.Cpu.ReadRam(_editingAddress);
        _editDialog.Title = $"Editar RAM[0x{_editingAddress:X2}] ({_editingAddress})";
        _editValueInput.Text = NumberFormatter.FormatByte(current, _base);
        _editDialog.PopupCentered();
        _editValueInput.GrabFocus();
        _editValueInput.SelectAll();
    }

    private void BuildEditDialog()
    {
        _editDialog = new ConfirmationDialog { OkButtonText = "Gravar", CancelButtonText = "Cancelar" };
        VBoxContainer box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 6);
        box.AddChild(new Label { Text = "Novo byte (decimal, -128..255, 0x.. ou 0b..):" });
        _editValueInput = new LineEdit { AccessibilityName = "Novo valor da célula de RAM" };
        _editValueInput.TextSubmitted += _ =>
        {
            CommitEdit();
            _editDialog.Hide();
        };
        box.AddChild(_editValueInput);
        _editDialog.AddChild(box);
        _editDialog.Confirmed += CommitEdit;
        AddChild(_editDialog);
    }

    private void CommitEdit()
    {
        if (!NumberFormatter.TryParseByte(_editValueInput.Text, out byte newValue))
        {
            _selectedCellLabel.Text = $"Valor inválido: '{_editValueInput.Text}'.";
            _selectedCellLabel.AddThemeColorOverride("font_color", UiThemeFactory.AccentErrorRed);
            return;
        }

        _selectedAddress = _editingAddress;
        _host.SetBenchRam(_editingAddress, newValue);
    }

    private void UpdateSelectedSummary(CpuSnapshot snap)
    {
        if (!_selectedAddress.HasValue)
        {
            return;
        }

        byte addr = _selectedAddress.Value;
        byte val = snap.Ram[addr];
        _selectedCellLabel.Text =
            $"RAM[{addr} / 0x{addr:X2}] = {NumberFormatter.FormatByte(val, _base)} | " +
            $"Dec={val} Hex=0x{val:X2} Bin={NumberFormatter.FormatBinary8(val)} ASCII='{NumberFormatter.ToAsciiChar(val)}' (duplo clique edita)";
        _selectedCellLabel.AddThemeColorOverride("font_color", UiThemeFactory.TextPrimary);
    }

    private int FindRowIndex(TreeItem item)
    {
        for (int r = 0; r < RowCount; r++)
        {
            if (_rows[r] == item)
            {
                return r;
            }
        }

        return -1;
    }
}
