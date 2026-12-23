// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// The line a bounded listing is printed under: what it holds in all and which part of it this is
/// (.claude/rules/visibility.md), worded the same way by every verb that prints a page of something.
/// </summary>
internal static class Counted
{
    public static string Line(long total, string thing, long skipped, int shown) =>
        Line(total, thing, thing + "s", skipped, shown);

    /// <summary>The same line for a thing whose plural is not its name and an "s" ("assemblies").</summary>
    public static string Line(long total, string one, string many, long skipped, int shown)
    {
        var counted = FormattableString.Invariant($"{total} {(total == 1 ? one : many)}");
        if (shown == total)
        {
            return counted;
        }

        // Paged past the end of the list: saying "showing 201 to 200" would be a line nobody can read.
        return shown == 0
            ? counted + FormattableString.Invariant($" (none shown, {skipped} passed over)")
            : counted + FormattableString.Invariant($" (showing {skipped + 1} to {skipped + shown})");
    }
}
