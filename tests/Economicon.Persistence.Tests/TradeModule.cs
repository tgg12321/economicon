// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A module with one of every kind of state a world holds: a plain table store, a grid-shaped one, an entity
/// component with an archetype, a tunable, and a command type whose action writes the ledger. A world of it
/// therefore has every store kind a snapshot must keep, the world's own store of its entity IDs and the
/// engine's tunables store among them.
/// </summary>
internal sealed class TradeModule : IModule
{
    /// <summary>The column of whole numbers every table of the module has.</summary>
    internal const int Column = 0;

    /// <summary>The rows of the ledger, and the cells across and down of the grid-shaped heights.</summary>
    internal const int LedgerRows = 4;

    internal const int GridSide = 2;

    internal static readonly NamespacedId LedgerId = new("a:ledger");
    internal static readonly NamespacedId HeightsId = new("a:heights");
    internal static readonly NamespacedId TonsId = new("a:tons");
    internal static readonly NamespacedId RateId = new("a:rate");
    internal static readonly NamespacedId PostId = new("a:post");
    internal static readonly NamespacedId TradingId = new("a:trading");

    /// <summary>How many carts the module's system spawns, one in each of the first ticks.</summary>
    private const int Carts = 3;

    private readonly int _ledgerRows;
    private readonly Type _ledgerRate;
    private readonly bool _leavesTheLedgerToCommands;

    /// <summary>
    /// The module as a world of it is normally built. <paramref name="ledgerRows"/> and
    /// <paramref name="ledgerRate"/> are the ledger's shape, which a restore test varies to build a world
    /// whose store of that ID has another size or another byte form.
    /// <paramref name="leavesTheLedgerToCommands"/> keeps the module's system off the ledger, so what a
    /// command posted is still there at the end of the tick and so in the tick's state hash: how a replay
    /// test sees a changed command.
    /// </summary>
    internal TradeModule(
        int ledgerRows = LedgerRows, Type? ledgerRate = null, bool leavesTheLedgerToCommands = false)
    {
        _ledgerRows = ledgerRows;
        _ledgerRate = ledgerRate ?? typeof(Fixed64);
        _leavesTheLedgerToCommands = leavesTheLedgerToCommands;
    }

    public NamespacedId Id { get; } = new("a:trade");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>The plain table store, for the world built last.</summary>
    internal TableStore Ledger { get; private set; } = null!;

    /// <summary>The grid-shaped table store, for the world built last.</summary>
    internal TableStore Heights { get; private set; } = null!;

    /// <summary>The entity component, for the world built last.</summary>
    internal Component<long> Tons { get; private set; } = null!;

    /// <summary>What a cart is made of, for the world built last.</summary>
    internal Archetype Cart { get; private set; } = null!;

    /// <summary>
    /// The world's own query of no components, which visits every entity of every table whatever it is made
    /// of: how a test counts the rows the world holds against the entities its allocator says are alive.
    /// </summary>
    internal EntityQuery Everything { get; private set; } = null!;

    /// <summary>The module's tunable, for the world built last.</summary>
    internal Tunable<long> Rate { get; private set; } = null!;

    public void Register(ModuleBuilder builder)
    {
        Ledger = builder.AddTableStore(LedgerId, _ledgerRows, typeof(long), _ledgerRate);
        Heights = builder.AddTableStore(HeightsId, GridSide * GridSide, new GridShape(GridSide, GridSide), typeof(long));
        Tons = builder.AddComponent<long>(TonsId);
        Cart = builder.AddArchetype(Tons);
        Everything = builder.AddQuery();
        Rate = builder.AddTunable<long>(RateId, minimum: 0, maximum: 100, @default: 5);

        var posting = builder.AddAction(
            new ActionDeclaration<Posting>(PostId, new PostingAction(Ledger)) { Writes = [LedgerId] });
        builder.AddCommandType(PostId, posting, Posting.Read);

        var ledger = _leavesTheLedgerToCommands ? null : Ledger;
        var heights = Heights;
        var tons = Tons;
        var cart = Cart;
        builder.AddSystem(new SystemDeclaration(
            TradingId,
            SystemPhase.Update,
            new TradingSystem(ledger, heights, tons, cart, Carts))
        {
            Writes = ledger is null ? [HeightsId, TonsId] : [LedgerId, HeightsId, TonsId],
        });
    }
}
