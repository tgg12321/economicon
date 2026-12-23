// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The module the material and input-binding def types reach a load through, which is what the sample's
/// packs are read against when <c>presentation:frame-load</c> draws them (<see cref="ModuleDefTypes.Of"/>).
/// Both def types live outside the simulation, which no simulation module may reference, so whoever draws a
/// scene registers them (work/m4-sample/questions.md, A1 and A5). The module registers nothing with the
/// world: the look is drawn, not simulated.
/// </summary>
internal sealed class FrameLoadModule : IModule
{
    public NamespacedId Id { get; } = new("benchpack:frame-load-look");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
    }

    public void RegisterDefTypes(DefTypeRegistry defTypes)
    {
        ArgumentNullException.ThrowIfNull(defTypes);
        defTypes.Add<MaterialDef>(PackMaterials.DefType, FrameLoadDefs.Default);
        defTypes.Add<InputBindingDef>(InputBindings.DefType, FrameLoadDefs.Default);
    }
}
