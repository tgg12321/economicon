// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli.Tests;

/// <summary>
/// A module that brings one whole-number rule value, the store its rows live in, the def type a pack writes
/// effects on it in, and the system that applies those effects every tick: enough of a game's own module for
/// a run to meet a rule that fails while the world keeps ticking.
/// </summary>
internal sealed class SpoilageModule : IModule
{
    /// <summary>The value the pack's effects write, bound to the store's only column.</summary>
    internal const string Stock = "spoilage.stock";

    /// <summary>The def type the pack writes its effects on, which this module registers.</summary>
    internal const string StockingType = "spoilage:stocking";

    /// <summary>The system that applies those effects, as a failure of one of them names it.</summary>
    internal const string SystemId = "spoilage:spoiling";

    /// <summary>The rows of the store: a few, so the report counts more rows than ticks.</summary>
    internal const int Rows = 3;

    private static readonly NamespacedId StoreId = new("spoilage:crates");

    public NamespacedId Id { get; } = new("spoilage:base");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void RegisterDefTypes(DefTypeRegistry defTypes) =>
        defTypes.Add<SpoilageDef>(new NamespacedId(StockingType), SpoilageDefs.Default);

    public void RegisterRuleValues(RuleValueRegistry values) =>
        values.Add(new RuleValue(Stock, RuleValueType.Whole) { Readable = true, Writable = true });

    public void Register(ModuleBuilder builder)
    {
        var crates = builder.AddTableStore(StoreId, Rows, typeof(long));
        builder.BindRuleValue(Stock, crates, column: 0);
        if (!builder.Rules.Compiled.Values.TryNumberOf(Stock, out var stock))
        {
            throw new InvalidOperationException($"The load registered no rule value called '{Stock}'.");
        }

        var spoiling = new SpoilageSystem(
            builder.Rules, builder.Rules.Compiled.EffectsOn(Stock), stock, crates.RowCount);
        builder.AddSystem(new SystemDeclaration(new NamespacedId(SystemId), SystemPhase.Update, spoiling)
        {
            Reads = [StoreId],
            Writes = [StoreId],
        });
    }
}
