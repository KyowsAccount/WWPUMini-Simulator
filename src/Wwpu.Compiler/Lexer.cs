using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Wwpu.Compiler;

public enum Tk
{
    Ident,
    Number,
    Str,
    Op,
    Newline,
    Indent,
    Dedent,
    Directive,
    Eof
}

public sealed record Token(Tk Kind, string Text, int Line, int Col, int Value = 0)
{
    public bool IsOp(string op) => Kind == Tk.Op && Text == op;

    public bool IsWord(string word) => Kind == Tk.Ident && Text == word;

    public override string ToString() => Kind switch
    {
        Tk.Eof => "fim do arquivo",
        Tk.Newline => "fim da linha",
        Tk.Indent => "recuo",
        Tk.Dedent => "fim do bloco",
        _ => $"'{Text}'"
    };
}

/// <summary>Léxico dos dois dialetos. C ignora quebras de linha; Python gera Newline/Indent/Dedent.</summary>
public sealed class Lexer
{
    private static readonly string[] Ops3 = { "<<=", ">>=", "//=" };

    private static readonly string[] Ops2 =
    {
        "<<", ">>", "<=", ">=", "==", "!=", "&&", "||", "++", "--", "+=", "-=", "*=", "/=", "%=", "&=", "|=", "^=", "//", "**", "->"
    };

    private const string Ops1 = "+-*/%&|^~!<>=(){}[];,?:.";

    private readonly string _src;
    private readonly bool _python;
    private int _pos;
    private int _line = 1;
    private int _lineStart;
    private readonly List<Token> _tokens = new();
    private readonly Stack<int> _indents = new();
    private int _depth;

    public Lexer(string source, bool python)
    {
        _src = source.Replace("\r\n", "\n").Replace('\r', '\n');
        _python = python;
        _indents.Push(0);
    }

    public static List<Token> Tokenize(string source, bool python) => new Lexer(source, python).Run();

    private int Col => _pos - _lineStart + 1;

    private char Cur => _pos < _src.Length ? _src[_pos] : '\0';

    private char Peek(int n = 1) => _pos + n < _src.Length ? _src[_pos + n] : '\0';

    private List<Token> Run()
    {
        bool lineStart = true;
        while (_pos < _src.Length)
        {
            if (lineStart && _python && _depth == 0)
            {
                if (!HandleIndentation())
                {
                    continue; // linha vazia ou só comentário
                }

                lineStart = false;
            }

            char c = Cur;
            if (c == '\n')
            {
                _pos++;
                if (_python && _depth == 0 && LastIsContent())
                {
                    _tokens.Add(new Token(Tk.Newline, "\n", _line, 1));
                }

                _line++;
                _lineStart = _pos;
                lineStart = true;
                continue;
            }

            if (c == ' ' || c == '\t')
            {
                _pos++;
                continue;
            }

            if (c == '\\' && Peek() == '\n')
            {
                _pos += 2;
                _line++;
                _lineStart = _pos;
                continue;
            }

            if (_python && c == '#')
            {
                SkipLine();
                continue;
            }

            if (!_python && c == '/' && Peek() == '/')
            {
                SkipLine();
                continue;
            }

            if (!_python && c == '/' && Peek() == '*')
            {
                SkipBlockComment();
                continue;
            }

            if (!_python && c == '#' && IsFirstOnLine())
            {
                ReadDirective();
                continue;
            }

            if (char.IsAsciiLetter(c) || c == '_')
            {
                int start = _pos;
                int col = Col;
                while (char.IsAsciiLetterOrDigit(Cur) || Cur == '_')
                {
                    _pos++;
                }

                _tokens.Add(new Token(Tk.Ident, _src[start.._pos], _line, col));
                continue;
            }

            if (char.IsAsciiDigit(c))
            {
                ReadNumber();
                continue;
            }

            if (c == '\'' || c == '"')
            {
                ReadQuoted();
                continue;
            }

            ReadOperator();
        }

        if (_python && LastIsContent())
        {
            _tokens.Add(new Token(Tk.Newline, "\n", _line, Col));
        }

        while (_python && _indents.Count > 1)
        {
            _indents.Pop();
            _tokens.Add(new Token(Tk.Dedent, "", _line, 1));
        }

        _tokens.Add(new Token(Tk.Eof, "", _line, Col));
        return _tokens;
    }

    private bool LastIsContent() =>
        _tokens.Count > 0 && _tokens[^1].Kind is not (Tk.Newline or Tk.Indent or Tk.Dedent);

    private bool IsFirstOnLine()
    {
        for (int i = _lineStart; i < _pos; i++)
        {
            if (_src[i] != ' ' && _src[i] != '\t')
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Mede o recuo da linha; devolve false se a linha for vazia/comentário (já consumida).</summary>
    private bool HandleIndentation()
    {
        int width = 0;
        int p = _pos;
        while (p < _src.Length && (_src[p] == ' ' || _src[p] == '\t'))
        {
            width = _src[p] == '\t' ? (width / 8 + 1) * 8 : width + 1;
            p++;
        }

        if (p >= _src.Length)
        {
            _pos = p;
            return false;
        }

        if (_src[p] == '\n' || _src[p] == '#')
        {
            _pos = p;
            if (_src[p] == '#')
            {
                SkipLine();
            }

            if (Cur == '\n')
            {
                _pos++;
                _line++;
                _lineStart = _pos;
            }

            return false;
        }

        _pos = p;
        int col = Col;
        if (width > _indents.Peek())
        {
            _indents.Push(width);
            _tokens.Add(new Token(Tk.Indent, "", _line, col));
        }
        else
        {
            while (width < _indents.Peek())
            {
                _indents.Pop();
                _tokens.Add(new Token(Tk.Dedent, "", _line, col));
            }

            if (width != _indents.Peek())
            {
                throw new CompileException(_line, col, "Recuo inconsistente: este bloco não alinha com nenhum anterior.");
            }
        }

        return true;
    }

    private void SkipLine()
    {
        while (_pos < _src.Length && Cur != '\n')
        {
            _pos++;
        }
    }

    private void SkipBlockComment()
    {
        int line = _line;
        int col = Col;
        _pos += 2;
        while (_pos < _src.Length && !(Cur == '*' && Peek() == '/'))
        {
            if (Cur == '\n')
            {
                _line++;
                _lineStart = _pos + 1;
            }

            _pos++;
        }

        if (_pos >= _src.Length)
        {
            throw new CompileException(line, col, "Comentário /* ... */ não termina.");
        }

        _pos += 2;
    }

    private void ReadDirective()
    {
        int col = Col;
        _pos++; // '#'
        int start = _pos;
        SkipLine();
        _tokens.Add(new Token(Tk.Directive, _src[start.._pos].Trim(), _line, col));
    }

    private void ReadNumber()
    {
        int start = _pos;
        int col = Col;
        int value;
        if (Cur == '0' && (Peek() == 'x' || Peek() == 'X'))
        {
            _pos += 2;
            int s = _pos;
            while (Uri.IsHexDigit(Cur) || Cur == '_')
            {
                _pos++;
            }

            value = ParseRadix(_src[s.._pos], 16, col);
        }
        else if (Cur == '0' && (Peek() == 'b' || Peek() == 'B'))
        {
            _pos += 2;
            int s = _pos;
            while (Cur == '0' || Cur == '1' || Cur == '_')
            {
                _pos++;
            }

            value = ParseRadix(_src[s.._pos], 2, col);
        }
        else
        {
            while (char.IsAsciiDigit(Cur) || Cur == '_')
            {
                _pos++;
            }

            value = ParseRadix(_src[start.._pos], 10, col);
        }

        // sufixos de C (u, U, l, L) são aceitos e ignorados
        while (!_python && (Cur == 'u' || Cur == 'U' || Cur == 'l' || Cur == 'L'))
        {
            _pos++;
        }

        if (char.IsAsciiLetter(Cur))
        {
            throw new CompileException(_line, col, $"Número inválido: '{_src[start..(_pos + 1)]}'.");
        }

        _tokens.Add(new Token(Tk.Number, _src[start.._pos], _line, col, value));
    }

    private int ParseRadix(string digits, int radix, int col)
    {
        digits = digits.Replace("_", "");
        if (digits.Length == 0)
        {
            throw new CompileException(_line, col, "Número sem dígitos.");
        }

        long v = 0;
        foreach (char ch in digits)
        {
            v = v * radix + int.Parse(ch.ToString(), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            if (v > 1_000_000)
            {
                break; // o valor exato não importa: qualquer coisa acima de 255 é rejeitada adiante
            }
        }

        return (int)Math.Min(v, 1_000_000);
    }

    private void ReadQuoted()
    {
        char quote = Cur;
        int line = _line;
        int col = Col;
        _pos++;
        StringBuilder sb = new();
        while (_pos < _src.Length && Cur != quote)
        {
            if (Cur == '\n')
            {
                throw new CompileException(line, col, "Texto entre aspas não termina na mesma linha.");
            }

            if (Cur == '\\')
            {
                _pos++;
                sb.Append(Cur switch { 'n' => '\n', 't' => '\t', '0' => '\0', 'r' => '\r', var other => other });
                _pos++;
                continue;
            }

            sb.Append(Cur);
            _pos++;
        }

        if (_pos >= _src.Length)
        {
            throw new CompileException(line, col, "Texto entre aspas não termina.");
        }

        _pos++;

        // aspas triplas de Python (docstring): consome o resto, como texto
        if (_python)
        {
            if (sb.Length == 0 && Cur == quote && Peek() == quote)
            {
                _pos += 2;
                int start = _pos;
                string closing = new string(quote, 3);
                int end = _src.IndexOf(closing, _pos, StringComparison.Ordinal);
                if (end < 0)
                {
                    throw new CompileException(line, col, "Texto de três aspas não termina.");
                }

                for (int i = start; i < end; i++)
                {
                    if (_src[i] == '\n')
                    {
                        _line++;
                        _lineStart = i + 1;
                    }
                }

                string body = _src[start..end];
                _pos = end + 3;
                _tokens.Add(new Token(Tk.Str, body, line, col));
                return;
            }
        }

        string text = sb.ToString();
        if (!_python && quote == '\'')
        {
            if (text.Length != 1)
            {
                throw new CompileException(line, col, "Caractere entre aspas simples precisa ter exatamente um caractere.");
            }

            _tokens.Add(new Token(Tk.Number, $"'{text}'", line, col, text[0]));
            return;
        }

        _tokens.Add(new Token(Tk.Str, text, line, col));
    }

    private void ReadOperator()
    {
        int col = Col;
        foreach (string op in Ops3)
        {
            if (string.CompareOrdinal(_src, _pos, op, 0, 3) == 0)
            {
                Emit(op, col);
                return;
            }
        }

        foreach (string op in Ops2)
        {
            if (string.CompareOrdinal(_src, _pos, op, 0, 2) == 0)
            {
                Emit(op, col);
                return;
            }
        }

        if (Ops1.Contains(Cur))
        {
            Emit(Cur.ToString(), col);
            return;
        }

        throw new CompileException(_line, col, $"Caractere inesperado: '{Cur}'.");
    }

    private void Emit(string op, int col)
    {
        _pos += op.Length;
        if (op is "(" or "[" or "{")
        {
            _depth++;
        }
        else if (op is ")" or "]" or "}")
        {
            _depth = Math.Max(0, _depth - 1);
        }

        _tokens.Add(new Token(Tk.Op, op, _line, col));
    }
}
