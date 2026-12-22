// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;
using Economicon.Sim;

namespace SampleScene.Run;

/// <summary>
/// Says what fields a material def and an input binding def have, so the packs that hold the scene's look
/// and its bindings can be read. Both def types live outside the simulation, which no simulation module may
/// reference, so whoever draws a scene registers them (work/m4-sample/questions.md, A1 and A5). The module
/// registers nothing with the world: the look is drawn, not simulated.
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
        defTypes.Add<InputBindingDef>(InputBindings.DefType, SampleLookJson.Default);
    }
}
