// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// A checked record in the original file bytes. Only patches and inheritance need a second look at
/// its fields. Keep neither the file's tree nor a path to reopen on disk.
/// </summary>
internal readonly record struct DefBody(ReadOnlyMemory<byte> Source, ContentLocation Where)
{
    public DefBody(ContentValue body)
        : this(body.RecordSource, body.Where)
    {
    }

    public WrittenFields Open()
    {
        var table = new ValueTable(Source.Length);
        var parser = new JsonParser(Source, Where.Pack, Where.Path, table, Where.Line, Where.Column,
            checkedNames: true);
        if (parser.Parse() is not null)
        {
            throw new InvalidOperationException("The bytes of a checked def changed during loading.");
        }

        return new WrittenFields(table.Finish(Where.Pack, Where.Path, Source).Root);
    }
}
