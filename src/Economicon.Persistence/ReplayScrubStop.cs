// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.Persistence;

/// <summary>
/// Why a scrubbed playback stopped short of the tick it was asked for: a tick past the end of the recording,
/// a checkpoint hash it did not reach, a recording made on something this build is not, or a recorded content
/// reload it cannot follow. A scrub answers its caller with this (<see cref="ReplayScrub.Stop"/>) rather than
/// throwing, because the caller asked for the jump between two frames and is not there to catch anything.
/// </summary>
/// <remarks>
/// At most one of <see cref="Difference"/>, <see cref="Refusal"/> and <see cref="Reload"/> is set, and none
/// of them is for a jump past the end of the recording, which has nothing to carry beyond the two ticks the
/// stop itself names. A caller that only shows the stop reads <see cref="Reason"/> and <see cref="Tick"/> and
/// never asks which it was; one that reports the parts - which side to change, both fingerprints - reads the
/// one it finds, which carries them already, so a tool reports a stop without reading English.
/// </remarks>
public sealed class ReplayScrubStop
{
    /// <summary>
    /// The tick the stop is at: the checkpoint whose hashes differ, the tick a recorded reload applied at,
    /// or <see cref="ReplayScrub.BeforeTheFirstTick"/> for a recording refused before a tick of it ran.
    /// </summary>
    public required long Tick { get; init; }

    /// <summary>
    /// What a person reads: the engine's own sentence for this stop, naming the tick and both values.
    /// </summary>
    public required string Reason { get; init; }

    /// <summary>The checkpoint whose hashes differ, or null when something else stopped the playback.</summary>
    public ReplayDifference? Difference { get; init; }

    /// <summary>
    /// The recording refused as it was opened, or null when something else stopped the playback. The scrub
    /// went on standing in the recording it already had.
    /// </summary>
    public ReplayRecordedElsewhereException? Refusal { get; init; }

    /// <summary>
    /// The recorded content reload the playback cannot follow, or null when something else stopped it.
    /// </summary>
    public ReplayStoppedAtAReloadException? Reload { get; init; }

    /// <summary>
    /// The stop of a jump to a tick past the end of the recording, which played as far as the recording goes
    /// and stands at its last tick. The playback answers such a jump rather than faulting its own thread
    /// with it: a game drives the playback from its own interface too, and not only through a panel that
    /// refuses the tick itself (work/m5-replay-scrubber/progress.md, T9).
    /// </summary>
    internal static ReplayScrubStop PastTheEnd(long asked, long lastTick) =>
        new()
        {
            Tick = lastTick,
            Reason = string.Create(
                CultureInfo.InvariantCulture,
                $"The recording holds ticks 0 to {lastTick}, so it has no tick {asked}. The playback stands "
                + $"at tick {lastTick}, which is as far as the recording goes."),
        };

    /// <summary>The stop of a playback that reached a state the recording does not hold.</summary>
    internal static ReplayScrubStop Of(ReplayDifference difference) =>
        new()
        {
            Tick = difference.Tick,
            Difference = difference,
            Reason = string.Create(
                CultureInfo.InvariantCulture,
                $"The playback reached a different state than the recording at tick {difference.Tick}: the "
                + $"recording holds {Hex(difference.Recorded)}, and the playback made "
                + $"{Hex(difference.Played)}. Every tick from that one on would follow from a state that has "
                + $"already drifted, so the playback stopped there."),
        };

    /// <summary>The stop of a recording this build cannot play at all, refused as it was opened.</summary>
    internal static ReplayScrubStop Of(ReplayRecordedElsewhereException refusal) =>
        new()
        {
            Tick = ReplayScrub.BeforeTheFirstTick,
            Refusal = refusal,
            Reason = refusal.Message,
        };

    /// <summary>The stop of a playback standing at the tick a recorded run reloaded its content at.</summary>
    internal static ReplayScrubStop Of(ReplayStoppedAtAReloadException reload) =>
        new()
        {
            Tick = reload.Tick,
            Reload = reload,
            Reason = reload.Message,
        };

    // As a replay's own refusals print a hash, so that one stop's hashes read like another's.
    private static string Hex(ulong hash) => "0x" + hash.ToString("X16", CultureInfo.InvariantCulture);
}
