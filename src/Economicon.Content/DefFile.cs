// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;

namespace Economicon.Content;

/// <summary>
/// Reads a def file into the position tree the binder works on: a file holds a list of defs, and every value
/// in it carries the pack, file and line it was written at. Comments and trailing commas are allowed, because
/// modders edit these files by hand (design section 7).
/// </summary>
/// <remarks>
/// A stand-in for the reader and tree `m3-content-packs` ships, so that binding can be built and measured
/// before that child reaches `main`; it is replaced by the real tree, not extended.
/// </remarks>
internal static class DefFile
{
    private static readonly JsonReaderOptions ReaderOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>
    /// The defs in one file, in the order they were written.
    /// </summary>
    /// <exception cref="JsonException">The file is not well-formed JSON.</exception>
    public static IReadOnlyList<DefValue> Read(string pack, string file, string text)
    {
        var utf8 = Encoding.UTF8.GetBytes(text);
        var reader = new Utf8JsonReader(utf8, ReaderOptions);
        var lines = new LineOfByte(utf8);
        var defs = new List<DefValue>();

        reader.Read();
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            defs.Add(ReadValue(ref reader, lines, pack, file));
        }

        return defs;
    }

    private static DefValue ReadValue(ref Utf8JsonReader reader, LineOfByte lines, string pack, string file)
    {
        var position = new ContentPosition(pack, file, lines.Of(reader.TokenStartIndex));
        return reader.TokenType switch
        {
            JsonTokenType.StartObject => ReadRecord(ref reader, lines, pack, file, position),
            JsonTokenType.StartArray => ReadList(ref reader, lines, pack, file, position),
            JsonTokenType.String => DefValue.Scalar(DefValueKind.Text, position, reader.GetString()!),
            JsonTokenType.Number => DefValue.Scalar(DefValueKind.Number, position, Digits(ref reader)),
            JsonTokenType.True => DefValue.Scalar(DefValueKind.True, position, string.Empty),
            JsonTokenType.False => DefValue.Scalar(DefValueKind.False, position, string.Empty),
            _ => DefValue.Scalar(DefValueKind.Null, position, string.Empty),
        };
    }

    private static DefValue ReadRecord(ref Utf8JsonReader reader, LineOfByte lines, string pack, string file,
        ContentPosition position)
    {
        // A field written twice keeps both, so the binder can name the line of each (goal.md, boundary errors).
        var fields = new List<DefField>();
        while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
        {
            var name = reader.GetString()!;
            reader.Read();
            fields.Add(new DefField(name, ReadValue(ref reader, lines, pack, file)));
        }

        return DefValue.Record(position, fields.ToArray());
    }

    private static DefValue ReadList(ref Utf8JsonReader reader, LineOfByte lines, string pack, string file,
        ContentPosition position)
    {
        var items = new List<DefValue>();
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            items.Add(ReadValue(ref reader, lines, pack, file));
        }

        return DefValue.List(position, items.ToArray());
    }

    // The digits as they were written: the field's own type reads them exactly, and nothing on the way in
    // goes through a double. The reader is given one contiguous buffer, so a token is never split.
    private static string Digits(ref Utf8JsonReader reader) => Encoding.UTF8.GetString(reader.ValueSpan);

    /// <summary>
    /// The line a byte offset falls on. <c>Utf8JsonReader</c> exposes the offset a token starts at but no
    /// line number, and tokens come out in the order they were written, so one walk over the file is enough.
    /// </summary>
    private sealed class LineOfByte(byte[] utf8)
    {
        private long _walked;
        private int _line = 1;

        public int Of(long tokenStart)
        {
            while (_walked < tokenStart)
            {
                if (utf8[_walked] == (byte)'\n')
                {
                    _line++;
                }

                _walked++;
            }

            return _line;
        }
    }
}
