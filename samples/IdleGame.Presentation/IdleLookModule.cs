// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Render;
using Economicon.Sim;

namespace IdleGame.Presentation;

/// <summary>
/// Says what fields a material def has, so the pack that holds the look of the game's workshops can be read.
/// The def type lives outside the simulation, which no simulation module may reference, so whoever draws the
/// game registers it (work/m4-sample/questions.md, A2). The module registers nothing with the world: the look
/// is drawn, not simulated.
/// </summary>
public sealed class IdleLookModule : IModule
{
    /// <inheritdoc />
    public NamespacedId Id { get; } = new("idle.look:look");

    /// <inheritdoc />
    public ModuleVersion Version => new(1, 0, 0);

    /// <inheritdoc />
    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <inheritdoc />
    public void Register(ModuleBuilder builder)
    {
    }

    /// <inheritdoc />
    public void RegisterDefTypes(DefTypeRegistry defTypes)
    {
        ArgumentNullException.ThrowIfNull(defTypes);
        defTypes.Add<MaterialDef>(PackMaterials.DefType, IdleLookJson.Default);
    }
}
