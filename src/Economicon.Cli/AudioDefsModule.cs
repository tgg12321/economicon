// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Audio;
using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The module that brings the sound, music and bus def types, so every verb that reads content knows the defs the
/// engine's own audio pack holds and the ones a game or a mod writes beside them. A def type reaches a load
/// through a module and no other way (<c>ModuleDefTypes</c>), and the reader it is bound with lives here
/// rather than in the audio assembly (<see cref="SoundDefJson"/>).
/// </summary>
internal sealed class AudioDefsModule : IModule
{
    /// <inheritdoc />
    public NamespacedId Id { get; } = new($"{PackManifest.ReservedId}:audio-defs");

    /// <inheritdoc />
    public ModuleVersion Version => new(1, 0, 0);

    /// <inheritdoc />
    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>
    /// The module brings def types and nothing else: the buses and sounds are built by the audio content's
    /// own check as a load runs, so there is no store, system or command of its own.
    /// </summary>
    public void Register(ModuleBuilder builder)
    {
    }

    /// <inheritdoc />
    public void RegisterDefTypes(DefTypeRegistry defTypes)
    {
        ArgumentNullException.ThrowIfNull(defTypes);
        defTypes.Add<BusDef>(Buses.DefType, SoundDefJson.Default);
        defTypes.Add<SoundDef>(PackSounds.DefType, SoundDefJson.Default);
        defTypes.Add<MusicDef>(PackMusic.DefType, SoundDefJson.Default);
    }
}
