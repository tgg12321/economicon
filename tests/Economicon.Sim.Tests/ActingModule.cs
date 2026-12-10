// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module with two table stores, one action over them and a command type that runs it: what a test of an
/// action's declared stores needs, with the action's declaration and what it really touches side by side in
/// the test. It registers them through the calls a mod uses.
/// </summary>
internal sealed class ActingModule(
    Func<TableStore, TableStore, IAction<Posting>> action,
    string[]? reads = null,
    string[]? writes = null) : IModule
{
    /// <summary>The ID of the module's action, and of the command type that runs it.</summary>
    internal const string Act = "b:act";

    /// <summary>The ID of a second action, which declares both stores and does nothing.</summary>
    internal const string Also = "b:also";

    /// <summary>The store the action declares to write unless the test says otherwise.</summary>
    internal const string Ledger = "b:ledger";

    /// <summary>A second store, which the action declares nothing about unless the test says so.</summary>
    internal const string Vault = "b:vault";

    internal const int Rows = 4;

    /// <summary>The one column each of the module's stores has.</summary>
    internal const int Column = 0;

    public NamespacedId Id => new("b:acting");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>The action made for the world built last, for a test that runs it itself.</summary>
    internal WorldAction<Posting>? Made { get; private set; }

    public void Register(ModuleBuilder builder)
    {
        var ledger = builder.AddTableStore(new NamespacedId(Ledger), Rows, typeof(long));
        var vault = builder.AddTableStore(new NamespacedId(Vault), Rows, typeof(long));
        var made = builder.AddAction(
            new ActionDeclaration<Posting>(new NamespacedId(Act), action(ledger, vault))
            {
                Reads = Ids(reads),
                Writes = Ids(writes ?? [Ledger]),
            });

        Made = made;
        builder.AddCommandType(new NamespacedId(Act), made, Posting.TryRead);

        // A second action, which no command type runs: what it declared is part of what the engine's command
        // step declares, so a test of the first action's declarations sees whether the action is held to its
        // own or to everything the step it runs in may touch.
        builder.AddAction(new ActionDeclaration<Posting>(new NamespacedId(Also), new TouchingAction())
        {
            Reads = Ids([Ledger, Vault]),
            Writes = Ids([Ledger, Vault]),
        });
    }

    private static NamespacedId[] Ids(string[]? ids) =>
        ids is null ? [] : Array.ConvertAll(ids, static id => new NamespacedId(id));
}
