// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Audio;

/// <summary>Why a sound somebody asked for is not playing (<see cref="SoundRefusal"/>).</summary>
public enum SoundRefused
{
    /// <summary>
    /// The mixer was already playing as many sounds as it may at once, so the sound that had been playing
    /// longest gave way to the one just asked for.
    /// </summary>
    VoiceLimit,

    /// <summary>No pack of the load holds a sound of the ID that was played.</summary>
    UnknownSound,

    /// <summary>
    /// The load could not make the sound playable: its file was missing, its bytes were not a sound format
    /// the engine reads, or one of its fields named something no pack holds. The content fault says where.
    /// </summary>
    Unplayable,

    /// <summary>
    /// A music track's decoder did not keep up with the mixer, so silence was played until it caught up.
    /// One of these is remembered however long the stretch lasted; <see cref="Mixer.StarvedFrames"/> says
    /// how long.
    /// </summary>
    DecoderStarved,
}
