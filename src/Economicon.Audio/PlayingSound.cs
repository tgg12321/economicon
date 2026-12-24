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
    Voice Voice, NamespacedId Sound, Bus Bus, float Volume, float Pitch, bool Loops);
