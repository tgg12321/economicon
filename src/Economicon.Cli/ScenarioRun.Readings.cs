// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Session;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// What a run reads back to its host while it goes and once it ends: how far it got, whether it held, its
/// claims and its times, and the world and session it plays.
/// </summary>
internal sealed partial class ScenarioRun
{
    /// <summary>How many ticks the run has advanced, which is every one of them unless a tick failed.</summary>
    public long TicksRun => _world.Tick;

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

    /// <summary>
    /// Whether the run held: no engine error stopped a tick, and every claim the scenario made was reached
    /// and true.
    /// </summary>
    public bool Passed => _errors.Count == 0 && _claims.Held;

    /// <summary>The claims the scenario made, as far as the run has answered them.</summary>
    public ReadOnlySpan<JudgedAssertion> Claims => _claims.All;

    /// <summary>How many of the scenario's claims did not hold.</summary>
    public int FailedClaims
    {
        get
        {
            var failed = 0;
            foreach (var claim in _claims.All)
            {
                if (!claim.Held)
                {
                    failed++;
                }
            }

            return failed;
        }
    }

    /// <summary>What a whole tick of the run took, tick after tick: the readings the report's three numbers come off.</summary>
    public TickTimes WholeTickTimes => _tickTimes;

    /// <summary>
    /// The world the run ticks, for a host that reports what its systems took and what its stores hold -
    /// which is what a benchmark scenario over this path answers with (<c>EngineSuite</c>). Nothing writes
    /// to it but the run's own ticks.
    /// </summary>
    public World World => _world;
}
