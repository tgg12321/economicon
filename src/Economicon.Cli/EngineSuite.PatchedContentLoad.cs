// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The suite's patched-load scenario, <c>engine:patched-content-load</c>, and the pass it runs. In a file of
/// its own, as the suite's other loads are: the suite's own file is at the length the build allows. Its size
/// and budget are written beside its load (<see cref="PatchedContentLoad"/>).
/// </summary>
public sealed partial class EngineSuite
{
    private PatchedContentLoad? _patchedContentLoad;

    /// <summary>
    /// How many defs the latest pass of <c>patched-content-load</c> bound; none until it has run. A tick
    /// binds every def of the patched set or throws, so the count says which ticks really ran.
    /// </summary>
    public long PatchedContentLoadDefsBound => _patchedContentLoad?.DefsBound ?? 0;

    /// <summary>
    /// How many references the latest pass of <c>patched-content-load</c> resolved; none until it has run. A
    /// tick resolves every reference of the patched set or throws, so the count says the pass measured a load
    /// that really resolved them and not one that reported a fault.
    /// </summary>
    public long PatchedContentLoadReferencesResolved => _patchedContentLoad?.ReferencesResolved ?? 0;

    // The scenario as the suite hands it over.
    private BenchmarkScenario PatchedContentLoadScenario() =>
        new($"{Name}:patched-content-load", PatchedContentLoad.WarmUpTicks,
            PatchedContentLoad.MeasuredTicks, PatchedContentLoad.Budget, StartPatchedContentLoad)
        {
            // A load and not a tick, as the other loads are: loading runs as a background job and never
            // inside a tick (docs, design section 4.2), so the zero-byte rule says nothing about it and its
            // bytes are reported alone.
            MayAllocate = true,

            // What the pass loaded: the defs its ticks bound and the references those ticks resolved, so the
            // report says which ticks really ran and that the references of a patched, replaced and
            // inherited set really resolve (PatchedContentLoad.Produced).
            Produced = () => _patchedContentLoad?.Produced ?? "0 defs bound, 0 references resolved",
        };

    // A pass of its own for every start, as the suite's other loads have: the start checks the machine's two
    // packs are this bench's own, writes what is missing and registers the def types, so a tick reads, binds,
    // patches, inherits, resolves and builds the database and does nothing else.
    private Action<long> StartPatchedContentLoad(TimeProvider time)
    {
        var load = new PatchedContentLoad();
        _patchedContentLoad = load;

        return _ => load.RunTick();
    }
}
