// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.DevTools.Tests;

/// <summary>
/// The tunables a game's program lets the tools list and change, standing in for a run's own: one tunable
/// with a range, changed as a command is changed - taken at the panel, applied at the tick after the one it
/// was submitted at, and refused with a reason where the value is outside the range.
/// </summary>
/// <remarks>
/// The listing is written again only when the value really moves, so a frame that lists it costs nothing: a
/// game whose panel built a line a frame would allocate on every one of them
/// (work/m5-devtools-console/goal.md, <i>Performance</i>).
/// </remarks>
internal sealed class ListedTunables
{
    /// <summary>The one tunable this stand-in holds, as the panel lists and the console names it.</summary>
    internal const string Tunable = "test:wage";

    /// <summary>The lowest value it takes.</summary>
    internal const long Lowest = 1;

    /// <summary>The highest value it takes.</summary>
    internal const long Highest = 10;

    /// <summary>What the panel answers a change it took with, which names the tick it lands at.</summary>
    internal const string TakenAtTheNextTick = "test:wage will be changed at the next tick.";

    // No tick has been seen for a change that is waiting, which is what the frame after it stamps.
    private const long NotStampedYet = -1;

    private long _value = 5;
    private long? _asked;
    private long _submittedAt = NotStampedYet;
    private string _listing = Listed(5);

    /// <summary>Every tunable of the run with its type, range and value, one to a line.</summary>
    internal string Listing => _listing;

    /// <summary>The value the run holds right now, which the panel's listing says.</summary>
    internal long Value => _value;

    /// <summary>Whether a change this stand-in took is waiting for the tick that applies it.</summary>
    internal bool AChangeIsWaiting => _asked is not null;

    /// <summary>Submits one change, as the <see cref="TunableChange"/> a game's program hands in.</summary>
    internal int Change(ReadOnlySpan<char> tunable, ReadOnlySpan<char> value, Span<char> answer)
    {
        if (!tunable.SequenceEqual(Tunable))
        {
            return Written($"this run has no tunable called '{tunable}'.", answer);
        }

        if (!long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var asked))
        {
            return Written($"'{value}' is not a whole number.", answer);
        }

        if (asked < Lowest || asked > Highest)
        {
            return Written(RefusedFor(asked), answer);
        }

        _asked = asked;
        _submittedAt = NotStampedYet;
        return Written(TakenAtTheNextTick, answer);
    }

    /// <summary>
    /// Applies a change the panel took, at the first tick past the one the frame that saw it was drawing: a
    /// change is a command, so the value the panel lists moves a tick after it was submitted and not at the
    /// click.
    /// </summary>
    internal void ApplyWhatThisTickTakes(long tick)
    {
        if (_asked is not { } asked)
        {
            return;
        }

        if (_submittedAt == NotStampedYet)
        {
            _submittedAt = tick;
            return;
        }

        if (tick <= _submittedAt)
        {
            return;
        }

        _value = asked;
        _asked = null;
        _submittedAt = NotStampedYet;
        _listing = Listed(asked);
    }

    /// <summary>The reason a value outside the range is refused with, which the panel shows.</summary>
    internal static string RefusedFor(long asked) => FormattableString.Invariant(
        $"{Tunable} takes {Lowest} to {Highest}, and {asked} is outside that.");

    // One answer written where the tools asked for it. A change is submitted at a click, so a string built
    // here is one a person's click paid for and no frame does.
    private static int Written(ReadOnlySpan<char> shown, Span<char> answer)
    {
        shown.CopyTo(answer);
        return shown.Length;
    }

    private static string Listed(long value) => FormattableString.Invariant(
        $"{Tunable} whole {Lowest} to {Highest} = {value}");
}
