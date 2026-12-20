// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// Reads one file's bytes into a <see cref="ValueTable"/>, counting the line and column as the bytes go
/// past. The engine owns this grammar rather than building on the platform's JSON reader because every
/// syntax fault there arrives as one exception with no code, so the fault kinds a modder is shown could only
/// be told apart by matching another library's English prose (work/m3-content-packs, T1). The platform's
/// reader stays as the test oracle the fuzz target compares against.
/// </summary>
internal ref partial struct JsonParser
{
    private readonly ReadOnlySpan<byte> _source;
    private readonly string _pack;
    private readonly string _path;
    private readonly ValueTable _table;
    private readonly MemberNameSet? _names;
    private int _at;
    private int _line;
    private int _column;

    internal JsonParser(ReadOnlyMemory<byte> source, string pack, string path, ValueTable table,
        int line = 1, int column = 1, bool checkedNames = false)
    {
        _source = source.Span;
        _pack = pack;
        _path = path;
        _table = table;
        _names = checkedNames ? null : new MemberNameSet(source);
        _line = line;
        _column = column;
    }

    /// <summary>
    /// Reads the file's one value into the table, or gives back the one fault that stopped it. The value the
    /// file holds is the table's first entry, because the parser adds a container before its contents.
    /// </summary>
    internal ContentError? Parse()
    {
        var fault = SkipTrivia();
        if (fault is not null)
        {
            return fault;
        }

        if (AtEnd)
        {
            return Fault(ContentErrorKind.EmptyDocument, _line, _column, "this file holds no value");
        }

        fault = ParseValue(0, out _);
        if (fault is not null)
        {
            return fault;
        }

        fault = SkipTrivia();
        if (fault is not null)
        {
            return fault;
        }

        return AtEnd
            ? null
            : Fault(
                ContentErrorKind.TwoTopLevelValues,
                _line,
                _column,
                "this file holds a second value; a content file holds exactly one");
    }

    private ContentError? ParseValue(int depth, out int index)
    {
        index = -1;
        var line = _line;
        var column = _column;
        switch (_source[_at])
        {
            case (byte)'{':
                return ParseObject(depth, line, column, out index);
            case (byte)'[':
                return ParseArray(depth, line, column, out index);
            case (byte)'"':
                {
                    var fault = ScanString(out var start, out var length);
                    if (fault is not null)
                    {
                        return fault;
                    }

                    index = _table.Add(ContentValueKind.Text, line, column, start, length);
                    return null;
                }

            case (byte)'t':
                return ParseWord("true"u8, ContentValueKind.True, line, column, out index);
            case (byte)'f':
                return ParseWord("false"u8, ContentValueKind.False, line, column, out index);
            case (byte)'n':
                return ParseWord("null"u8, ContentValueKind.Null, line, column, out index);
            default:
                return ParseNumber(line, column, out index);
        }
    }

    private ContentError? ParseNumber(int line, int column, out int index)
    {
        index = -1;
        var b = _source[_at];
        if (b != (byte)'-' && !IsDigit(b))
        {
            return Fault(ContentErrorKind.StrayCharacter, line, column, "a value cannot start here");
        }

        var fault = ScanNumber(out var start, out var length);
        if (fault is not null)
        {
            return fault;
        }

        index = _table.Add(ContentValueKind.Number, line, column, start, length);
        return null;
    }

    private ContentError? ParseObject(int depth, int line, int column, out int index)
    {
        var fault = OpenContainer(ContentValueKind.Record, depth, line, column, out index, out var mark);
        if (fault is not null)
        {
            return fault;
        }

        var names = _names?.Enter(depth);
        var afterAMember = false;
        while (true)
        {
            fault = SkipTrivia();
            if (fault is not null)
            {
                return fault;
            }

            if (AtEnd)
            {
                return Fault(ContentErrorKind.UnclosedObject, line, column, "this object is never closed");
            }

            if (_source[_at] == (byte)'}')
            {
                Step();
                _table.CloseRecord(index, mark, _at);
                return null;
            }

            if (afterAMember)
            {
                fault = TakeComma();
                if (fault is not null)
                {
                    return fault;
                }

                afterAMember = false;
                continue;
            }

            fault = ParseMember(depth, names);
            if (fault is not null)
            {
                return fault;
            }

            afterAMember = true;
        }
    }

    private ContentError? ParseArray(int depth, int line, int column, out int index)
    {
        var fault = OpenContainer(ContentValueKind.Array, depth, line, column, out index, out var mark);
        if (fault is not null)
        {
            return fault;
        }

        var afterAnItem = false;
        while (true)
        {
            fault = SkipTrivia();
            if (fault is not null)
            {
                return fault;
            }

            if (AtEnd)
            {
                return Fault(ContentErrorKind.UnclosedArray, line, column, "this array is never closed");
            }

            if (_source[_at] == (byte)']')
            {
                Step();
                _table.Close(index, mark);
                return null;
            }

            if (afterAnItem)
            {
                fault = TakeComma();
                if (fault is not null)
                {
                    return fault;
                }

                afterAnItem = false;
                continue;
            }

            fault = ParseValue(depth + 1, out var item);
            if (fault is not null)
            {
                return fault;
            }

            _table.HoldAsChild(item);
            afterAnItem = true;
        }
    }

    /// <summary>Adds the container and steps past its opening bracket, unless it would nest too deep.</summary>
    private ContentError? OpenContainer(
        ContentValueKind kind, int depth, int line, int column, out int index, out int mark)
    {
        index = -1;
        mark = 0;
        if (depth >= ContentReader.MaxDepth)
        {
            return TooDeep(line, column);
        }

        index = _table.Add(kind, line, column, _at, 0);
        mark = _table.Mark();
        Step();
        return null;
    }

    /// <summary>
    /// Takes the comma between two values. A comma is taken on a pass of its own, so a comma straight before
    /// the closing bracket is the trailing comma design section 7 allows, and two in a row are not.
    /// </summary>
    private ContentError? TakeComma()
    {
        if (_source[_at] != (byte)',')
        {
            return Fault(
                ContentErrorKind.MissingComma,
                _line,
                _column,
                "a comma must separate one value from the next");
        }

        Step();
        return null;
    }

    private ContentError? ParseMember(int depth, Dictionary<MemberNameSet.NameSlice, ContentLocation>? names)
    {
        if (_source[_at] != (byte)'"')
        {
            return Fault(
                ContentErrorKind.ExpectedMemberName,
                _line,
                _column,
                "a member of an object must start with its name in quotes");
        }

        var line = _line;
        var column = _column;
        var fault = ScanString(out var start, out var length);
        if (fault is not null)
        {
            return fault;
        }

        if (names is not null)
        {
            fault = TakeNewName(names, start, length, new ContentLocation(_pack, _path, line, column));
            if (fault is not null)
            {
                return fault;
            }
        }

        var member = _table.Add(ContentValueKind.Member, line, column, start, length);
        var mark = _table.Mark();
        fault = TakeColon();
        if (fault is not null)
        {
            return fault;
        }

        fault = ParseValue(depth + 1, out var value);
        if (fault is not null)
        {
            return fault;
        }

        _table.HoldAsChild(value);
        _table.Close(member, mark);
        _table.HoldAsChild(member);
        return null;
    }

    /// <summary>
    /// Records a member's name, or reports the name this object already has. Last one wins would hide a
    /// modder's mistake, and a patch needs one value per field, so a repeated name is a fault naming both
    /// places it was written.
    /// </summary>
    private static ContentError? TakeNewName(
        Dictionary<MemberNameSet.NameSlice, ContentLocation> names, int start, int length, ContentLocation place)
    {
        var name = new MemberNameSet.NameSlice(start, length);
        if (names.TryGetValue(name, out var written))
        {
            return new ContentError(
                ContentErrorKind.RepeatedKey,
                ContentStage.Reading,
                place,
                "this object already names this member, so which value was meant is not knowable")
            {
                Also = written,
            };
        }

        names[name] = place;
        return null;
    }

    private ContentError? TakeColon()
    {
        var fault = SkipTrivia();
        if (fault is not null)
        {
            return fault;
        }

        if (AtEnd || _source[_at] != (byte)':')
        {
            return Fault(ContentErrorKind.MissingColon, _line, _column, "a colon must follow a member's name");
        }

        Step();
        fault = SkipTrivia();
        if (fault is not null)
        {
            return fault;
        }

        return AtEnd
            ? Fault(ContentErrorKind.MissingValue, _line, _column, "this member has no value")
            : null;
    }

    private ContentError? ParseWord(ReadOnlySpan<byte> word, ContentValueKind kind, int line, int column, out int index)
    {
        index = -1;
        if (_at + word.Length > _source.Length || !_source.Slice(_at, word.Length).SequenceEqual(word))
        {
            return Fault(ContentErrorKind.StrayCharacter, line, column, "a value cannot start here");
        }

        index = _table.Add(kind, line, column, _at, word.Length);
        for (var i = 0; i < word.Length; i++)
        {
            Step();
        }

        return null;
    }

    private ContentError TooDeep(int line, int column) =>
        Fault(
            ContentErrorKind.NestingTooDeep,
            line,
            column,
            FormattableString.Invariant(
                $"objects and arrays may nest {ContentReader.MaxDepth} deep; this one is deeper"));
}
