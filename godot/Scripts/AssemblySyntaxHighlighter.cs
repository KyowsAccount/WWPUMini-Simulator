using System;
using System.Collections.Generic;
using Godot;

namespace Wwpu.GodotApp;

/// <summary>Realce de sintaxe case-insensitive para o assembly da WWPU Mini.</summary>
public partial class AssemblySyntaxHighlighter : SyntaxHighlighter
{
    internal static readonly Color DefaultColor = new Color(0.847f, 0.871f, 0.914f);
    internal static readonly Color CommentColor = new Color(0.600f, 0.650f, 0.720f);
    internal static readonly Color MnemonicColor = new Color(0.510f, 0.667f, 1.000f);
    internal static readonly Color RegisterColor = new Color(0.969f, 0.549f, 0.424f);
    internal static readonly Color NumberColor = new Color(0.965f, 0.757f, 0.467f);
    internal static readonly Color LabelColor = new Color(0.498f, 0.859f, 0.792f);
    internal static readonly Color DirectiveColor = new Color(0.780f, 0.573f, 0.918f);
    internal static readonly Color KeywordColor = new Color(0.678f, 0.859f, 0.404f);
    internal static readonly Color BracketColor = new Color(0.537f, 0.867f, 1.000f);

    private static readonly HashSet<string> Mnemonics = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "NOP", "ADD", "SUB", "AND", "OR", "XOR", "ADI", "SUI",
        "NAND", "NOR", "XNOR", "STR", "LOD", "IN", "OUT",
        "JMP", "BRC", "LDI", "MOV", "HLT", "CFG", "STRX", "LODX"
    };

    private static readonly HashSet<string> Keywords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "OF", "NOF", "!OF", "ZF", "NZF", "!ZF", "PF", "NF",
        "ZeroReg", "FlagsLock", "Debug", "RomMode", "IgnoreJMPs", "RCWCRAM", "SafeMode", "Bit7"
    };

    public override Godot.Collections.Dictionary _GetLineSyntaxHighlighting(int line)
    {
        Godot.Collections.Dictionary map = new Godot.Collections.Dictionary();
        TextEdit? textEdit = GetTextEdit();
        if (textEdit is null || line < 0 || line >= textEdit.GetLineCount())
        {
            return map;
        }

        string text = textEdit.GetLine(line);
        if (string.IsNullOrEmpty(text))
        {
            return map;
        }

        int commentIdx = text.IndexOf(';');
        int codeEnd = commentIdx >= 0 ? commentIdx : text.Length;
        int i = 0;

        while (i < codeEnd)
        {
            char c = text[i];
            if (c == ' ' || c == '\t' || c == ',')
            {
                i++;
                continue;
            }

            if (c == '[' || c == ']')
            {
                AddSpan(map, i, i + 1, codeEnd, BracketColor);
                i++;
                continue;
            }

            if (c == '!' && i + 2 < codeEnd)
            {
                string excl = text.Substring(i, 3);
                if (Keywords.Contains(excl))
                {
                    AddSpan(map, i, i + 3, codeEnd, KeywordColor);
                    i += 3;
                    continue;
                }
            }

            if (c == '.' && i + 1 < codeEnd && char.IsAsciiLetter(text[i + 1]))
            {
                int start = i++;
                while (i < codeEnd && (char.IsAsciiLetterOrDigit(text[i]) || text[i] == '_'))
                {
                    i++;
                }

                AddSpan(map, start, i, codeEnd, DirectiveColor);
                continue;
            }

            if (char.IsAsciiDigit(c))
            {
                int start = i++;
                while (i < codeEnd && (char.IsAsciiLetterOrDigit(text[i]) || text[i] == '_'))
                {
                    i++;
                }

                AddSpan(map, start, i, codeEnd, NumberColor);
                continue;
            }

            if (char.IsAsciiLetter(c) || c == '_')
            {
                int start = i++;
                while (i < codeEnd && (char.IsAsciiLetterOrDigit(text[i]) || text[i] == '_'))
                {
                    i++;
                }

                string word = text.Substring(start, i - start);
                if (i < codeEnd && text[i] == ':')
                {
                    AddSpan(map, start, i + 1, codeEnd, LabelColor);
                    i++;
                }
                else if (IsRegister(word))
                {
                    AddSpan(map, start, i, codeEnd, RegisterColor);
                }
                else if (Mnemonics.Contains(word))
                {
                    AddSpan(map, start, i, codeEnd, MnemonicColor);
                }
                else if (Keywords.Contains(word))
                {
                    AddSpan(map, start, i, codeEnd, KeywordColor);
                }

                continue;
            }

            i++;
        }

        if (commentIdx >= 0)
        {
            map[commentIdx] = ColorEntry(CommentColor);
        }

        return map;
    }

    private static bool IsRegister(string token) =>
        token.Length == 2 && (token[0] == 'R' || token[0] == 'r') && token[1] >= '0' && token[1] <= '7';

    private static void AddSpan(Godot.Collections.Dictionary map, int start, int end, int codeEnd, Color color)
    {
        map[start] = ColorEntry(color);
        if (end < codeEnd)
        {
            map[end] = ColorEntry(DefaultColor);
        }
    }

    private static Godot.Collections.Dictionary ColorEntry(Color color) =>
        new Godot.Collections.Dictionary { ["color"] = color };
}
