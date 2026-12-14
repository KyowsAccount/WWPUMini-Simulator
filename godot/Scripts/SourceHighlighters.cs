using Godot;
using Wwpu.Compiler;

namespace Wwpu.GodotApp;

/// <summary>Realce de sintaxe do editor conforme a linguagem escolhida (assembly, C ou Python).</summary>
internal static class SourceHighlighters
{
    private static readonly string[] CKeywords =
    {
        "if", "else", "while", "do", "for", "break", "continue", "return", "const", "static", "void", "true", "false"
    };

    private static readonly string[] CTypes =
    {
        "u8", "uint8_t", "int8_t", "byte", "bool", "char", "int", "short", "unsigned", "signed", "long"
    };

    private static readonly string[] PythonKeywords =
    {
        "if", "elif", "else", "while", "for", "in", "range", "break", "continue", "return", "def", "pass", "global",
        "and", "or", "not", "True", "False"
    };

    private static readonly string[] Builtins = { "inp", "out", "halt", "cfg", "len", "ord" };

    private static readonly string[] CfgModes = { "ZeroReg", "FlagsLock", "Debug", "RomMode", "IgnoreJMPs", "RCWCRAM", "SafeMode", "Bit7" };

    public static SyntaxHighlighter Create(SourceLanguage language)
    {
        if (language == SourceLanguage.Assembly)
        {
            return new AssemblySyntaxHighlighter();
        }

        CodeHighlighter highlighter = new()
        {
            NumberColor = AssemblySyntaxHighlighter.NumberColor,
            SymbolColor = AssemblySyntaxHighlighter.DefaultColor,
            FunctionColor = AssemblySyntaxHighlighter.DefaultColor,
            MemberVariableColor = AssemblySyntaxHighlighter.DefaultColor
        };

        bool python = language == SourceLanguage.Python;
        foreach (string word in python ? PythonKeywords : CKeywords)
        {
            highlighter.AddKeywordColor(word, AssemblySyntaxHighlighter.KeywordColor);
        }

        if (!python)
        {
            foreach (string type in CTypes)
            {
                highlighter.AddKeywordColor(type, AssemblySyntaxHighlighter.LabelColor);
            }
        }

        foreach (string name in Builtins)
        {
            highlighter.AddKeywordColor(name, AssemblySyntaxHighlighter.MnemonicColor);
        }

        foreach (string mode in CfgModes)
        {
            highlighter.AddKeywordColor(mode, AssemblySyntaxHighlighter.RegisterColor);
        }

        if (python)
        {
            highlighter.AddColorRegion("#", "", AssemblySyntaxHighlighter.CommentColor, lineOnly: true);
            highlighter.AddColorRegion("\"\"\"", "\"\"\"", AssemblySyntaxHighlighter.CommentColor);
            highlighter.AddColorRegion("\"", "\"", AssemblySyntaxHighlighter.RegisterColor);
            highlighter.AddColorRegion("'", "'", AssemblySyntaxHighlighter.RegisterColor);
        }
        else
        {
            highlighter.AddColorRegion("//", "", AssemblySyntaxHighlighter.CommentColor, lineOnly: true);
            highlighter.AddColorRegion("/*", "*/", AssemblySyntaxHighlighter.CommentColor);
            highlighter.AddColorRegion("#", "", AssemblySyntaxHighlighter.DirectiveColor, lineOnly: true);
            highlighter.AddColorRegion("'", "'", AssemblySyntaxHighlighter.RegisterColor);
        }

        return highlighter;
    }
}
