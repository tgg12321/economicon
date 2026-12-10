// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The suite's rules scenario, <c>engine:rules-load</c>, and the pass it runs. In a file of its own, as
/// pack-order is: with it beside the nine others, the suite's file passed the length the build allows. Its size
/// and budget are written beside its load (<see cref="RulesLoad"/>), not with the other scenarios'.
/// </summary>
public sealed partial class EngineSuite
{
    private RulesLoad? _rulesLoad;

    /// <summary>
    /// The fold of every rule result the latest pass of <c>rules-load</c> evaluated; zero until it has run. A
    /// tick's evaluations are the pass's whole work, so the fold says which ticks really ran: no evaluation
    /// can be dropped while its result is read here.
    /// </summary>
    public ulong RulesLoadAccumulated => _rulesLoad?.Accumulated ?? 0;

    // The scenario as the suite hands it over.
    private BenchmarkScenario RulesLoadScenario() =>
        new($"{Name}:rules-load", RulesLoad.WarmUpTicks, RulesLoad.MeasuredTicks, RulesLoad.Budget, StartRulesLoad)
        {
            // The fold of the pass's rule results, in the 16 hex digits the other folds are written in: the
            // report then says which ticks really ran, and carries the one number a reader can compare
            // between two machines, or between a regular and a NativeAOT build, without running a test.
            Produced = () => FormattableString.Invariant($"0x{RulesLoadAccumulated:X16}"),
        };

    // A pass of its own for every start, as the suite's other loads have. The start is where the pass's table
    // is drawn and its two rules are compiled, so a tick evaluates and does nothing else.
    private Action<long> StartRulesLoad(TimeProvider time)
    {
        var load = new RulesLoad();
        _rulesLoad = load;

        return load.RunTick;
    }
}
