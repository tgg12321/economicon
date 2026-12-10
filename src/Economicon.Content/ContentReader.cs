// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Content;

/// <summary>
/// Turns one file of a pack into a tree of values, each knowing the pack, path, line and column it was
/// written at, so every later stage can say where a value came from (design section 7). Comments, trailing
/// commas and a byte order mark are accepted; numbers are kept as the text that was written and never
/// parsed. A broken file gives one content error at the fault's line, never an exception.
/// </summary>
public static class ContentReader
{
    /// <summary>
    /// The most levels of objects and arrays a file may nest. The same number the platform's own JSON reader
    /// accepts by default, far past anything content needs, and shallow enough that no pack can drive the
    /// reader deep (design section 8).
    /// </summary>
    public const int MaxDepth = 64;

    private static readonly ImmutableArray<byte> ByteOrderMark = [0xEF, 0xBB, 0xBF];

    /// <summary>Reads one file.</summary>
    /// <param name="pack">The ID of the pack the file came from, named in every value and every fault.</param>
    /// <param name="path">The file's path inside that pack, separated by forward slashes.</param>
    /// <param name="source">
    /// The file's bytes. The file that is read keeps them, so a value's text is a slice of them; do not write
    /// to them afterwards.
    /// </param>
    public static ContentReadResult Read(string pack, string path, ReadOnlyMemory<byte> source)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentNullException.ThrowIfNull(path);

        // The mark is dropped rather than skipped over, so the first value is at column 1 either way.
        var body = source.Span.StartsWith(ByteOrderMark.AsSpan()) ? source[ByteOrderMark.Length..] : source;
        var invalid = Utf8Text.FirstInvalidByte(body.Span);
        if (invalid >= 0)
        {
            return new ContentReadResult(
                null,
                new ContentError(
                    ContentErrorKind.InvalidUtf8,
                    ContentStage.Reading,
                    Utf8Text.PositionOf(body.Span, pack, path, invalid),
                    "this file is not UTF-8 text"));
        }

        var table = new ValueTable(body.Length);
        var parser = new JsonParser(body, pack, path, table);
        var fault = parser.Parse();
        return fault is null
            ? new ContentReadResult(table.Finish(pack, path, body), null)
            : new ContentReadResult(null, fault);
    }
}
