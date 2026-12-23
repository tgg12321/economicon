// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace IdleGameCodeMod;

/// <summary>
/// What this mod adds to a world of the idle game. It registers after the game's own module, because what it
/// adds builds on the goods, workshops and coins that module brings.
/// </summary>
public sealed class SalvageModule : IModule
{
    /// <summary>The idle game's own module, which brings the world this mod adds to.</summary>
    public static NamespacedId TheGamesModule => new("idle:game");

    public NamespacedId Id { get; } = new("idle.code:salvage");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn { get; } = [TheGamesModule];

    public void Register(ModuleBuilder builder)
    {
    }
}
