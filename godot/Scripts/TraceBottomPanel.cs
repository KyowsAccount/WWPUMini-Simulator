using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Godot;
using Wwpu.Core;

namespace Wwpu.GodotApp;

/// <summary>
/// Painel inferior recolhível do Trace de execução: buffer circular de 1000 linhas e exportação em CSV.
/// </summary>
public partial class TraceBottomPanel : PanelContainer
{
    private SimulatorHost _host = null!;
    private SimulatorSettings _settings = null!;
    private Tree _tree = null!;
    private TreeItem _root = null!;
    private Label _countLabel = null!;
    private Button _toggleBtn = null!;
    private FileDialog _csvDialog = null!;

    public void Initialize(SimulatorHost host, SimulatorSettings settings)
    {
        _host = host;
        _settings = settings;
        CustomMinimumSize = new Vector2(0, _settings.TraceExpanded ? 165 : 42);

        VBoxContainer box = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        box.AddThemeConstantOverride("separation", 4);
        AddChild(box);

        HBoxContainer header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 8);

        Label title = new Label { Text = "Log de execução (trace)", ThemeTypeVariation = UiThemeFactory.PanelTitle };

        _countLabel = new Label { Text = $"0/{SimulatorHost.MaxTraceLines} linhas", CustomMinimumSize = new Vector2(144, 0) };
        _countLabel.AddThemeColorOverride("font_color", UiThemeFactory.TextMuted);

        Button exportCsvBtn = new Button { Text = "Exportar CSV..." };
        exportCsvBtn.Pressed += () => _csvDialog.PopupCenteredRatio(0.6f);

        Button clearBtn = new Button { Text = "Limpar" };
        clearBtn.Pressed += () =>
        {
            _host.ClearTraces();
            Rebuild();
        };

        _toggleBtn = new Button { Text = _settings.TraceExpanded ? "Recolher" : "Expandir" };
        _toggleBtn.Pressed += OnToggle;

        header.AddChild(title);
        header.AddChild(_countLabel);
        header.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        header.AddChild(exportCsvBtn);
        header.AddChild(clearBtn);
        header.AddChild(_toggleBtn);
        box.AddChild(header);

        _tree = new Tree
        {
            AccessibilityName = "Log de execução",
            Columns = 5,
            ColumnTitlesVisible = true,
            HideRoot = true,
            Visible = _settings.TraceExpanded,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 115)
        };
        _tree.SetColumnTitle(0, "Ciclo");
        _tree.SetColumnCustomMinimumWidth(0, 60);
        _tree.SetColumnExpand(0, false);

        _tree.SetColumnTitle(1, "PC");
        _tree.SetColumnCustomMinimumWidth(1, 52);
        _tree.SetColumnExpand(1, false);

        _tree.SetColumnTitle(2, "Palavra");
        _tree.SetColumnCustomMinimumWidth(2, 66);
        _tree.SetColumnExpand(2, false);

        _tree.SetColumnTitle(3, "Mnemônico");
        _tree.SetColumnCustomMinimumWidth(3, 180);
        _tree.SetColumnExpand(3, false);

        _tree.SetColumnTitle(4, "Alterações / Avisos");
        _tree.SetColumnExpand(4, true);

        _root = _tree.CreateItem();
        box.AddChild(_tree);

        _csvDialog = new FileDialog
        {
            Title = "Exportar Trace em CSV",
            FileMode = FileDialog.FileModeEnum.SaveFile,
            Access = FileDialog.AccessEnum.Filesystem,
            UseNativeDialog = true
        };
        _csvDialog.AddFilter("*.csv", "Arquivo CSV");
        _csvDialog.FileSelected += OnExportCsvSelected;
        AddChild(_csvDialog);
    }

    public void AppendTraces(IReadOnlyList<StepTrace> traces)
    {
        if (traces.Count == 0)
        {
            return;
        }

        IReadOnlyDictionary<int, string>? labels = _host.GetReverseLabels();
        TreeItem? lastAdded = null;
        // Só as últimas MaxTraceLines linhas cabem no log: criar e apagar as anteriores congelava a UI em laços longos.
        int first = Math.Max(0, traces.Count - SimulatorHost.MaxTraceLines);
        for (int i = first; i < traces.Count; i++)
        {
            StepTrace t = traces[i];
            if (!t.Executed)
            {
                AddNoteRow(t.Warnings.IsEmpty ? "CPU parada." : string.Join("; ", t.Warnings), UiThemeFactory.AccentWarnAmber);
                continue;
            }

            if (_root.GetChildCount() >= SimulatorHost.MaxTraceLines)
            {
                _root.GetFirstChild()?.Free();
            }

            lastAdded = AddTraceRow(t, labels);
        }

        if (lastAdded is not null && _tree.Visible)
        {
            _tree.ScrollToItem(lastAdded, false);
        }

        UpdateCountLabel();
    }

    public void AppendNote(string message)
    {
        TreeItem item = AddNoteRow(message, UiThemeFactory.AccentWarnAmber);
        if (_tree.Visible)
        {
            _tree.ScrollToItem(item, false);
        }
    }

    public void Rebuild()
    {
        _tree.Clear();
        _root = _tree.CreateItem();
        IReadOnlyDictionary<int, string>? labels = _host.GetReverseLabels();
        TreeItem? lastAdded = null;
        foreach (StepTrace t in _host.Traces)
        {
            lastAdded = AddTraceRow(t, labels);
        }

        if (lastAdded is not null && _tree.Visible)
        {
            _tree.ScrollToItem(lastAdded, false);
        }

        UpdateCountLabel();
    }

    private TreeItem AddTraceRow(StepTrace t, IReadOnlyDictionary<int, string>? labels)
    {
        TreeItem item = _tree.CreateItem(_root);
        item.SetText(0, $"#{t.Cycle}");
        item.SetText(1, $"0x{t.PcBefore:X2}");
        item.SetText(2, $"0x{t.Word:X4}");
        item.SetText(3, Disassembler.Disassemble(t.Decoded, labels));
        item.SetText(4, SimulatorHost.FormatTraceChanges(t));

        if (!t.Warnings.IsEmpty)
        {
            item.SetCustomColor(4, UiThemeFactory.AccentWarnAmber);
        }
        else if (t.HaltedAfter)
        {
            item.SetCustomColor(3, UiThemeFactory.AccentWarnAmber);
        }

        return item;
    }

    private TreeItem AddNoteRow(string message, Color color)
    {
        if (_root.GetChildCount() >= SimulatorHost.MaxTraceLines)
        {
            _root.GetFirstChild()?.Free();
        }

        TreeItem item = _tree.CreateItem(_root);
        item.SetText(0, "-");
        item.SetText(3, "[aviso]");
        item.SetText(4, message);
        item.SetCustomColor(3, color);
        item.SetCustomColor(4, color);
        return item;
    }

    private void UpdateCountLabel() =>
        _countLabel.Text = $"{_host.Traces.Count}/{SimulatorHost.MaxTraceLines} linhas";

    private void OnToggle()
    {
        _settings.TraceExpanded = !_settings.TraceExpanded;
        _settings.Save();
        _tree.Visible = _settings.TraceExpanded;
        _toggleBtn.Text = _settings.TraceExpanded ? "Recolher" : "Expandir";
        CustomMinimumSize = new Vector2(0, _settings.TraceExpanded ? 165 : 42);
    }

    private void OnExportCsvSelected(string path)
    {
        if (string.IsNullOrEmpty(Path.GetExtension(path)))
        {
            path += ".csv";
        }

        try
        {
            File.WriteAllText(path, _host.ExportTracesCsv(), Encoding.UTF8);
            AppendNote($"Trace exportado para {Path.GetFileName(path)} ({_host.Traces.Count} linhas).");
        }
        catch (Exception ex)
        {
            AppendNote($"Erro ao exportar CSV: {ex.Message}");
        }
    }
}
