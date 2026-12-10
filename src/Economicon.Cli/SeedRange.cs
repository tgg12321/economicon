// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Runtime.InteropServices;

namespace Economicon.Cli;

/// <summary>
/// The seeds a sweep runs a world for, as <c>--seeds a..b</c> gives them: from <paramref name="From"/> to
/// <paramref name="To"/>, both of them run. A seed is a whole number from 0 up, as a scenario file's own
/// <c>seed</c> field is, so the range is written in the same numbers the file is.
/// </summary>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct SeedRange(ulong From, ulong To)
{
    private const string Between = "..";

    /// <summary>
    /// Reads <paramref name="text"/> as <c>a..b</c>. Anything else is no range: two parts and no more, both
    /// whole numbers, and the first no greater than the second, because a sweep of no world is a command
    /// line that meant something else.
    /// </summary>
    public static bool TryParse(string text, out SeedRange range)
    {
        ArgumentNullException.ThrowIfNull(text);

        range = default;
        var parts = text.Split(Between);
        if (parts.Length != 2 || !ASeed(parts[0], out var from) || !ASeed(parts[1], out var to) || from > to)
        {
            return false;
        }

        range = new SeedRange(from, to);
        return true;
    }

    /// <summary>How many worlds the range is, which is every seed in it.</summary>
    public ulong Worlds => To - From + 1;

    public override string ToString() => FormattableString.Invariant($"{From}{Between}{To}");

    // No sign and no separators, as a seed is read from a scenario file: a seed is a number and not an
    // expression, so '-1' and '1_000' are not seeds.
    private static bool ASeed(string text, out ulong seed) =>
        ulong.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out seed);
}
