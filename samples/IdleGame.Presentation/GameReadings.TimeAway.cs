// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.UI;

namespace IdleGame.Presentation;

/// <summary>
/// What a screen shows of the time the game was away, and what its stop button gives: how far the game has
/// got carrying that time on and how much of it there is to carry on, both in seconds, and the press that
/// ends it. The ticks a game missed are run by the program that loaded the save and no tick of the
/// simulation knows of them, so the numbers are written here by whoever runs them and the press reaches that
/// program back, exactly as a press on the save button does
/// (work/m7-idle-game/questions.md, A9, and plan.json, T13).
/// </summary>
public sealed partial class GameReadings
{
    private Action? _stopsTheCatchUp;

    /// <summary>
    /// How many seconds of the time away the game has carried on. Seconds and not ticks, because it is what
    /// a player reads: a tick is the simulation's own unit and the wordings a pack writes are his.
    /// </summary>
    [Bound]
    public partial long SecondsCaughtUp { get; set; }

    /// <summary>
    /// How many seconds of the time away there are to carry on at all, which is the absence the cap allowed
    /// and not necessarily the whole of it.
    /// </summary>
    [Bound]
    public partial long SecondsAway { get; set; }

    /// <summary>
    /// Whether the game is still carrying the time it was away on. A layout file puts the line about it and
    /// the button that ends it on the screen only while this reads true (<c>shownWhile</c>), so a new game,
    /// which was away no time at all, shows neither, and a game picked up from a save shows both until it
    /// has caught up. Written by whoever runs the missed ticks, beside the two counts above.
    /// </summary>
    [Bound]
    public partial bool CatchingUp { get; set; }

    /// <summary>
    /// Says what a press on the stop button asks the program for, which a program does once, as it opens.
    /// </summary>
    /// <param name="stop">
    /// Stops the catch-up the program is running, leaving the world on a whole tick with the ticks it never
    /// ran still owed. A program with no catch-up running has nothing to stop and stops nothing.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="stop"/> is null.</exception>
    public void StopsTheCatchUpWith(Action stop)
    {
        ArgumentNullException.ThrowIfNull(stop);
        _stopsTheCatchUp = stop;
    }

    /// <summary>
    /// Stops the game carrying on the time it was away, so a player who wants to play now plays now
    /// (work/m7-idle-game/goal.md, <i>Time away</i>). The slice already asked for runs to its end, so the
    /// world is left on a whole tick, and the ticks never run stay owed.
    /// </summary>
    /// <exception cref="InvalidOperationException">No program said what stops a catch-up.</exception>
    [Bound]
    public void StopCatchingUp() =>
        (_stopsTheCatchUp
            ?? throw new InvalidOperationException(
                "A press on the stop button reaches no catch-up until a program says what stops one; call "
                + "StopsTheCatchUpWith first."))
        .Invoke();
}
