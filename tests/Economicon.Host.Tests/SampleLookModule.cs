// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Audio;
using Economicon.Audio.Tests;
using Economicon.Content;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;
using Economicon.Sim;

namespace Economicon.Host.Tests;

/// <summary>
/// Says what fields a material def, an input binding def and the sound, music and bus defs have, so the pack
/// that holds the sample scene's look, the keys it answers and the sounds it plays can be read here. Every one
/// of those def types lives outside the simulation assemblies, which no simulation module may reference, so
/// whoever draws a scene registers them: the program does it for itself and this does it for the tests
/// (questions.md, A1).
/// </summary>
internal sealed class SampleLookModule : IModule
{
    public NamespacedId Id => new("sample.scene:look");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
    }

    public void RegisterDefTypes(DefTypeRegistry defTypes)
    {
        defTypes.Add<MaterialDef>(PackMaterials.DefType, SampleLookJson.Default);
        defTypes.Add<InputBindingDef>(InputBindings.DefType, BindingMetadata.Default);
        defTypes.Add<SoundDef>(PackSounds.DefType, SoundJson.Default);
        defTypes.Add<MusicDef>(PackMusic.DefType, SoundJson.Default);
        defTypes.Add<BusDef>(Buses.DefType, SoundJson.Default);
    }
}
