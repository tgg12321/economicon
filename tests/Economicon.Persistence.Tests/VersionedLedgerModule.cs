// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A module of one table store whose version the test chooses, with the step that brings a store saved at
/// version 1 up to it: a world of this module stands for the same module in a later build, so a save written
/// by one is loaded by the other in one test.
/// </summary>
internal sealed class VersionedLedgerModule : IModule
{
    /// <summary>The rows of the ledger, and its one column of whole numbers.</summary>
    internal const int Rows = 4;

    internal const int Column = 0;

    internal static readonly NamespacedId LedgerId = new("a:ledger");

    private readonly int _version;
    private readonly StoreMigration? _broughtUpFromVersion1;

    /// <summary>
    /// The module at <paramref name="version"/>, bringing a store saved at version 1 up through
    /// <paramref name="broughtUpFromVersion1"/> where one is given.
    /// </summary>
    internal VersionedLedgerModule(int version = 1, StoreMigration? broughtUpFromVersion1 = null)
    {
        _version = version;
        _broughtUpFromVersion1 = broughtUpFromVersion1;
    }

    public NamespacedId Id { get; } = new("a:trade");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>The ledger, for the world built last.</summary>
    internal TableStore Ledger { get; private set; } = null!;

    public void Register(ModuleBuilder builder)
    {
        Ledger = builder.AddTableStore(LedgerId, Rows, typeof(long));
        builder.VersionStore(Ledger, _version);
        if (_broughtUpFromVersion1 is not null)
        {
            builder.MigrateStore(Ledger, fromVersion: 1, _broughtUpFromVersion1);
        }
    }
}
