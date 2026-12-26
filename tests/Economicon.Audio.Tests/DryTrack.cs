// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Audio.Tests;

/// <summary>Brings a playing track to where it has nothing left to play and nothing more is coming.</summary>
internal static class DryTrack
{
    // What a decoder gets to fill the ring or to reach a held read on a PC that is busy with everything else.
    private static readonly TimeSpan DecodingPatience = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Brings <paramref name="mixer"/> to the edge of one stretch of silence, with no frame left anywhere that
    /// could end it. The ring is filled to the brim before the file is held, so the decoding thread is asleep
    /// rather than inside a read, and the ring is then emptied only as far as a whole block, so the silence
    /// itself begins with a render of the caller's, after that thread has parked at the held read. A busy PC
    /// schedules it late: a frame arriving after the silence began would end it, and the next stretch would be
    /// counted a second time.
    /// </summary>
    public static void AboutToStarve(Mixer mixer, MusicTrack track, HeldStream held, float[] mixed)
    {
        var starvations = mixer.Starvations;
        Assert.That(
            SpinWait.SpinUntil(() => track.Ahead == MusicTrack.RingFrames, DecodingPatience),
            Is.True,
            "the decoder never filled the ring, so holding the file would have caught it inside a read");
        held.Hold();

        Assert.That(
            SpinWait.SpinUntil(
                () =>
                {
                    Empty(mixer, track, mixed);
                    return held.Parked;
                },
                DecodingPatience),
            Is.True,
            $"the decoding thread never parked at the held read: {track.Ahead} frames ahead of "
                + $"{MusicTrack.RingFrames}, parked {held.Parked}, ended {track.Ended}, "
                + $"fault '{track.Fault}', {mixer.Starvations} starvations");

        // What the decoder wrote between the last look at the ring and parking: no more can follow it.
        Empty(mixer, track, mixed);
        Assert.That(mixer.Starvations, Is.EqualTo(starvations), "the silence began before the decoder had parked");
    }

    // Renders the whole blocks the track holds and leaves what is under a block: a render over a ring the
    // decoder may yet add to would start the stretch of silence too early.
    private static void Empty(Mixer mixer, MusicTrack track, float[] mixed)
    {
        while (track.Ahead >= mixed.Length / Mixer.Channels)
        {
            mixer.Render(mixed);
        }
    }
}
