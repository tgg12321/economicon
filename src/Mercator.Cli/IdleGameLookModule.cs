// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Content;
using Mercator.Core;
using Mercator.Render;
using Mercator.Sim;

namespace Mercator.Cli;

/// <summary>
/// The module the material def type reaches the idle game's drawn scene through, which is what the game's
/// look pack is read against when <c>idle:game-frame</c> draws it (<see cref="IdleGameFrameLoad"/>). The def
/// type lives outside the simulation, which no simulation module may reference, so whoever draws a scene
/// registers it, as <see cref="FrameLoadModule"/> does for the sample scene's packs
/// (work/m4-sample/questions.md, A2). The bindings of the game's keys pack come with the engine's own
/// presentation def types beside this one (<see cref="PresentationDefsModule"/>), so this module brings the
/// one def type those do not. It registers nothing with the world: the look is drawn, not simulated.
/// </summary>
internal sealed class IdleGameLookModule : IModule
{
    public NamespacedId Id { get; } = new("benchpack:idle-game-look");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
    }

    public void RegisterDefTypes(DefTypeRegistry defTypes)
    {
        ArgumentNullException.ThrowIfNull(defTypes);
        defTypes.Add<MaterialDef>(PackMaterials.DefType, IdleGameLookDefs.Default);
    }
}
