// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Persistence;
using Economicon.Session;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// How a peered run builds the pieces each peer needs: its world, the log it records its turns into, and the
/// content it claims to the group before the first tick.
/// </summary>
internal sealed partial class ScenarioPeers
{
    private static World TheWorldOf(
        IReadOnlyList<IModule> modules, ScenarioFile scenario, ScenarioWorldContent content, TimeProvider time,
        JobScheduler jobs, JsonLinesLog log, MetricSampler metrics, Profiler profiler) =>
        new WorldBuilder(modules)
        {
            Seed = scenario.Seed,
            Defs = content.Defs,
            Rules = content.Rules,
            Time = time,
            Log = log,
            Metrics = metrics,
            Profiler = profiler,
            Jobs = jobs,
            ChunkSize = ChunkSize,
            MaximumLiveEntityIds = scenario.Settings.MaximumEntities,
            StartingEntityRows = scenario.Settings.MaximumEntities,
            StartingEntityCommands = scenario.Settings.MaximumEntities,
            TimedTickCapacity = TheLatestTickAlone,
            CheckInterval = scenario.Settings.CheckInterval,
            CheckpointInterval = scenario.Settings.CheckpointInterval,
            HashTickCapacity = TheLatestTickAlone,
        }.Build();

    // The log a peer records its turns' commands into, carrying the command types its own world's modules
    // registered, so one peer's records read back as another's do.
    private static CommandLogWriter RecorderOf(World world, MemoryStream into) =>
        new(
            into,
            OnePlayerSession.CommandTypesOf(world),
            PlaySessionBuilder.DefaultCommandPayloadByteLimit,
            CommandLogWriter.DefaultBufferByteCapacity);

    // The group refuses before the first tick any peer whose claim is not the ordering peer's, so a peered
    // run never plays content the peers disagree on (goal.md, "Session start").
    private static PeerGroup TheGroupOf(
        ScenarioFile scenario, int turnDelay, World[] worlds, IReadOnlyList<ContentFingerprint> claimed,
        CommandLogWriter[]? recorders)
    {
        return new PeerGroupBuilder(worlds)
        {
            SlotCount = scenario.Slots,
            TurnDelay = turnDelay,
            CommandTypes = OnePlayerSession.CommandTypesOf(worlds[PeerGroup.OrderingPeer]),
            Fingerprints = claimed,
            CommandLogs = recorders,
        }.Build();
    }

    /// <summary>
    /// What each peer claims at the start: the packs and defs of the one load every peer of this process
    /// reads, under the modules that peer itself built. A host that builds its modules per peer can hand one
    /// peer another version of a module, and that is a game the peers would not simulate alike, so the
    /// module list is per peer even where the content under it is shared.
    /// </summary>
    private static ContentFingerprint[] WhatEachPeerLoaded(
        ContentFingerprint loaded, IReadOnlyList<IModule>[] modules)
    {
        var claimed = new ContentFingerprint[modules.Length];
        for (var peer = 0; peer < modules.Length; peer++)
        {
            claimed[peer] = ContentFingerprint.Of(
                loaded.Packs, ScenarioContent.Fingerprinted(modules[peer]), loaded.Code, loaded.ContentHash);
        }

        return claimed;
    }
}
