// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Sim;

namespace IdleGame.Run;

/// <summary>
/// Says what fields an input binding def has, so the pack that holds the keys the game answers can be read.
/// The def type lives in the platform library, which no simulation module may reference, so the program that
/// draws the game registers it, exactly as it registers the material def type of the workshops' look
/// (work/m4-sample/questions.md, A2). The module registers nothing with the world: a key press becomes one
/// of the game's own commands through the host's map, not through a system of its own.
/// </summary>
internal sealed class IdleKeysModule : IModule
{
    /// <inheritdoc />
    public NamespacedId Id { get; } = new("idle.keys:keys");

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
        defTypes.Add<InputBindingDef>(InputBindings.DefType, IdleKeysJson.Default);
    }
}
