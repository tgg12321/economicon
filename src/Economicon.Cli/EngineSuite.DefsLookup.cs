// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The suite's lookup scenario, <c>engine:defs-lookup</c>, and the pass it runs. In a file of its own, as
/// rules-load is: the suite's own file is at the length the build allows. Its size and budget are written
/// beside its load (<see cref="DefsLookupLoad"/>), not with the other scenarios'.
/// </summary>
public sealed partial class EngineSuite
{
    private DefsLookupLoad? _defsLookup;

    /// <summary>
    /// How many def fields the latest pass of <c>defs-lookup</c> read; none until it has run. A tick reads
    /// every slot it was given or throws, so the count says which ticks really ran.
    /// </summary>
    public long DefsLookupReads => _defsLookup?.Reads ?? 0;

    /// <summary>
    /// The fold of every field the latest pass of <c>defs-lookup</c> read; zero until it has run. A tick's
    /// million reads are the pass's whole work, so the fold says that nothing in the loop was elided.
    /// </summary>
    public ulong DefsLookupAccumulated => _defsLookup?.Accumulated ?? 0;

    // The scenario as the suite hands it over. A tick and not a load, although its start reads a pack: the
    // reads it measures are the ones a system does inside a tick, so one byte allocated fails it.
    private BenchmarkScenario DefsLookupScenario() =>
        new($"{Name}:defs-lookup", DefsLookupLoad.WarmUpTicks, DefsLookupLoad.MeasuredTicks,
            DefsLookupLoad.Budget, StartDefsLookup)
        {
            // How many reads the pass really did, and what they folded to: the report then says which ticks
            // ran without a reader of it running a test (DefsLookupLoad.Produced).
            Produced = () => _defsLookup?.Produced ?? "0 fields read",
        };

    // A pass of its own for every start, as the suite's other scenarios have: the pack is read, the defs are
    // bound and the database is built in the start, so a tick reads by slot and does nothing else.
    private Action<long> StartDefsLookup(TimeProvider time)
    {
        var load = new DefsLookupLoad();
        _defsLookup = load;

        return load.RunTick;
    }
}
