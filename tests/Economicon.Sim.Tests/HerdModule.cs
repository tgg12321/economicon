// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module of three entity components and the three archetypes built from them, each wider than the last:
/// the smallest pack whose entities live in more than one table. It keeps what it was handed for the world
/// built last, so a test reads and writes that world's entities through the calls a mod uses.
/// </summary>
internal sealed class HerdModule : IModule
{
    internal static readonly NamespacedId PlaceId = new("a:place");
    internal static readonly NamespacedId AgeId = new("a:age");
    internal static readonly NamespacedId LoadId = new("a:load");

    public NamespacedId Id { get; } = new("a:herd");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    internal Component<Place> Place { get; private set; } = null!;

    internal Component<long> Age { get; private set; } = null!;

    internal Component<Load> Load { get; private set; } = null!;

    /// <summary>Entities with a place alone.</summary>
    internal Archetype Stones { get; private set; } = null!;

    /// <summary>Entities with a place and an age.</summary>
    internal Archetype Trees { get; private set; } = null!;

    /// <summary>Entities with a place, an age and a load.</summary>
    internal Archetype Mules { get; private set; } = null!;

    /// <summary>Every entity with a place: all three archetypes.</summary>
    internal EntityQuery Placed { get; private set; } = null!;

    /// <summary>Every entity with a place and an age: trees and mules.</summary>
    internal EntityQuery Aged { get; private set; } = null!;

    public void Register(ModuleBuilder builder)
    {
        Place = builder.AddComponent<Place>(PlaceId);
        Age = builder.AddComponent<long>(AgeId);
        Load = builder.AddComponent<Load>(LoadId);
        Stones = builder.AddArchetype(Place);
        Trees = builder.AddArchetype(Place, Age);
        Mules = builder.AddArchetype(Place, Age, Load);
        Placed = builder.AddQuery(Place);
        Aged = builder.AddQuery(Age, Place);
    }
}
