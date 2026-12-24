// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Session;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// What a run reads back to its host while it goes and once it ends: how far it got, whether it held, its
/// claims and its times, and the world and session it plays.
/// </summary>
internal sealed partial class ScenarioRun
{
    /// <summary>How many ticks the world has seen, over a save it restored and this run together.</summary>
    public long TicksRun => _world.Tick;

    /// <summary>
    /// How many ticks this run played, which is every one the scenario asks for unless a tick failed. A run
    /// that restored a save plays its ticks on top of the ticks the save held, so it is behind the world's
    /// own count by the tick the save left it at.
    /// </summary>
    public long TicksPlayed => _world.Tick - StartedAtTick;

    /// <summary>How many systems the run's world ticks.</summary>
    public int SystemCount => _world.SystemCount;

    /// <summary>
    /// The most bytes the run's writers have held at once, which is what shows a run writes its report as it
    /// goes: the flush bound and the one entry that reached it, however long the run or however many hitches
    /// it captured (goal.md, Hitch capture).
    /// </summary>
    public long MostBytesBuffered => long.Max(_report.MostBytesBuffered, _hitches?.MostBytesBuffered ?? 0);

    /// <summary>
    /// The session the run's world is played inside (<see cref="PlayedWorld.Session"/>). Nothing but the
    /// run's own ticks advances it.
    /// </summary>
    public PlaySession Session => _played.Session;

    /// <summary>The claims the scenario made, as far as the run has answered them.</summary>
    public ReadOnlySpan<JudgedAssertion> Claims => _claims.All;

    /// <summary>What a whole tick of the run took, tick after tick: the readings the report's three numbers come off.</summary>
    public TickTimes WholeTickTimes => _tickTimes;

    /// <summary>
    /// The world the run ticks, for a host that reports what its systems took and what its stores hold -
    /// which is what a benchmark scenario over this path answers with (<c>EngineSuite</c>). Nothing writes
    /// to it but the run's own ticks.
    /// </summary>
    public World World => _world;

    /// <summary>
    /// The run's own log, for the parts of a host that write into it rather than answering a client: what a
    /// graphics device and a drawn frame report goes into the run folder's log beside everything else the
    /// run wrote, so an agent reads one file to see what a serve did (.claude/rules/visibility.md).
    /// </summary>
    public JsonLinesLog Log => _log;
}
