// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// The orders of one run: the ones its scenario scripted, which it submits to the session once the tick
/// each was written against has run, and what they came to - submitted, applied and refused, slot by slot -
/// which its report carries (work/m2-play-sessions/goal.md, Scripted commands).
/// </summary>
internal sealed partial class ScenarioRun
{
    private readonly ScriptedCommands _scripted;
    private readonly CommandTally _commands;

    /// <summary>
    /// What the run's orders came to: how many each player slot submitted, how many its ticks applied and
    /// how many its world refused, with the refused ones (.claude/rules/visibility.md).
    /// </summary>
    public CommandTally Commands => _commands;

    // The tick's own orders, then the ones the scenario scripted after it, which the session hands the tick
    // the turn delay points at. Both are outside the time the tick is measured over, because a scenario's
    // script is the run's doing and not the world's.
    private void TheOrdersOf(long tick)
    {
        _commands.TickClosed(_world);
        _scripted.SubmitThoseAfter(tick, _played.Session, _commands);
    }
}
