// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli.Tests;

/// <summary>
/// A module that brings two whole-number rule values, the store their rows live in, the def type a pack
/// writes effects on them in, and the system that applies those effects every tick: enough of a game's own
/// module for a run to meet a rule that fails while the world keeps ticking.
/// </summary>
/// <param name="rowCount">
/// How many rows the store holds, a few by default and more for a run that must meet more distinct failures
/// than the world has room to hold.
/// </param>
internal sealed class SpoilageModule(int rowCount = SpoilageModule.Rows) : IModule
{
    /// <summary>The value the pack's effects write, bound to the store's first column.</summary>
    internal const string Stock = "spoilage.stock";

    /// <summary>
    /// The number of a row, read but never written: an effect that divides by it fails on one row alone, so
    /// a pack can make as many distinct failures as the store has rows.
    /// </summary>
    internal const string Row = "spoilage.row";

    /// <summary>The def type the pack writes its effects on, which this module registers.</summary>
    internal const string StockingType = "spoilage:stocking";

    /// <summary>The system that applies those effects, as a failure of one of them names it.</summary>
    internal const string SystemId = "spoilage:spoiling";

    /// <summary>The rows of the store: a few, so the report counts more rows than ticks.</summary>
    internal const int Rows = 3;

    private const int RowColumn = 1;

    private static readonly NamespacedId StoreId = new("spoilage:crates");

    public NamespacedId Id { get; } = new("spoilage:base");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void RegisterDefTypes(DefTypeRegistry defTypes) =>
        defTypes.Add<SpoilageDef>(new NamespacedId(StockingType), SpoilageDefs.Default);

    public void RegisterRuleValues(RuleValueRegistry values)
    {
        ArgumentNullException.ThrowIfNull(values);
        values.Add(new RuleValue(Stock, RuleValueType.Whole) { Readable = true, Writable = true });
        values.Add(new RuleValue(Row, RuleValueType.Whole) { Readable = true, Writable = false });
    }

    public void Register(ModuleBuilder builder)
    {
        var crates = builder.AddTableStore(StoreId, rowCount, typeof(long), typeof(long));
        builder.BindRuleValue(Stock, crates, column: 0);
        builder.BindRuleValue(Row, crates, column: RowColumn);
        NumberTheRows(crates);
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

    private static void NumberTheRows(TableStore crates)
    {
        var numbers = crates.Write<long>(RowColumn);
        for (var row = 0; row < numbers.Length; row++)
        {
            numbers[row] = row;
        }
    }
}
