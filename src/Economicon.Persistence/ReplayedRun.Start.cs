// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence;

/// <summary>
/// What a playback is refused on and what its world is built from: a replay records the engine version,
/// the modules and the size of the content the run was built over, and every one of them has to be what
/// the playback has before a tick of it runs (design section 6).
/// </summary>
public sealed partial class ReplayedRun
{
    // What a refusal says differs, which is also what its reader groups by.
    private const string TheModuleList = "module list";

    // A playback times no tick and compares the hash of the tick it has just run, so the world keeps one of
    // each, as a scenario run does.
    private const int TheLatestTickAlone = 1;
    private const int TheLatestHashTickAlone = 1;

    // A replay means nothing on an engine, a module list or content it was not recorded on (design section
    // 6), so it is refused here, before a world is built and therefore before any tick runs.
    private static void RefuseUnlessRecordedHere(
        Replay replay, IReadOnlyList<ReplayModule>? playing, ReplayWorldHost host, ContentFingerprint here)
    {
        var recorded = replay.Content;
        if (replay.SimulationVersion != EngineInfo.SimulationVersion)
        {
            throw ReplayRecordedElsewhereException.OfTheEngineVersion(
                replay.SimulationVersion, EngineInfo.SimulationVersion, recorded, here);
        }

        if (recorded.FirstDifferenceFrom(here) is { } difference)
        {
            throw ReplayRecordedElsewhereException.OfTheContent(difference, recorded, here);
        }

        var defsHere = host.Defs?.Count ?? 0;
        if (replay.WorldInputs.DefCount != defsHere)
        {
            throw ReplayRecordedElsewhereException.OfTheDefCount(
                replay.WorldInputs.DefCount, defsHere, recorded, here);
        }

        if (playing is not null)
        {
            RefuseUnlessTheseModules(replay.Modules, playing, recorded, here);
        }
    }

    // What the playback's own load comes to, measured against the replay's: the packs, the code they
    // brought and the content hash are the host's, and the module list is the replay's own, because the
    // world a playback builds is built from the list the replay records. Both sides therefore hold the same modules by construction, and a
    // module at another version is refused once, where the world is built, in the module list's own wording.
    private static ContentFingerprint TheContentHere(Replay replay, ReplayWorldHost host)
    {
        var loaded = host.Content ?? ContentFingerprint.OfNoPacks([]);
        return ContentFingerprint.Of(
            loaded.Packs, replay.Content.Modules, loaded.Code, loaded.ContentHash);
    }

    // The ids and versions on both sides, not their order: the playback's order is the replay's own, because
    // the world is built from the list the replay records.
    private static void RefuseUnlessTheseModules(
        IReadOnlyList<ReplayModule> recorded,
        IReadOnlyList<ReplayModule> playing,
        ContentFingerprint recordedContent,
        ContentFingerprint contentHere)
    {
        foreach (var module in recorded)
        {
            var here = ModuleIn(playing, module.Id);
            if (here is null)
            {
                throw ReplayRecordedElsewhereException.Of(
                    TheModuleList, Text(module), $"no module '{module.Id}'", recordedContent, contentHere);
            }

            if (here.Value.Version != module.Version)
            {
                throw ReplayRecordedElsewhereException.Of(
                    TheModuleList, Text(module), Text(here.Value), recordedContent, contentHere);
            }
        }

        foreach (var module in playing)
        {
            if (ModuleIn(recorded, module.Id) is null)
            {
                throw ReplayRecordedElsewhereException.Of(
                    TheModuleList, $"no module '{module.Id}'", Text(module), recordedContent, contentHere);
            }
        }
    }

    private static ReplayModule? ModuleIn(IReadOnlyList<ReplayModule> modules, NamespacedId id)
    {
        foreach (var module in modules)
        {
            if (module.Id == id)
            {
                return module;
            }
        }

        return null;
    }

    private static string Text(ReplayModule module) => $"module '{module.Id}' version {module.Version}";

    private static World TheWorldOf(
        Replay replay, Func<NamespacedId, IModule?> modules, ReplayWorldHost host, ContentFingerprint here)
    {
        var inputs = replay.WorldInputs;
        return new WorldBuilder(TheModulesOf(replay.Modules, modules, replay.Content, here))
        {
            Seed = inputs.Seed,
            Time = host.Time,
            Log = host.Log,
            Metrics = host.Metrics,
            Profiler = host.Profiler,
            Jobs = host.Jobs,
            Defs = host.Defs ?? DefDatabase.None(),
            Rules = host.Rules ?? CompiledRules.None(),
            ChunkSize = inputs.ChunkSize,
            MaximumLiveEntityIds = inputs.MaximumLiveEntityIds,
            StartingEntityRows = inputs.StartingEntityRows,
            StartingEntityCommands = inputs.StartingEntityCommands,
            CheckpointInterval = inputs.CheckpointInterval,
            CheckInterval = host.CheckInterval,
            CommandCapacity = inputs.CommandCapacity,
            CommandPayloadByteCapacity = inputs.CommandPayloadByteCapacity,
            CommandPayloadByteLimit = inputs.CommandPayloadByteLimit,
            EventCapacity = inputs.EventCapacity,
            TimedTickCapacity = TheLatestTickAlone,
            HashTickCapacity = TheLatestHashTickAlone,
        }.Build();
    }

    // What the caller answers for each recorded module, refused where it has none of that id or one at
    // another version: a module's version is part of what the run was, as the engine version is.
    private static IModule[] TheModulesOf(
        IReadOnlyList<ReplayModule> recorded,
        Func<NamespacedId, IModule?> modules,
        ContentFingerprint recordedContent,
        ContentFingerprint contentHere)
    {
        var built = new IModule[recorded.Count];
        for (var order = 0; order < recorded.Count; order++)
        {
            var module = recorded[order];
            built[order] = modules(module.Id) ?? throw ReplayRecordedElsewhereException.Of(
                TheModuleList, Text(module), $"no module '{module.Id}'", recordedContent, contentHere);
            if (built[order].Version != module.Version)
            {
                throw ReplayRecordedElsewhereException.Of(
                    TheModuleList,
                    Text(module),
                    $"module '{module.Id}' version {built[order].Version}",
                    recordedContent,
                    contentHere);
            }
        }

        return built;
    }
}
