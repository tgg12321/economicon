// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Sim;

namespace Economicon.Persistence;

/// <summary>
/// A playback reached the tick a recorded run reloaded its content at (work/m3-hot-reload/goal.md, Replay and
/// save boundary). It cannot follow it: a reload puts the candidate database the run's host had prepared and
/// staged in use, a playback has none staged, and the ticks after the swap read content the recording no
/// longer names. The ticks before it are played and their checkpoints compared, so what the playback holds
/// when this is thrown is the run up to the reload.
/// </summary>
/// <remarks>
/// The parts are kept beside the message so a tool can report them without reading English: the
/// <see cref="Tick"/> the swap applied at, the <see cref="ContentBefore"/> the recording was made over and
/// the <see cref="ContentAfter"/> the reload put in use. It is an
/// <see cref="InvalidOperationException"/> because that is what a caller playing a replay back already
/// catches for a replay it cannot play.
/// </remarks>
/// <param name="message">The tick and both fingerprints.</param>
/// <param name="innerException">What led to it, when something did.</param>
public sealed class ReplayStoppedAtAReloadException(string message, Exception? innerException = null)
    : InvalidOperationException(message, innerException)
{
    /// <summary>The tick the reload applied at, the first the playback did not run.</summary>
    public required long Tick { get; init; }

    /// <summary>
    /// The whole fingerprint of the content the recording was made over, with its parts: what the ticks
    /// before the reload read, and what the playback has loaded.
    /// </summary>
    public required string ContentBefore { get; init; }

    /// <summary>
    /// The fingerprint the reload put in use, as one number. A recorded reload carries nothing else of the
    /// content it swapped to: the packs behind it are the host's, not the recording's.
    /// </summary>
    public required string ContentAfter { get; init; }

    /// <summary>
    /// The refusal of a playback standing at the tick <paramref name="tick"/> reload applied at, which swapped
    /// the content <paramref name="before"/> for the one <paramref name="after"/> fingerprints.
    /// </summary>
    internal static ReplayStoppedAtAReloadException At(long tick, ContentFingerprint before, ulong after)
    {
        var recorded = before.WithItsParts();
        var reloaded = "0x" + after.ToString("X16", CultureInfo.InvariantCulture);
        return new(string.Create(
            CultureInfo.InvariantCulture,
            $"The run reloaded its content at tick {tick}, which a playback cannot follow: the candidate the "
            + $"run's host prepared is not here, so the ticks from that one on read other content than the "
            + $"recording holds. The recording was made over {recorded}; the reload put {reloaded} in use. "
            + $"Play back from a save taken after the reload instead."))
        {
            Tick = tick,
            ContentBefore = recorded,
            ContentAfter = reloaded,
        };
    }
}
