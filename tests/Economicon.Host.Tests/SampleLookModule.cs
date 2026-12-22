// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Render;
using Economicon.Sim;

namespace Economicon.Host.Tests;

/// <summary>
/// Says what fields a material def has, so the pack that holds the sample scene's look can be read here.
/// The def type lives in the render assembly, which no simulation module may reference, so whoever draws a
/// scene registers it: the program does it for itself and this does it for the tests (questions.md, A1).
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
