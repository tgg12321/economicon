// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module that registers the table stores a test names, one column of whole numbers each, and the systems
/// the test builds over them: what a test of declared reads and writes needs, with each system's declaration
/// and what it really touches side by side in the test.
/// </summary>
internal sealed class StoresModule : IModule
{
    internal const int Rows = 4;

    /// <summary>The one column every store of the module has.</summary>
    internal const int Column = 0;

    private readonly string[] _stores;
    private readonly Func<TableStore[], SystemDeclaration[]> _systems;
    private readonly (string Store, int Ticks)[] _hashesEvery;

    /// <summary>A module of the stores and systems named.</summary>
    /// <param name="id">The module's ID.</param>
    /// <param name="stores">The IDs of the stores to register.</param>
    /// <param name="systems">The systems to add, given the stores made, in the order they were named.</param>
    /// <param name="hashesEvery">The stores to register a hash interval of their own for, and that interval.</param>
    internal StoresModule(
        string id,
        string[] stores,
        Func<TableStore[], SystemDeclaration[]> systems,
        (string Store, int Ticks)[]? hashesEvery = null)
    {
        Id = new NamespacedId(id);
        _stores = stores;
        _systems = systems;
        _hashesEvery = hashesEvery ?? [];
    }

    public NamespacedId Id { get; }

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>The stores made for the world built last, in the order they were named.</summary>
    internal TableStore[] Stores { get; private set; } = [];

    public void Register(ModuleBuilder builder)
    {
        var made = new TableStore[_stores.Length];
        for (var i = 0; i < made.Length; i++)
        {
            made[i] = builder.AddTableStore(new NamespacedId(_stores[i]), Rows, typeof(long));
        }

        Stores = made;
        foreach (var (store, ticks) in _hashesEvery)
        {
            builder.HashEvery(made[Array.IndexOf(_stores, store)], ticks);
        }

        foreach (var system in _systems(made))
        {
            builder.AddSystem(system);
        }
    }

    /// <summary>A system of the Update phase that does <paramref name="run"/> and declares what is named.</summary>
    internal static SystemDeclaration System(
        string id, Action<long> run, string[]? reads = null, string[]? writes = null, string[]? after = null) =>
        new(new NamespacedId(id), SystemPhase.Update, new ActingSystem(run))
        {
            Reads = Ids(reads),
            Writes = Ids(writes),
            After = Ids(after),
        };

    private static NamespacedId[] Ids(string[]? ids) =>
        ids is null ? [] : Array.ConvertAll(ids, static id => new NamespacedId(id));
}
