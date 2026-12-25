// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Audio;

/// <summary>
/// One voice in play as the mixer reports it: which sound it is playing, under which bus, and the volume,
/// pitch and looping it is playing at right now rather than the ones its def asked for
/// (work/engine-audio/progress.md, T4).
/// </summary>
/// <param name="Voice">The handle the mixer gave whoever started it.</param>
/// <param name="Sound">The sound's ID, or no ID at all for samples that came from no pack.</param>
/// <param name="Bus">The bus it plays under, whose gain says how loud it is really heard.</param>
/// <param name="Volume">The voice's own volume, from zero to one, the bus's gain left out.</param>
/// <param name="Pitch">How fast it is playing against its own recording.</param>
/// <param name="Loops">Whether it repeats until it is stopped.</param>
public readonly record struct PlayingSound(
    Voice Voice, NamespacedId Sound, Bus Bus, float Volume, float Pitch, bool Loops)
{
    /// <summary>
    /// Whether this is a music track being decoded as it plays rather than a sound the engine holds whole.
    /// </summary>
    public bool Streams { get; init; }

    /// <summary>
    /// Whether the last mix asked this track for more frames than its decoder had ready, which is silence a
    /// player would have heard. Never true of a sound the engine holds whole.
    /// </summary>
    public bool Starving { get; init; }

    /// <summary>
    /// How many frames of this track are decoded and waiting to be mixed, which says how much room the
    /// decoder has before the track would run dry. Zero for a sound the engine holds whole, which has
    /// nothing to wait for.
    /// </summary>
    public int Ahead { get; init; }
}
