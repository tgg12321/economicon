// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Render;
using Economicon.Sim;

namespace SampleScene.Run;

/// <summary>
/// Says what fields a material def has, so the pack that holds the scene's look can be read. The def type
/// lives in the renderer, which no simulation module may reference, so whoever draws a scene registers it
/// (work/m4-sample/questions.md, A1). It registers nothing with the world: the look is drawn, not simulated.
/// </summary>
internal sealed class SampleLookModule : IModule
{
    public NamespacedId Id => new("sample.scene:look");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
    }

    public void RegisterDefTypes(DefTypeRegistry defTypes) =>
        defTypes.Add<MaterialDef>(PackMaterials.DefType, SampleLookJson.Default);
}
