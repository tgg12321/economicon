// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Economicon.Reports;

/// <summary>
/// What a mod writes its own report lines into: the first <paramref name="characters"/> of them are kept and
/// everything past that is counted and dropped. A mod writing without end, or with far more to say than a
/// report can carry, costs its own lines and nothing else of the report.
/// </summary>
/// <param name="characters">How many characters of one mod's lines a report holds.</param>
internal sealed class BoundedLines(int characters) : TextWriter
{
    private readonly StringBuilder _kept = new();

    /// <summary>How many characters the mod wrote that are not in <see cref="Kept"/>.</summary>
    internal int Cut { get; private set; }

    /// <inheritdoc/>
    public override Encoding Encoding => Encoding.UTF8;

    /// <summary>What the mod wrote, up to the bound.</summary>
    internal string Kept() => _kept.ToString();

    /// <inheritdoc/>
    public override void Write(char value)
    {
        if (_kept.Length < characters)
        {
            _kept.Append(value);
            return;
        }

        Cut++;
    }

    /// <summary>
    /// The whole string at once, because the base class writes one character at a time: a mod that hands
    /// over a long string is the usual case, and the part that fits is taken in one copy.
    /// </summary>
    public override void Write(string? value)
    {
        if (value is null)
        {
            return;
        }

        var room = characters - _kept.Length;
        if (room >= value.Length)
        {
            _kept.Append(value);
            return;
        }

        _kept.Append(value.AsSpan(0, Math.Max(room, 0)));
        Cut += value.Length - Math.Max(room, 0);
    }
}
