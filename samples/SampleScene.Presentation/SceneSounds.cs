// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Audio;
using Economicon.Content;
using Economicon.Core;

namespace SampleScene.Presentation;

/// <summary>
/// What the sample's scene sounds like: a chime a press plays and a track that runs under it, each named by
/// its content ID and played out of whatever pack the load order resolves that ID to. Nothing here reads a
/// file or names a sample rate: the scene names sounds, their volume and their bus are a def's business, and
/// the engine's public audio API plays them - which is the path a mod takes too
/// (<c>samples/SampleSceneModPack</c> replaces the chime and turns its bus down without this file changing).
/// </summary>
/// <remarks>
/// The simulation knows nothing of this. The chime is played from the frame that saw the press, the track
/// from the program that composed the scene, and nothing either does is ever read back into a tick.
/// </remarks>
public sealed class SceneSounds : IDisposable
{
    /// <summary>How many sounds the scene may have playing at once: the track, a chime, and room over them.</summary>
    public const int Voices = 8;

    private readonly Mixer _mixer = new(Voices);
    private readonly PackSounds _sounds;
    private readonly PackMusic _music;

    /// <summary>
    /// Readies the scene's sounds out of <paramref name="packs"/>: the packs a load has, in load order, so
    /// the last one holding a file for an ID is the one heard. Nothing is read until
    /// <see cref="Load"/> has run over the load's defs.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="packs"/> is null.</exception>
    public SceneSounds(ContentLookup packs)
    {
        ArgumentNullException.ThrowIfNull(packs);
        _sounds = new PackSounds(packs, _mixer);
        _music = new PackMusic(packs, _mixer);
    }

    /// <summary>The chime a press of the scene's recolour plays, which a pack later in the load order may ship its own file for.</summary>
    public static NamespacedId Chime => new("sample.scene:chime");

    /// <summary>The track that runs under the scene, streamed from its pack and looping.</summary>
    public static NamespacedId Theme => new("sample.scene:theme");

    /// <summary>The mixer the scene plays into, which a host hands its sound device.</summary>
    public Mixer Mixer => _mixer;

    /// <summary>
    /// Reads the sound, music and bus defs of <paramref name="defs"/>, reporting whatever a pack got wrong
    /// into <paramref name="faults"/>. It has the shape a content load's later stages take, so whoever
    /// composes the game hands this to the load as it hands the renderer's own stages.
    /// </summary>
    public void Load(ImmutableArray<BoundDef> defs, ICollection<ContentError> faults)
    {
        _sounds.Load(defs, faults);
        _music.Load(defs, faults);
    }

    /// <summary>Plays the chime once, or no voice at all when the load had no sound for it.</summary>
    public Voice PlayTheChime() => _sounds.Play(Chime);

    /// <summary>Starts the track, or no voice at all when the load had no track for it.</summary>
    public Voice PlayTheTheme() => _music.Play(Theme);

    /// <summary>
    /// Closes the files the track is streamed from. It goes before the packs those files came out of, as any
    /// reader of a pack does.
    /// </summary>
    public void Dispose() => _music.Dispose();
}
