// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A module with one table store of its own and nothing else: what a restore test builds a world of beside
/// <see cref="TradeModule"/>, to restore a snapshot into a world with a store the snapshot has not, and the
/// other way round.
/// </summary>
internal sealed class ExtraStoreModule : IModule
{
    /// <summary>The ID of the module's one store, which sorts after every store of the trade module.</summary>
    internal static readonly NamespacedId StockId = new("b:stock");

    /// <summary>The module's own ID, which a recording names when a run was recorded beside it.</summary>
    internal static readonly NamespacedId ExtraId = new("b:extra");

    public NamespacedId Id => ExtraId;

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder) =>
        builder.AddTableStore(StockId, rowCount: 2, typeof(long));
}
