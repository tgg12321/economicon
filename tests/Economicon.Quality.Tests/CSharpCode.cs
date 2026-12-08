// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Quality.Tests;

/// <summary>
/// A C# source with its comments and the text of its literals blanked out, a space for a character and
/// newlines left alone, so the result's lines still line up with the source's. What a word search over the
/// result finds is code: an interpolated string's holes are code and stay, its text does not.
/// </summary>
internal sealed class CSharpCode
{
    private readonly char[] _code;
    private readonly string _file;
    private int _at;

    private CSharpCode(string file, string source)
    {
        _file = file;
        _code = source.ToCharArray();
    }

    /// <summary>
    /// Reads <paramref name="source"/>, named <paramref name="file"/> in any message. Verbatim (<c>@"</c>)
    /// and raw (<c>"""</c>) string literals are the boundary: no source this reads holds one, and rather
    /// than read one wrongly it throws naming the file and the line.
    /// </summary>
    public static string WithoutCommentsOrLiteralText(string file, string source)
    {
        var reader = new CSharpCode(file, source);
        reader.Read();

        return new string(reader._code);
    }

    private void Read()
    {
        while (_at < _code.Length)
        {
            if (_code[_at] == '/' && Ahead(1) == '/')
            {
                Blank(EndOfLine());
            }
            else if (_code[_at] == '/' && Ahead(1) == '*')
            {
                Blank(PastBlockComment());
            }
            else if (_code[_at] == '\'')
            {
                Blank(PastLiteral(_at + 1));
            }
            else if (_code[_at] == '"')
            {
                RejectRawStringAt(_at);
                Blank(PastLiteral(_at + 1));
            }
            else if (_code[_at] == '$' && Ahead(1) == '"')
            {
                RejectRawStringAt(_at + 1);
                ReadInterpolatedString();
            }
            else if ((_code[_at] == '@' && Ahead(1) == '"') || (_code[_at] == '$' && Ahead(1) is '@' or '$'))
            {
                throw Unreadable("a verbatim or raw string literal");
            }
            else
            {
                _at++;
            }
        }
    }

    // The text between the holes is blanked and the holes are left as the code they are, so a call inside
    // one is still found. Braces are counted, so a hole holding braces of its own ends where it should.
    private void ReadInterpolatedString()
    {
        Blank(_at + 2);
        while (_at < _code.Length && _code[_at] != '"')
        {
            if (_code[_at] == '{' && Ahead(1) == '{')
            {
                Blank(_at + 2);
            }
            else if (_code[_at] == '{')
            {
                _at = PastHole();
            }
            else
            {
                Blank(_code[_at] == '\\' ? _at + 2 : _at + 1);
            }
        }

        if (_at < _code.Length)
        {
            _at++;
        }
    }

    private int PastHole()
    {
        var depth = 0;
        var end = _at;
        while (end < _code.Length)
        {
            if (_code[end] == '"')
            {
                RejectRawStringAt(end);
                _at = end;
                Blank(PastLiteral(end + 1));
                end = _at;
                continue;
            }

            depth += _code[end] switch { '{' => 1, '}' => -1, _ => 0 };
            end++;
            if (depth == 0)
            {
                return end;
            }
        }

        return end;
    }

    // One past the closing quote or apostrophe of a literal that started at the character before
    // <paramref name="from"/>, with a backslash taking the character after it out of the reckoning.
    private int PastLiteral(int from)
    {
        var closing = _code[from - 1];
        for (var end = from; end < _code.Length; end++)
        {
            if (_code[end] == '\\')
            {
                end++;
            }
            else if (_code[end] == closing)
            {
                return end + 1;
            }
        }

        return _code.Length;
    }

    private int EndOfLine()
    {
        var end = Array.IndexOf(_code, '\n', _at);

        return end < 0 ? _code.Length : end;
    }

    private int PastBlockComment()
    {
        for (var end = _at + 2; end + 1 < _code.Length; end++)
        {
            if (_code[end] == '*' && _code[end + 1] == '/')
            {
                return end + 2;
            }
        }

        return _code.Length;
    }

    private char Ahead(int offset) => _at + offset < _code.Length ? _code[_at + offset] : '\0';

    private void Blank(int to)
    {
        for (; _at < to && _at < _code.Length; _at++)
        {
            if (_code[_at] != '\n')
            {
                _code[_at] = ' ';
            }
        }
    }

    private void RejectRawStringAt(int quote)
    {
        if (quote + 2 < _code.Length && _code[quote + 1] == '"' && _code[quote + 2] == '"')
        {
            _at = quote;
            throw Unreadable("a verbatim or raw string literal");
        }
    }

    private InvalidOperationException Unreadable(string what) =>
        new($"{_file}:{Line()} holds {what}, which this scan does not read. Teach CSharpCode to read it.");

    private int Line() => _code.Take(_at).Count(character => character == '\n') + 1;
}
