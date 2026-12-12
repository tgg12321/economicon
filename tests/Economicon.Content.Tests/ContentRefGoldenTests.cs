// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Content.Tests;

// A content reference sits in a table store column, a component and a command payload, so its bytes are in
// every save, every replay and every hash of a world's state. They must be the same on Windows, Linux and
// macOS (CI runs this on all three) and must not change by accident: a changed byte here is a format
// change, and old files stop loading.
public class ContentRefGoldenTests
{
    private const int Limit = 64;

    // No content, the first dense ID, the last, and one whose bytes all differ, which is what shows the
    // byte order.
    private static readonly (string Label, ContentRef Reference)[] Values =
    [
        ("none", ContentRef.None),
        ("content 0", ContentRef.Of(0)),
        ("content 1", ContentRef.Of(1)),
        ("content 16909060 (0x01020304)", ContentRef.Of(0x0102_0304)),
        ("content 2147483647 (the last dense ID)", ContentRef.Of(int.MaxValue)),
    ];

    [Test]
    public void Written_OneValueALine_IsTheBytesOfTheGoldenFile()
    {
        var lines = new StringBuilder();
        foreach (var (label, reference) in Values)
        {
            lines.Append("ContentRef ").Append(label).Append(": ").Append(Hex(reference)).Append('\n');
        }

        Golden.Verify(lines.ToString(), "ContentRef.Bytes");
    }

    private static string Hex(ContentRef reference)
    {
        var writer = new ByteWriter(Limit);
        ContentRef.Write(writer, reference);
        return string.Join(
            ' ',
            writer.Written.ToArray().Select(static one => one.ToString("x2", CultureInfo.InvariantCulture)));
    }
}
