// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli.Tests;

/// <summary>
/// The game's own pack with no mod loaded beside it: one tunable of its own and no store, so a world of
/// it holds the two stores the engine brings and nothing a mod registered. It is the unmodded game a
/// save made with the mod on is loaded into.
/// </summary>
internal sealed class GamePackModule : IModule
{
    public NamespacedId Id { get; } = new("game:pack");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder) =>
        builder.AddTunable(new NamespacedId("game:shelves"), minimum: 1L, maximum: 9L, @default: 4L);
}
