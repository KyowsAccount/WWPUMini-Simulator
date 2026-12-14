using System;
using System.Collections.Generic;
using Godot;
using Wwpu.Compiler;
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
    private readonly List<int> _diagnosticColumnsOneBased = new List<int>();
    private bool _suppressBreakpointSignal;
    private CodeEdit _codeEdit = null!;
    private Label _statusLabel = null!;
    private ItemList _diagnosticsList = null!;
    private int? _pcLineZeroBased;
    private bool _suppressCaretSignal;
    private OptionButton _languageOption = null!;
    private Button _viewGeneratedButton = null!;
    private SourceLanguage _language = SourceLanguage.Assembly;

    public event Action<int>? CaretLineChanged;

    /// <summary>O usuário escolheu outra linguagem na lista (assembly, C ou Python).</summary>
    public event Action<SourceLanguage>? LanguageChanged;

    /// <summary>Clique em "Ver assembly gerado".</summary>
    public event Action? ViewGeneratedRequested;

    public SourceLanguage Language => _language;

    /// <summary>Troca a linguagem sem avisar ninguém (usado ao abrir um arquivo .c ou .py).</summary>
    public void SetLanguage(SourceLanguage language)
    {
        _language = language;
        _languageOption.Selected = (int)language;
        _codeEdit.SyntaxHighlighter = SourceHighlighters.Create(language);
    }

    /// <summary>Habilita "Ver assembly gerado" quando existe assembly gerado para o programa.</summary>
    public void SetGeneratedAvailable(bool available) => _viewGeneratedButton.Disabled = !available;

    /// <summary>Clique na margem de breakpoints; a linha é 1-based.</summary>
    public event Action<int>? BreakpointToggled;

    public string Text
    {
        get => _codeEdit.Text;
        set => _codeEdit.Text = value;
    }

    public bool HasEditorFocus() => _codeEdit.HasFocus();

    public void FocusSourceLine(int line1Based, bool grabFocus = false)
    {
        int zeroLine = Math.Clamp(line1Based - 1, 0, Math.Max(0, _codeEdit.GetLineCount() - 1));
        _suppressCaretSignal = true;
        try
        {
            _codeEdit.SetCaretLine(zeroLine);
            _codeEdit.CenterViewportToCaret();
        }
        finally
        {
            _suppressCaretSignal = false;
        }

        if (grabFocus)
        {
            _codeEdit.GrabFocus();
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
        Label title = new Label { Text = "Editor", ThemeTypeVariation = UiThemeFactory.PanelTitle };
        header.AddChild(title);
        header.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _statusLabel = new Label { Text = "Pronto" };
        _statusLabel.AddThemeColorOverride("font_color", UiThemeFactory.TextMuted);
        header.AddChild(_statusLabel);
        root.AddChild(header);

        HFlowContainer languageRow = new();
        languageRow.AddThemeConstantOverride("h_separation", 8);
        languageRow.AddThemeConstantOverride("v_separation", 6);
        languageRow.AddChild(new Label { Text = "Linguagem:" });
        _languageOption = new OptionButton
        {
            AccessibilityName = "Linguagem do programa",
            TooltipText = "Assembly da WWPU Mini, ou C / Python (o compilador gera o assembly ao apertar F5)."
        };
        _languageOption.AddItem("Assembly", (int)SourceLanguage.Assembly);
        _languageOption.AddItem("C", (int)SourceLanguage.C);
        _languageOption.AddItem("Python", (int)SourceLanguage.Python);
        _languageOption.ItemSelected += index =>
        {
            _language = (SourceLanguage)_languageOption.GetItemId((int)index);
            _codeEdit.SyntaxHighlighter = SourceHighlighters.Create(_language);
            LanguageChanged?.Invoke(_language);
        };
        languageRow.AddChild(_languageOption);
        _viewGeneratedButton = new Button
        {
            Text = "Ver assembly gerado",
            Disabled = true,
            TooltipText = "Mostra o assembly que o compilador gerou para o programa em C ou Python."
        };
        _viewGeneratedButton.Pressed += () => ViewGeneratedRequested?.Invoke();
        languageRow.AddChild(_viewGeneratedButton);
        root.AddChild(languageRow);

        _codeEdit = new CodeEdit
        {
            AccessibilityName = "Editor de código",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            GuttersDrawLineNumbers = true,
            GuttersDrawBreakpointsGutter = true,
            IndentAutomatic = false,
            SyntaxHighlighter = new AssemblySyntaxHighlighter(),
            Text = DefaultSampleProgram
        };
        _codeEdit.TextChanged += () =>
        {
            _statusLabel.Text = _language == SourceLanguage.Assembly
                ? "Modificado (Ctrl+S / F5 para montar)"
                : "Modificado (Ctrl+S / F5 para compilar)";
            _statusLabel.AddThemeColorOverride("font_color", UiThemeFactory.TextMuted);
        };
        _codeEdit.BreakpointToggled += line =>
        {
            if (!_suppressBreakpointSignal)
            {
                BreakpointToggled?.Invoke((int)line + 1);
            }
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
        _diagnosticColumnsOneBased.Clear();

        foreach (AssemblyDiagnostic err in result.Errors)
        {
            _diagnosticsList.AddItem($"[Erro {FormatPosition(err)}] {err.Message}");
            _diagnosticLinesOneBased.Add(err.Line);
            _diagnosticColumnsOneBased.Add(err.Column);
            int idx = err.Line - 1;
            if (idx >= 0 && idx < _codeEdit.GetLineCount())
            {
                _errorLinesZeroBased.Add(idx);
                _codeEdit.SetLineBackgroundColor(idx, UiThemeFactory.EditorErrorLine);
            }
        }

        foreach (AssemblyDiagnostic warn in result.Warnings)
        {
            _diagnosticsList.AddItem($"[Aviso {FormatPosition(warn)}] {warn.Message}");
            _diagnosticLinesOneBased.Add(warn.Line);
            _diagnosticColumnsOneBased.Add(warn.Column);
        }

        _diagnosticsList.Visible = _diagnosticsList.ItemCount > 0;
        if (result.Success)
        {
            string done = _language == SourceLanguage.Assembly ? "Montado" : "Compilado";
            _statusLabel.Text = result.Warnings.IsEmpty
                ? $"{done}: {result.Words.Length} palavra(s)"
                : $"{done} ({result.Words.Length} palavras, {result.Warnings.Length} aviso(s))";
            _statusLabel.AddThemeColorOverride("font_color", UiThemeFactory.AccentWriteGreen);
        }
        else
        {
            _statusLabel.Text = _language == SourceLanguage.Assembly
                ? $"{result.Errors.Length} erro(s) de montagem"
                : $"{result.Errors.Length} erro(s) na compilação";
            _statusLabel.AddThemeColorOverride("font_color", UiThemeFactory.AccentErrorRed);
        }
    }

    public void ShowHexLoadStatus(HexLoadResult result)
    {
        ClearLineHighlights();
        _errorLinesZeroBased.Clear();
        _diagnosticsList.Clear();
        _diagnosticLinesOneBased.Clear();
        _diagnosticColumnsOneBased.Clear();

        foreach (AssemblyDiagnostic err in result.Errors)
        {
            _diagnosticsList.AddItem($"[Hex L{err.Line}] {err.Message}");
            _diagnosticLinesOneBased.Add(err.Line);
            _diagnosticColumnsOneBased.Add(0);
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
        int column = _diagnosticColumnsOneBased[idx];
        if (column > 0)
        {
            _codeEdit.SetCaretColumn(column - 1);
        }

        _codeEdit.CenterViewportToCaret();
    }

    private static string FormatPosition(AssemblyDiagnostic d) =>
        d.Column > 0 ? $"L{d.Line}:C{d.Column}" : $"L{d.Line}";

    /// <summary>Linha do cursor (1-based), para atalhos de teclado como F9.</summary>
    public int CaretLine1Based => _codeEdit.GetCaretLine(0) + 1;

    /// <summary>Marca na margem do editor as linhas (1-based) com breakpoint, sem disparar o evento.</summary>
    public void SetBreakpointLines(IReadOnlySet<int> lines1Based)
    {
        _suppressBreakpointSignal = true;
        try
        {
            for (int i = 0; i < _codeEdit.GetLineCount(); i++)
            {
                bool wanted = lines1Based.Contains(i + 1);
                if (_codeEdit.IsLineBreakpointed(i) != wanted)
                {
                    _codeEdit.SetLineAsBreakpoint(i, wanted);
                }
            }
        }
        finally
        {
            _suppressBreakpointSignal = false;
        }
    }
}
