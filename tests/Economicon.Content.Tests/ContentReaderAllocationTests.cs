// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// What reading a file's values costs the heap. A content load reads megabytes of def files as a background
/// job, so it may allocate (design section 4.2); what it may not do is allocate several times the table it
/// keeps, because every byte of that is a collection the load pays for
/// (work/m3-defs-binding/progress.md, T10).
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class ContentReaderAllocationTests
{
    private const int Defs = 2_000;

    private const int WarmUpRuns = 2;

    private const int MeasuredRuns = 5;

    /// <summary>
    /// What one value of the finished table costs: a <see cref="ContentNode"/> of 28 bytes, and the 4-byte
    /// entry every value but the root has in its container's run of children.
    /// </summary>
    private const int BytesAValueKeeps = 32;

    /// <summary>
    /// How much more than the table a read may allocate. A read that sizes its arrays from the file's length
    /// and hands them over as they are allocates the table once; this allows half as much again for the
    /// stack of open containers and for a file whose values are smaller than the estimate. Before T10 a read
    /// of this file allocated 3.8 times the table it kept, because the arrays doubled their way up from a
    /// low estimate and were then copied once more to trim them.
    /// </summary>
    private const double AllowedOverTheTable = 1.5;

    [Test]
    public void Read_AFileOfDefs_AllocatesLittleMoreThanTheTableItKeeps()
    {
        var source = Encoding.UTF8.GetBytes(DefFile());
        var read = ContentReader.Read("base", "defs/things.json", source);
        Assert.That(read.Error, Is.Null, "the file this measures is a well-formed def file");
        var table = (long)read.File!.ValueCount * BytesAValueKeeps;

        var bytes = Allocation.Measure(WarmUpRuns, MeasuredRuns, _ => ReadIt(source));

        Assert.That(bytes / MeasuredRuns, Is.LessThan(table * AllowedOverTheTable),
            string.Create(CultureInfo.InvariantCulture,
                $"a read allocated {bytes / MeasuredRuns} bytes for a table of {table}"));
    }

    private static void ReadIt(byte[] source)
    {
        var read = ContentReader.Read("base", "defs/things.json", source);
        if (read.Error is not null)
        {
            throw new InvalidOperationException(read.Error.ToString());
        }
    }

    // The def file shape a pack holds: a list of defs of a dozen fields each, a list and a nested record
    // among them, which is what the content a game loads is made of.
    private static string DefFile()
    {
        var text = new StringBuilder("[\n");
        for (var index = 0; index < Defs; index++)
        {
            text.AppendLine(string.Create(CultureInfo.InvariantCulture, $$"""
                  {
                    "type": "sample:thing",
                    "id": "sample:thing-{{index:D5}}",
                    "count": {{index}},
                    "rate": {{index % 97}}.{{index % 1000:D3}},
                    "enabled": {{(index % 2 == 0 ? "true" : "false")}},
                    "label": "thing {{index}}",
                    "needs": "sample:thing-{{(index + 1) % Defs:D5}}",
                    "steps": [{{index % 3}}, {{index % 5}}, {{index % 7}}, {{index % 11}}],
                    "part": { "weight": {{index % 13}}.5, "limit": {{index * 3}} }
                  },
                """));
        }

        return text.Append(']').ToString();
    }
}
