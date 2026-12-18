// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The orders of one run: the ones its scenario scripted, which it submits to the session once the tick
/// each was written against has run, and what they came to - submitted, applied and refused, slot by slot -
/// which its report carries (work/m2-play-sessions/goal.md, Scripted commands).
/// </summary>
internal sealed partial class ScenarioRun
{
    // A reload is an order like any other: the host submits it from its own slot, so it is counted in the
    // report and recorded in the command log and the replay, which is what makes a reloaded run replayable.
    private const int TheHostsSlot = 0;

    private static readonly NamespacedId TheReloadCommand = new(ContentReloads.CommandType);

    private readonly ScriptedCommands _scripted;
    private readonly CommandTally _commands;

    /// <summary>
    /// What the run's orders came to: how many each player slot submitted, how many its ticks applied and
    /// how many its world refused, with the refused ones (.claude/rules/visibility.md).
    /// </summary>
    public CommandTally Commands => _commands;

    /// <summary>
    /// How many command types or tunables a refused order's message names before it says how many there are
    /// in all (.claude/rules/visibility.md).
    /// </summary>
    public int PageSize => _scenario.Settings.PageSize;

    /// <summary>
    /// Submits one command from <paramref name="slot"/> and counts it in the run's report, the one way an
    /// order from outside reaches the run's world: the scenario's own scripted orders take this path too, so
    /// what the world applies is what the run's recording holds.
    /// </summary>
    /// <returns>The tick the command was sent for, which is the first tick that can apply it.</returns>
    public long Submit(int slot, NamespacedId type, ReadOnlySpan<byte> payload)
    {
        var targetTick = _played.Session.Submit(slot, type, payload);
        _commands.Submitting(slot);
        return targetTick;
    }

    // The tick's own orders, then the ones the scenario scripted after it, which the session hands the tick
    // the turn delay points at. Both are outside the time the tick is measured over, because a scenario's
    // script is the run's doing and not the world's.
    private void TheOrdersOf(long tick)
    {
        _commands.TickClosed(_world);
        _scripted.SubmitThoseAfter(tick, _played.Session, _commands);
    }

    // What an edit to a watched pack came to, once the tick that closed is behind it: a candidate the
    // background read staged is put in use by a command of this tick, so the swap lands at the start of the
    // next one and no system ever sees a database change under it (work/m3-hot-reload/goal.md).
    private void TheReloadOf()
    {
        if (_reloads is { } reloads && reloads.TickClosed(out var reload))
        {
            _ = Submit(TheHostsSlot, TheReloadCommand, reload);
        }
    }
}
