using System;
using System.Collections.Generic;
using Godot;
using Wwpu.Core;

namespace Wwpu.GodotApp;

/// <summary>Editor assembly com CodeEdit, números de linha, realce, erros e destaque da linha do PC.</summary>
public partial class AssemblyEditorPanel : PanelContainer
{
    public const string DefaultSampleProgram =
        "; Exemplo obrigatório A7 #15 — soma 127 + 1 (OF=0, PF=1, ZF=0)\n" +
        "    LDI R1, 127\n" +
        "    LDI R2, 1\n" +
        "    ADD R1, R2, R3\n" +
        "    HLT\n";

    private readonly HashSet<int> _errorLinesZeroBased = new HashSet<int>();
    private readonly List<int> _diagnosticLinesOneBased = new List<int>();
    private CodeEdit _codeEdit = null!;
    private Label _statusLabel = null!;
    private ItemList _diagnosticsList = null!;
    private int? _pcLineZeroBased;
    private bool _suppressCaretSignal;

    public event Action<int>? CaretLineChanged;

    public string Text
    {
        get => _codeEdit.Text;
        set => _codeEdit.Text = value;
    }

    public bool HasEditorFocus() => _codeEdit.HasFocus();

    public void FocusSourceLine(int line1Based)
    {
        int zeroLine = Math.Clamp(line1Based - 1, 0, Math.Max(0, _codeEdit.GetLineCount() - 1));
        _suppressCaretSignal = true;
        try
        {
            _codeEdit.GrabFocus();
            _codeEdit.SetCaretLine(zeroLine);
            _codeEdit.CenterViewportToCaret();
        }
        finally
        {
            _suppressCaretSignal = false;
        }
    }

    public void Initialize()
    {
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;

        VBoxContainer root = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        root.AddThemeConstantOverride("separation", 6);
        AddChild(root);

        HBoxContainer header = new HBoxContainer();
        Label title = new Label { Text = "EDITOR ASSEMBLY" };
        title.AddThemeColorOverride("font_color", UiThemeFactory.AccentReadBlue);
        header.AddChild(title);
        _statusLabel = new Label
        {
            Text = "Pronto",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(100, 0),
            HorizontalAlignment = HorizontalAlignment.Right,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _statusLabel.AddThemeColorOverride("font_color", UiThemeFactory.TextMuted);
        header.AddChild(_statusLabel);
        root.AddChild(header);

        _codeEdit = new CodeEdit
        {
            AccessibilityName = "Editor Assembly",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            GuttersDrawLineNumbers = true,
            IndentAutomatic = false,
            SyntaxHighlighter = new AssemblySyntaxHighlighter(),
            Text = DefaultSampleProgram
        };
        _codeEdit.TextChanged += () =>
        {
            _statusLabel.Text = "Modificado (Ctrl+S / F5 para montar)";
            _statusLabel.AddThemeColorOverride("font_color", UiThemeFactory.TextMuted);
        };
        _codeEdit.CaretChanged += () =>
        {
            if (!_suppressCaretSignal)
            {
                CaretLineChanged?.Invoke(_codeEdit.GetCaretLine(0) + 1);
            }
        };
        root.AddChild(_codeEdit);

        _diagnosticsList = new ItemList
        {
            Visible = false,
            CustomMinimumSize = new Vector2(0, 92)
        };
        _diagnosticsList.ItemSelected += OnDiagnosticSelected;
        root.AddChild(_diagnosticsList);
    }

    public void ApplyAssemblyResult(AssemblyResult result)
    {
        ClearLineHighlights();
        _errorLinesZeroBased.Clear();
        _diagnosticsList.Clear();
        _diagnosticLinesOneBased.Clear();

        foreach (AssemblyDiagnostic err in result.Errors)
        {
            _diagnosticsList.AddItem($"[Erro L{err.Line}] {err.Message}");
            _diagnosticLinesOneBased.Add(err.Line);
            int idx = err.Line - 1;
            if (idx >= 0 && idx < _codeEdit.GetLineCount())
            {
                _errorLinesZeroBased.Add(idx);
                _codeEdit.SetLineBackgroundColor(idx, UiThemeFactory.EditorErrorLine);
            }
        }

        foreach (AssemblyDiagnostic warn in result.Warnings)
        {
            _diagnosticsList.AddItem($"[Aviso L{warn.Line}] {warn.Message}");
            _diagnosticLinesOneBased.Add(warn.Line);
        }

        _diagnosticsList.Visible = _diagnosticsList.ItemCount > 0;
        if (result.Success)
        {
            _statusLabel.Text = result.Warnings.IsEmpty
                ? $"Montado: {result.Words.Length} {(result.Words.Length == 1 ? "palavra" : "palavras")}"
                : $"Montado ({result.Words.Length} palavras, {result.Warnings.Length} aviso(s))";
            _statusLabel.AddThemeColorOverride("font_color", UiThemeFactory.AccentWriteGreen);
        }
        else
        {
            _statusLabel.Text = $"{result.Errors.Length} erro(s) de montagem";
            _statusLabel.AddThemeColorOverride("font_color", UiThemeFactory.AccentErrorRed);
        }
    }

    public void ShowHexLoadStatus(HexLoadResult result)
    {
        ClearLineHighlights();
        _errorLinesZeroBased.Clear();
        _diagnosticsList.Clear();
        _diagnosticLinesOneBased.Clear();

        foreach (AssemblyDiagnostic err in result.Errors)
        {
            _diagnosticsList.AddItem($"[Hex L{err.Line}] {err.Message}");
            _diagnosticLinesOneBased.Add(err.Line);
        }

        _diagnosticsList.Visible = _diagnosticsList.ItemCount > 0;
        if (result.Success)
        {
            _statusLabel.Text = $".hex carregado: {result.Words.Length} palavra(s)";
            _statusLabel.AddThemeColorOverride("font_color", UiThemeFactory.AccentWriteGreen);
        }
        else
        {
            _statusLabel.Text = $"{result.Errors.Length} erro(s) no .hex";
            _statusLabel.AddThemeColorOverride("font_color", UiThemeFactory.AccentErrorRed);
        }
    }

    public void HighlightPcLine(int? line1Based)
    {
        int lineCount = _codeEdit.GetLineCount();
        if (_pcLineZeroBased.HasValue
            && _pcLineZeroBased.Value >= 0
            && _pcLineZeroBased.Value < lineCount
            && !_errorLinesZeroBased.Contains(_pcLineZeroBased.Value))
        {
            _codeEdit.SetLineBackgroundColor(_pcLineZeroBased.Value, new Color(0, 0, 0, 0));
        }

        _pcLineZeroBased = line1Based.HasValue ? line1Based.Value - 1 : null;
        if (_pcLineZeroBased.HasValue
            && _pcLineZeroBased.Value >= 0
            && _pcLineZeroBased.Value < lineCount
            && !_errorLinesZeroBased.Contains(_pcLineZeroBased.Value))
        {
            _codeEdit.SetLineBackgroundColor(_pcLineZeroBased.Value, UiThemeFactory.EditorCurrentPcLine);
        }
    }

    private void ClearLineHighlights()
    {
        _pcLineZeroBased = null;
        int lineCount = _codeEdit.GetLineCount();
        Color transparent = new Color(0, 0, 0, 0);
        for (int i = 0; i < lineCount; i++)
        {
            _codeEdit.SetLineBackgroundColor(i, transparent);
        }
    }

    private void OnDiagnosticSelected(long index)
    {
        int idx = (int)index;
        if (idx < 0 || idx >= _diagnosticLinesOneBased.Count)
        {
            return;
        }

        int zeroLine = Math.Clamp(_diagnosticLinesOneBased[idx] - 1, 0, Math.Max(0, _codeEdit.GetLineCount() - 1));
        _codeEdit.GrabFocus();
        _codeEdit.SetCaretLine(zeroLine);
        _codeEdit.CenterViewportToCaret();
    }
}
