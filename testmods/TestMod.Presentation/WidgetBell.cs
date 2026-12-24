// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Audio;
using Economicon.Content;
using Economicon.Core;

namespace TestMod.Presentation;

/// <summary>
/// The stand-in presentation mod's shop bell: two sounds, each named by its content ID and played out of
/// whatever pack the load order resolves that ID to. The bell is the base game's sound; the chime is a sound
/// only this mod ships. Nothing here reads a file or names a type of the audio assembly's internals: the mod
/// names sounds and the engine's public audio API plays them, which is the path the engine's own code takes
/// (<see cref="WidgetShopfront"/> does the same with pictures).
/// </summary>
public sealed class WidgetBell
{
    /// <summary>How many sounds the bell may have playing at once: the bell, the chime and room over them.</summary>
    public const int Voices = 4;

    private readonly Mixer _mixer = new(Voices);
    private readonly PackSounds _sounds;

    /// <summary>
    /// Hangs the bell with its sounds coming out of <paramref name="packs"/>: the packs a load has, in load
    /// order, so the last one holding a file for an ID is the one heard.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="packs"/> is null.</exception>
    public WidgetBell(ContentLookup packs)
    {
        ArgumentNullException.ThrowIfNull(packs);
        _sounds = new PackSounds(packs, _mixer);
    }

    /// <summary>The base game's bell, which a pack later in the load order may ship its own file for.</summary>
    public static NamespacedId Bell => new("base:widget-bell");

    /// <summary>The mod's own chime, which no other pack has a sound for.</summary>
    public static NamespacedId Chime => new("testmod:widget-chime");

    /// <summary>How many of the bell's sounds are playing.</summary>
    public int Ringing => _mixer.Playing;

    /// <summary>
    /// Reads the sound defs of <paramref name="defs"/>, reporting whatever a pack got wrong into
    /// <paramref name="faults"/>. It has the shape a content load's later stages take, so whoever composes
    /// the game hands this to the load as it hands the renderer's own stages (<c>ContentLoad.Of</c>).
    /// </summary>
    public void LoadWhatItRings(ImmutableArray<BoundDef> defs, ICollection<ContentError> faults) =>
        _sounds.Load(defs, faults);

    /// <summary>Rings the base game's bell, or no voice at all when the load had no sound for it.</summary>
    public Voice Ring() => _sounds.Play(Bell);

    /// <summary>Plays the mod's own chime, or no voice at all when the load had no sound for it.</summary>
    public Voice ChimeIn() => _sounds.Play(Chime);

    /// <summary>
    /// Mixes the next block of what is ringing into <paramref name="block"/>, which is what a sound device
    /// takes from a game's mixer. A test reads the samples back out of it and hears the bell without a device.
    /// </summary>
    public void MixTheNextBlock(Span<float> block) => _mixer.Render(block);
}
