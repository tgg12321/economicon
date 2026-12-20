// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.CompilerServices;

namespace Economicon.Content;

/// <summary>
/// The parts of the reader that walk over bytes: whitespace and comments, a string and its escapes, a
/// number's digits, and the one step that keeps the line and column right.
/// </summary>
internal ref partial struct JsonParser
{
    private bool AtEnd => _at >= _source.Length;

    /// <summary>Skips whitespace and comments, which design section 7 allows anywhere whitespace is.</summary>
    private ContentError? SkipTrivia()
    {
        while (!AtEnd)
        {
            var b = _source[_at];
            if (b is (byte)' ' or (byte)'\t' or (byte)'\n' or (byte)'\r')
            {
                Step();
                continue;
            }

            if (b != (byte)'/' || _at + 1 >= _source.Length)
            {
                return null;
            }

            var next = _source[_at + 1];
            if (next == (byte)'/')
            {
                SkipLineComment();
                continue;
            }

            if (next != (byte)'*')
            {
                return null;
            }

            var fault = SkipBlockComment();
            if (fault is not null)
            {
                return fault;
            }
        }

        return null;
    }

    private void SkipLineComment()
    {
        while (!AtEnd && _source[_at] != (byte)'\n' && _source[_at] != (byte)'\r')
        {
            Step();
        }
    }

    private ContentError? SkipBlockComment()
    {
        var line = _line;
        var column = _column;
        Step();
        Step();
        while (true)
        {
            if (AtEnd)
            {
                return Fault(ContentErrorKind.UnclosedComment, line, column, "this comment is never closed");
            }

            if (_source[_at] == (byte)'*' && _at + 1 < _source.Length && _source[_at + 1] == (byte)'/')
            {
                Step();
                Step();
                return null;
            }

            Step();
        }
    }

    /// <summary>
    /// Scans a string and leaves the cursor past its closing quote. The text handed back is the bytes
    /// between the quotes, escapes left exactly as written: nothing is decoded here, so a value's text is
    /// always what the file says.
    /// </summary>
    private ContentError? ScanString(out int textStart, out int textLength)
    {
        var line = _line;
        var column = _column;
        Step();
        textStart = _at;
        textLength = 0;
        while (true)
        {
            if (AtEnd)
            {
                return Fault(ContentErrorKind.UnclosedString, line, column, "this string is never closed");
            }

            var b = _source[_at];
            if (b == (byte)'"')
            {
                textLength = _at - textStart;
                Step();
                return null;
            }

            if (b < 0x20)
            {
                return Fault(
                    ContentErrorKind.ControlCharacterInString,
                    _line,
                    _column,
                    "a string cannot hold this character as it is; write it as an escape");
            }

            if (b != (byte)'\\')
            {
                Step();
                continue;
            }

            var fault = ScanEscape();
            if (fault is not null)
            {
                return fault;
            }
        }
    }

    private ContentError? ScanEscape()
    {
        var line = _line;
        var column = _column;
        Step();
        if (AtEnd)
        {
            return Fault(ContentErrorKind.UnclosedString, line, column, "this string is never closed");
        }

        var escaped = _source[_at];
        if (escaped is (byte)'"' or (byte)'\\' or (byte)'/' or (byte)'b' or (byte)'f' or (byte)'n' or (byte)'r' or (byte)'t')
        {
            Step();
            return null;
        }

        if (escaped != (byte)'u')
        {
            return Fault(
                ContentErrorKind.InvalidEscape,
                line,
                column,
                "a backslash must be followed by one of \" \\ / b f n r t or u");
        }

        var fault = ScanFourHexDigits(line, column, out var first);
        return fault ?? CheckSurrogatePair(line, column, first);
    }

    /// <summary>
    /// A half of a surrogate pair on its own is not a character, so it cannot be written as UTF-8 text and a
    /// stage that binds the string would have no value to bind. Caught here, where the line is known.
    /// </summary>
    private ContentError? CheckSurrogatePair(int line, int column, int first)
    {
        if (first is >= 0xDC00 and <= 0xDFFF)
        {
            return Unpaired(line, column);
        }

        if (first is < 0xD800 or > 0xDBFF)
        {
            return null;
        }

        if (_at + 1 >= _source.Length || _source[_at] != (byte)'\\' || _source[_at + 1] != (byte)'u')
        {
            return Unpaired(line, column);
        }

        var pairLine = _line;
        var pairColumn = _column;
        Step();
        var fault = ScanFourHexDigits(pairLine, pairColumn, out var second);
        if (fault is not null)
        {
            return fault;
        }

        return second is >= 0xDC00 and <= 0xDFFF ? null : Unpaired(line, column);
    }

    private ContentError? ScanFourHexDigits(int line, int column, out int value)
    {
        value = 0;
        Step();
        for (var i = 0; i < 4; i++)
        {
            if (AtEnd || !IsHex(_source[_at]))
            {
                return Fault(ContentErrorKind.InvalidEscape, line, column, "a \\u escape needs four hex digits");
            }

            value = (value << 4) | HexValue(_source[_at]);
            Step();
        }

        return null;
    }

    /// <summary>Scans a number's digits. Nothing is converted: the digits are kept as the file wrote them.</summary>
    private ContentError? ScanNumber(out int start, out int length)
    {
        start = _at;
        length = 0;
        var line = _line;
        var column = _column;
        if (Next((byte)'-'))
        {
            Step();
        }

        var fault = ScanWholePart(line, column)
            ?? ScanFractionPart(line, column)
            ?? ScanExponentPart(line, column);
        if (fault is not null)
        {
            return fault;
        }

        length = _at - start;
        return null;
    }

    private ContentError? ScanWholePart(int line, int column)
    {
        if (AtEnd || !IsDigit(_source[_at]))
        {
            return Fault(ContentErrorKind.MalformedNumber, line, column, "a number needs at least one digit");
        }

        if (_source[_at] != (byte)'0')
        {
            SkipDigits();
            return null;
        }

        Step();
        return !AtEnd && IsDigit(_source[_at])
            ? Fault(ContentErrorKind.MalformedNumber, line, column, "a number cannot start with a zero")
            : null;
    }

    private ContentError? ScanFractionPart(int line, int column)
    {
        if (!Next((byte)'.'))
        {
            return null;
        }

        Step();
        if (AtEnd || !IsDigit(_source[_at]))
        {
            return Fault(
                ContentErrorKind.MalformedNumber,
                line,
                column,
                "a number needs at least one digit after its decimal point");
        }

        SkipDigits();
        return null;
    }

    private ContentError? ScanExponentPart(int line, int column)
    {
        if (!Next((byte)'e') && !Next((byte)'E'))
        {
            return null;
        }

        Step();
        if (Next((byte)'+') || Next((byte)'-'))
        {
            Step();
        }

        if (AtEnd || !IsDigit(_source[_at]))
        {
            return Fault(
                ContentErrorKind.MalformedNumber,
                line,
                column,
                "a number's exponent needs at least one digit");
        }

        SkipDigits();
        return null;
    }

    private void SkipDigits()
    {
        while (!AtEnd && IsDigit(_source[_at]))
        {
            Step();
        }
    }

    /// <summary>
    /// One byte forward, keeping the line and column. A line feed, a carriage return and the two together
    /// each end exactly one line, so a file saved with Windows or Unix line ends reports the same lines; a
    /// column counts UTF-16 code units, which is what an editor's caret shows.
    /// </summary>
    /// <summary>
    /// Moves one byte on, keeping the line and the column right.
    /// </summary>
    /// <remarks>
    /// Every byte of every file goes through here - 8 MB of it for the <c>content-read</c> load - so the
    /// byte a content file is almost all of is settled first: a printable ASCII byte is one column and
    /// nothing else, in two comparisons. Only a byte below a space can end a line, and only one above ASCII
    /// can be worth a column other than one (work/m3-defs-binding/progress.md, T10).
    /// </remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Step()
    {
        var b = _source[_at];
        if (b >= 0x20)
        {
            _column += b < 0x80 ? 1 : Utf8Text.Utf16Units(b);
            _at++;
            return;
        }

        StepControl(b);
    }

    private void StepControl(byte b)
    {
        if (b == (byte)'\n')
        {
            _line++;
            _column = 1;
        }
        else if (b == (byte)'\r')
        {
            // A carriage return and the line feed after it are one line break, so the pair is stepped over
            // together and the next line starts at its first byte.
            if (_at + 1 < _source.Length && _source[_at + 1] == (byte)'\n')
            {
                _at++;
            }

            _line++;
            _column = 1;
        }
        else
        {
            // A control character a file has no business holding, which is reported where it is met: it is
            // one column like anything else so that the column points at it.
            _column++;
        }

        _at++;
    }

    private bool Next(byte b) => !AtEnd && _source[_at] == b;

    private ContentError Unpaired(int line, int column) =>
        Fault(
            ContentErrorKind.UnpairedSurrogate,
            line,
            column,
            "this escape is half of a surrogate pair; a pair needs both halves to be a character");

    private ContentError Fault(ContentErrorKind kind, int line, int column, string message) =>
        new(kind, ContentStage.Reading, new ContentLocation(_pack, _path, line, column), message);

    private static bool IsDigit(byte b) => b is >= (byte)'0' and <= (byte)'9';

    private static bool IsHex(byte b) =>
        IsDigit(b) || b is >= (byte)'a' and <= (byte)'f' || b is >= (byte)'A' and <= (byte)'F';

    private static int HexValue(byte b) => b switch
    {
        >= (byte)'0' and <= (byte)'9' => b - (byte)'0',
        >= (byte)'a' and <= (byte)'f' => b - (byte)'a' + 10,
        _ => b - (byte)'A' + 10,
    };
}
