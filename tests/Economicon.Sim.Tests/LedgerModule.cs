// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module that brings one table store of its own and a system that writes it every tick: the smallest pack
/// with world state. It registers the store through
/// <see cref="ModuleBuilder.AddTableStore(NamespacedId, int, ReadOnlySpan{Type})"/>, the call a mod
/// uses, and keeps every store it was handed back, one per world it registered in. Handed a
/// <see cref="LedgerRuleAccess"/>, it brings a rule about the ledger as well.
/// </summary>
internal sealed class LedgerModule : IModule
{
    /// <summary>The column the module's system writes the tick's number into, row by row.</summary>
    internal const int TickColumn = 0;

    private readonly NamespacedId _store;
    private readonly int _rows;
    private readonly Type[] _columnTypes;
    private readonly LedgerRuleAccess? _ruleAccess;
    private readonly List<TableStore> _made = [];

    internal LedgerModule(
        string id, string store, int rows = 4, Type[]? columnTypes = null, LedgerRuleAccess? ruleAccess = null)
    {
        Id = new NamespacedId(id);
        _store = new NamespacedId(store);
        _rows = rows;
        _columnTypes = columnTypes ?? [typeof(long), typeof(Fixed64)];
        _ruleAccess = ruleAccess;
    }

    public NamespacedId Id { get; }

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>The stores the module was handed back, one per world it registered in, in that order.</summary>
    internal IReadOnlyList<TableStore> Made => _made;

    /// <summary>The rule the module registered, when it was asked for one; none until it has registered.</summary>
    internal LedgerRule? Rule { get; private set; }

    /// <summary>The ID the module's rule is registered under.</summary>
    internal NamespacedId RuleId => new(Id + "-rule");

    public void Register(ModuleBuilder builder)
    {
        var ledger = builder.AddTableStore(_store, _rows, _columnTypes);
        _made.Add(ledger);

        // Named after the module, so two ledger modules in one world never share a system ID.
        var posting = new NamespacedId(Id + "-posting");
        builder.AddSystem(new SystemDeclaration(posting, SystemPhase.Update, new LedgerSystem(ledger))
        {
            Writes = [_store],
        });

        if (_ruleAccess is { } access)
        {
            AddTheRule(builder, ledger, access);
        }
    }

    private void AddTheRule(ModuleBuilder builder, TableStore ledger, LedgerRuleAccess access)
    {
        Rule = new LedgerRule(ledger, writes: access == LedgerRuleAccess.WritesIt);
        builder.AddInvariant(new InvariantDeclaration(RuleId, Rule)
        {
            Reads = access == LedgerRuleAccess.ReadsWithoutDeclaringIt ? [] : [_store],
        });
    }
}
