// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module that adds the systems it was handed, so a test can give <see cref="WorldBuilder"/> a schedule to
/// sort. It can add them in reverse, which is how a test shows the run order does not depend on the order a
/// module registered its systems in.
/// </summary>
internal sealed class SystemsModule : IModule
{
    private readonly IReadOnlyList<SystemDeclaration> _systems;
    private readonly bool _inReverse;

    internal SystemsModule(string id, IReadOnlyList<SystemDeclaration> systems, bool inReverse = false)
    {
        Id = new NamespacedId(id);
        _systems = systems;
        _inReverse = inReverse;
    }

    public NamespacedId Id { get; }

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        for (var i = 0; i < _systems.Count; i++)
        {
            builder.AddSystem(_systems[_inReverse ? _systems.Count - 1 - i : i]);
        }
    }
}
