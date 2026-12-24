// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Audio.Tests;

/// <summary>
/// The sound and bus def types as whoever loads them registers them, which is the one path a game and a mod
/// both go through. The engine ships no module of its own for them yet: the host that opens the device
/// registers them (T7), and until then a test stands in for that host.
/// </summary>
internal sealed class SoundModule : IModule
{
    public NamespacedId Id => new("base:sound-module");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
    }

    public void RegisterDefTypes(DefTypeRegistry defTypes)
    {
        defTypes.Add<BusDef>(Buses.DefType, SoundJson.Default);
        defTypes.Add<SoundDef>(PackSounds.DefType, SoundJson.Default);
        defTypes.Add<MusicDef>(PackMusic.DefType, SoundJson.Default);
    }
}
