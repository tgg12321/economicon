// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Session.Tests;

/// <summary>
/// A module whose system writes a table store and an entity component every tick, and writes one of them
/// twice as much at a tick the test names: how a peer-check test makes one peer's world differ from the
/// others in one store at one tick. The drift happens inside a system because a world checks store access,
/// so nothing outside a tick may write a store (<c>WorldBuilder.ChecksStoreAccess</c>).
/// </summary>
internal sealed class DriftModule : IModule
{
    /// <summary>A tick no run reaches: the module drifts nothing.</summary>
    internal const long Never = -1;

    /// <summary>The one column of the stock store, and its one row.</summary>
    internal const int Column = 0;

    internal const int Rows = 1;

    internal static readonly NamespacedId StockId = new("play:stock");
    internal static readonly NamespacedId TonsId = new("play:tons");
    internal static readonly NamespacedId HaulingId = new("play:hauling");

    private readonly long _stockDriftsAt;
    private readonly long _tonsDriftsAt;

    /// <summary>
    /// The module as every peer but one runs it. <paramref name="stockDriftsAt"/> and
    /// <paramref name="tonsDriftsAt"/> are the tick the one peer that differs writes that store twice as
    /// much at; a tick of <see cref="Never"/> drifts nothing.
    /// </summary>
    internal DriftModule(long stockDriftsAt = Never, long tonsDriftsAt = Never)
    {
        _stockDriftsAt = stockDriftsAt;
        _tonsDriftsAt = tonsDriftsAt;
    }

    public NamespacedId Id { get; } = new("play:drift");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        var stock = builder.AddTableStore(StockId, Rows, typeof(long));
        var tons = builder.AddComponent<long>(TonsId);
        var cart = builder.AddArchetype(tons);
        var carts = builder.AddQuery(tons);
        builder.AddSystem(new SystemDeclaration(
            HaulingId,
            SystemPhase.Update,
            new HaulingSystem(stock, tons, cart, carts, _stockDriftsAt, _tonsDriftsAt))
        {
            Writes = [StockId, TonsId],
        });
    }
}
