// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Economicon.Cli;

/// <summary>
/// What <c>econ hash-trail --json</c> prints: the trail it wrote, where it wrote it, and one entry per
/// section. It is read back from the bytes that landed in the file rather than kept while they were written,
/// so the numbers it reports cover exactly what CI compares (questions.md, A4) - a file that was truncated on
/// its way to disk cannot summarize as a whole one.
/// </summary>
public sealed record TrailSummary(string Trail, string Path, TrailSectionSummary[] Sections)
{
    private const byte LineFeed = (byte)'\n';

    private const byte Space = (byte)' ';

    /// <summary>
    /// The summary of <paramref name="bytes"/>, the trail written to <paramref name="path"/>. Every line
    /// names its section first, and a section's lines are written together, so the sections come out in the
    /// order they were written.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// A line of <paramref name="bytes"/> does not end with a line feed, or names no section.
    /// </exception>
    public static TrailSummary Of(string trail, string path, ReadOnlySpan<byte> bytes)
    {
        var sections = new List<TrailSectionSummary>();
        var rest = bytes;
        while (!rest.IsEmpty)
        {
            var name = SectionOf(FirstLine(rest));
            var lines = 0;
            var fingerprint = TrailFingerprint.OffsetBasis;
            while (!rest.IsEmpty && SectionOf(FirstLine(rest)).SequenceEqual(name))
            {
                var line = FirstLine(rest);
                fingerprint = TrailFingerprint.FoldedOver(fingerprint, line);
                lines++;
                rest = rest[line.Length..];
            }

            sections.Add(new TrailSectionSummary(Encoding.UTF8.GetString(name), lines, TrailRow.Hex(fingerprint)));
        }

        return new TrailSummary(trail, path, [.. sections]);
    }

    /// <summary>The first line of <paramref name="bytes"/>, its line feed included.</summary>
    private static ReadOnlySpan<byte> FirstLine(ReadOnlySpan<byte> bytes)
    {
        var end = bytes.IndexOf(LineFeed);
        if (end < 0)
        {
            throw new ArgumentException(
                $"A hash trail ends with {bytes.Length} bytes that are not a line: a line ends with a line "
                + "feed.",
                nameof(bytes));
        }

        return bytes[..(end + 1)];
    }

    /// <summary>The section a line belongs to: its first field.</summary>
    private static ReadOnlySpan<byte> SectionOf(ReadOnlySpan<byte> line)
    {
        var end = line.IndexOf(Space);
        if (end < 0)
        {
            throw new ArgumentException(
                $"A hash trail's line names no section: '{Encoding.UTF8.GetString(line)}'.", nameof(line));
        }

        return line[..end];
    }
}
