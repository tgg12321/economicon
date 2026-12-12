// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The suite's whole-load scenario, <c>engine:content-load</c>, and the pass it runs. In a file of its own,
/// as <c>content-read</c> and <c>defs-lookup</c> are: the suite's own file is at the length the build allows.
/// Its size and budget are written beside its load (<see cref="WholeContentLoad"/>).
/// </summary>
public sealed partial class EngineSuite
{
    private WholeContentLoad? _contentLoad;

    /// <summary>
    /// How many defs the latest pass of <c>content-load</c> bound; none until it has run. A tick binds all
    /// 20,000 or throws, so the count says which ticks really ran.
    /// </summary>
    public long ContentLoadDefsBound => _contentLoad?.DefsBound ?? 0;

    /// <summary>
    /// How many references the latest pass of <c>content-load</c> resolved; none until it has run. A tick
    /// resolves every reference of the pack or throws, so the count says the pass measured a load that
    /// really resolved them and not one that reported a fault.
    /// </summary>
    public long ContentLoadReferencesResolved => _contentLoad?.ReferencesResolved ?? 0;

    // The scenario as the suite hands it over.
    private BenchmarkScenario ContentLoadScenario() =>
        new($"{Name}:content-load", WholeContentLoad.WarmUpTicks, WholeContentLoad.MeasuredTicks,
            WholeContentLoad.Budget, StartContentLoad)
        {
            // A load and not a tick, as content-read is: loading runs as a background job and never inside a
            // tick (docs, design section 4.2), so the zero-byte rule says nothing about it and its bytes are
            // reported alone.
            MayAllocate = true,

            // What the pass loaded: the defs its ticks bound and the references those ticks resolved, so the
            // report says which ticks really ran and that the references of the content really resolve
            // (WholeContentLoad.Produced).
            Produced = () => _contentLoad?.Produced ?? "0 defs bound, 0 references resolved",
        };

    // A pass of its own for every start, as the suite's other loads have: the start checks the machine's
    // pack is content-read's own and registers the def types, so a tick reads, binds, resolves and builds the
    // database and does nothing else.
    private Action<long> StartContentLoad(TimeProvider time)
    {
        var load = new WholeContentLoad();
        _contentLoad = load;

        return _ => load.RunTick();
    }
}
