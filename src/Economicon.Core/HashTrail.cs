// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// The trail <c>econ hash-trail</c> writes: the lines of its sections, as UTF-8 bytes this type puts on the
/// stream itself. Every line names the section it belongs to and ends with a line feed alone, so a trail
/// written on Windows is the same bytes as one written on Linux or macOS, and the first line that differs
/// between two machines says on its own what moved. Nothing a <see cref="TextWriter"/> or a shell decides
/// about line endings or encoding reaches these bytes.
/// </summary>
public sealed class HashTrail
{
    private readonly LineBuffer _lines;
    private string _section = "";

    private HashTrail(Stream output) => _lines = new LineBuffer(output);

    /// <summary>
    /// Writes <paramref name="sections"/> to <paramref name="output"/>, in the order they are given, and
    /// leaves nothing in the buffer.
    /// </summary>
    public static void Write(Stream output, params ReadOnlySpan<HashTrailSection> sections)
    {
        ArgumentNullException.ThrowIfNull(output);

        var trail = new HashTrail(output);
        foreach (var section in sections)
        {
            trail._section = section.Name;
            section.Write(trail);
        }

        trail._lines.HandOver();
    }

    /// <summary>
    /// Writes one line: the section's name, then <paramref name="pieces"/> a space apart, then a line feed.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// There is no piece, or one of them is not a single word of printable ASCII - a piece with a space in it
    /// would run two fields together, and one with a carriage return would end the line in bytes another OS
    /// does not write.
    /// </exception>
    public void Line(params ReadOnlySpan<string> pieces)
    {
        if (pieces.IsEmpty)
        {
            throw new ArgumentException(
                $"Hash trail section '{_section}' wrote a line with nothing on it.", nameof(pieces));
        }

        _lines.WritePlain(_section);
        foreach (var piece in pieces)
        {
            if (ReasonItIsNotOneWord(piece) is { } reason)
            {
                throw new ArgumentException(
                    $"Hash trail section '{_section}' wrote '{piece}', which must be one word of printable "
                    + $"ASCII: {reason}.",
                    nameof(pieces));
            }

            _lines.WriteRaw(" "u8);
            _lines.WritePlain(piece);
        }

        _lines.WriteRaw("\n"u8);
    }

    private static string? ReasonItIsNotOneWord(string piece)
    {
        if (piece.Length == 0)
        {
            return "it is empty";
        }

        for (var index = 0; index < piece.Length; index++)
        {
            // Everything from '!' to '~': printable ASCII, the space and the control characters excluded.
            if (piece[index] is < '!' or > '~')
            {
                return FormattableString.Invariant($"U+{(int)piece[index]:X4} at {index} is not one of them");
            }
        }

        return null;
    }
}
