// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module that brings a <see cref="TallyPart"/> with it and registers systems that tally themselves through
/// it: a pack adding a kind of part the engine knows nothing about, and systems that reach it.
/// </summary>
internal sealed class TallyModule : IModule
{
    private readonly TallyPart _part;
    private readonly SystemPhase _phase;
    private readonly string[] _systems;

    internal TallyModule(string id, TallyPart part, SystemPhase phase, params string[] systems)
    {
        Id = new NamespacedId(id);
        _part = part;
        _phase = phase;
        _systems = systems;
    }

    public NamespacedId Id { get; }

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        builder.AddPart(_part);
        foreach (var system in _systems)
        {
            var id = new NamespacedId(system);
            builder.AddSystem(new SystemDeclaration(id, _phase, new TallyingSystem(_part, _part.Declare(id))));
        }
    }

    /// <summary>A system that counts its own runs in the slot the part made for it.</summary>
    private sealed class TallyingSystem(TallyPart part, int slot) : ISystem
    {
        public void Run(in SystemContext context) => part.Tally(slot);
    }
}
