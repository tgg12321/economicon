// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;

namespace Economicon.Persistence;

/// <summary>
/// What a host lends the world a replay is played back in: the clock its systems time their work by, the log,
/// metric sampler and profiler they write into, and the thread pool they split their work across.
/// </summary>
/// <remarks>
/// A replay records none of these, because none of them changes what a run computes (see
/// <see cref="ReplayWorldInputs"/>), so the host playing one back brings its own. That is why a playback on
/// another thread count than the recording still reaches the same checkpoint hashes.
/// </remarks>
public sealed record ReplayWorldHost
{
    /// <summary>The clock the world times its ticks by. Nothing a run computes reads it.</summary>
    public required TimeProvider Time { get; init; }

    /// <summary>Where the world's systems write their log lines, metrics and tick timings.</summary>
    public required JsonLinesLog Log { get; init; }

    public required MetricSampler Metrics { get; init; }

    public required Profiler Profiler { get; init; }

    /// <summary>The thread pool the world's systems run their chunks on. Stays the host's to dispose.</summary>
    public required JobScheduler Jobs { get; init; }

    /// <summary>
    /// The content the played-back world reads, which a replay records only the size of: a replay does not
    /// carry a pack, so the host loads the packs the recording ran over and hands the database in here. Null,
    /// the default, is a playback with no content, and a replay recorded over any is refused on it.
    /// </summary>
    public DefDatabase? Defs { get; init; }

    /// <summary>
    /// The rules compiled from that content, which the played-back world's systems read their values out of.
    /// Null, the default, is a playback against an empty catalogue, which no module that binds a rule value
    /// can be built on: a host that loaded packs hands in the rules it compiled from them, and a host of a
    /// run over no pack hands in none against its own modules' catalogue.
    /// </summary>
    public CompiledRules? Rules { get; init; }

    /// <summary>
    /// The fingerprint of the content the host loaded, which the playback is held to: a replay records the
    /// fingerprint of the load it ran over, and a playback over anything else is refused before a world is
    /// built. Null, the default, is a playback that loaded no pack, and a replay recorded over one is
    /// refused naming it. The module list of this fingerprint is not read: a replay's world is built from
    /// the module list the replay itself records, so that list is the same on both sides and a module at
    /// another version is refused once, as a module difference.
    /// </summary>
    public ContentFingerprint? Content { get; init; }

    /// <summary>
    /// How often the played-back world checks its invariants, with the meaning of
    /// <see cref="Economicon.Sim.WorldBuilder.CheckInterval"/>: null for the engine's own switch to decide, 0
    /// for a world that never checks, n for every nth tick. A replay does not record the interval the run
    /// used, so a host reproducing a run's failure passes the interval the run had; a host that plays a run
    /// back only to photograph the world it left passes 0, because a world checking oftener than the run did
    /// would stop at a tick the run got past. A check reads state and never changes it, so a playback reaches
    /// the same checkpoint hashes whichever interval it is given.
    /// </summary>
    public int? CheckInterval { get; init; }
}
