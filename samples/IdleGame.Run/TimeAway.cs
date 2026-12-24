// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace IdleGame.Run;

/// <summary>
/// How long a saved game was put down for and how many ticks that is. The arithmetic happens here, outside
/// the simulation and on the thread that opened the run: the wall clock is never read inside a tick, so what
/// a world runs stays a number of ticks and two machines carrying the same save on run the same game
/// (work/m7-idle-game/goal.md, *Decisions already made*).
/// </summary>
/// <param name="Away">
/// How long the clock says the game was put down for, capped at no time at all where the clock stands before
/// the save's own time. What the clock really said, whether or not the cap shortened what is run.
/// </param>
/// <param name="TicksMissed">
/// The whole ticks the game missed, which is the time away at the game's own rate, never more than the cap's
/// own ticks.
/// </param>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct TimeAway(TimeSpan Away, long TicksMissed)
{
    /// <summary>
    /// How many ticks of this game a second of wall-clock time is. Twenty, which is the rate the host
    /// schedules a simulation at when nothing else is asked for
    /// (<see cref="Economicon.Host.GameHost.QueueSpeed"/>) and so the rate this game plays at.
    /// </summary>
    public const int TicksPerSecond = 20;

    /// <summary>
    /// The longest absence a game carries on for when the line names no other: an hour. The cap is what a
    /// player waits at load, because the missed ticks are really run and a tick of this game at its normal
    /// size costs about 135 microseconds (work/m7-idle-rules/progress.md, the timing run), so an hour is
    /// 72,000 ticks and a wait of some seconds, which the catch-up shows and lets him stop. A day's absence
    /// would be a wait of minutes (work/m7-idle-game/goal.md, *Agents decide*).
    /// </summary>
    public const int DefaultCapSeconds = 60 * 60;

    /// <summary>
    /// The longest cap a line may name: a week, past which a cap is almost certainly a mistyped number, and
    /// which keeps the ticks it counts far inside a whole number.
    /// </summary>
    public const int LongestCapSeconds = 7 * 24 * 60 * 60;

    /// <summary>
    /// The time between <paramref name="savedAt"/> and <paramref name="now"/> as ticks to run, counting at
    /// most <paramref name="capSeconds"/> seconds of it.
    /// </summary>
    /// <param name="savedAt">When the save being carried on was written.</param>
    /// <param name="now">What the wall clock says, read outside the simulation.</param>
    /// <param name="capSeconds">The longest absence that is carried on for, or zero to carry none on.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="capSeconds"/> is negative.</exception>
    public static TimeAway Since(DateTimeOffset savedAt, DateTimeOffset now, int capSeconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(capSeconds);
        var away = now - savedAt;
        if (away <= TimeSpan.Zero)
        {
            // A clock put back, a machine whose time was corrected, or a save copied from a machine running
            // ahead: the game carries nothing on rather than owing the player negative ticks.
            return new TimeAway(TimeSpan.Zero, 0);
        }

        var cap = TimeSpan.FromSeconds(capSeconds);
        var counted = away > cap ? cap : away;

        // Whole ticks, counted in the clock's own units rather than through seconds as a fraction: part of a
        // tick is not a tick, and this side of the game may hold no floating point that reaches the world.
        return new TimeAway(away, counted.Ticks * TicksPerSecond / TimeSpan.TicksPerSecond);
    }
}
