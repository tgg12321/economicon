// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module whose one system sets an entity on the world's log and never takes it back, so a test can show
/// that the world, not the system, is what keeps an entity off the lines written after it. The system's ID
/// says where in a tick it runs.
/// </summary>
internal sealed class LeakingEntityModule(string system) : IModule
{
    public NamespacedId Id { get; } = new("a:leaking-entity");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        var log = builder.Log;
        builder.AddSystem(
            new SystemDeclaration(new NamespacedId(system), SystemPhase.Update, new DroppingSystem(log)));
    }

    private sealed class DroppingSystem(JsonLinesLog log) : ISystem
    {
        public void Run(in SystemContext context) => log.Entity = EntityId.Parse("9#1");
    }
}
