// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module that registers rule values, brings the table store their rows live in, binds each value to its
/// column, and adds the system that evaluates a def's rule over those rows: the whole path from a rule in a
/// pack to a number in world state, as a game's own module walks it.
/// </summary>
internal sealed class PricingModule : IModule
{
    /// <summary>The fixed-point value the rule multiplies, bound to the store's first column.</summary>
    internal const string Cost = "pricing.cost";

    /// <summary>The fixed-point value the rule adds, bound to the store's second column.</summary>
    internal const string Freight = "pricing.freight";

    /// <summary>A whole-number value, bound to the store's third column; no rule here names it.</summary>
    internal const string Stock = "pricing.stock";

    /// <summary>A value that is true or false, which no column of a table store can hold.</summary>
    internal const string Closed = "pricing.closed";

    internal const int CostColumn = 0;
    internal const int FreightColumn = 1;
    internal const int StockColumn = 2;

    /// <summary>The column the system writes each row's result into.</summary>
    internal const int PriceColumn = 3;

    /// <summary>The rows of the store: more than one batch of the evaluator's, so a run crosses a boundary.</summary>
    internal const int Rows = 300;

    /// <summary>One, as the raw bits of a <see cref="Fixed64"/>.</summary>
    internal const long RawOne = 1L << 32;

    /// <summary>The freight of every row: one and a half.</summary>
    internal const long FreightOfEveryRow = RawOne + (RawOne / 2);

    /// <summary>The system that applies the pack's effects, as a failure of one of them names it.</summary>
    internal const string StockingSystemId = "pricing:stocking";

    private static readonly NamespacedId StoreId = new("pricing:goods");
    private static readonly NamespacedId StockingId = new(StockingSystemId);

    private readonly PricingBinding _binding;
    private readonly PricingEffects _effects;
    private readonly string _rulesOn;
    private readonly bool _stopOnFailure;

    internal PricingModule(
        PricingBinding binding = PricingBinding.AsRegistered,
        PricingEffects effects = PricingEffects.NoneAtAll,
        string rulesOn = PricingPack.Priced,
        bool stopOnFailure = false)
    {
        _binding = binding;
        _effects = effects;
        _rulesOn = rulesOn;
        _stopOnFailure = stopOnFailure;
    }

    public NamespacedId Id { get; } = new("pricing:base");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>The store the module was handed, which holds the rule's values and its results.</summary>
    internal TableStore? Goods { get; private set; }

    /// <summary>The system the module added, which evaluates the rule every tick.</summary>
    internal PricingSystem? Pricing { get; private set; }

    /// <summary>The system that applies the pack's effects, when the module was asked for one.</summary>
    internal StockingSystem? Stocking { get; private set; }

    public void RegisterDefTypes(DefTypeRegistry defTypes) =>
        defTypes.Add<StockingDef>(new NamespacedId(PricingPack.StockingType), StockingDefs.Default);

    public void RegisterRuleValues(RuleValueRegistry values)
    {
        values.Add(new RuleValue(Cost, RuleValueType.Fixed64) { Readable = true, AcceptsMultiply = true });
        values.Add(new RuleValue(Freight, RuleValueType.Fixed64) { Readable = true, AcceptsAdd = true });
        values.Add(new RuleValue(Stock, RuleValueType.Whole) { Readable = true, Writable = true });
        values.Add(new RuleValue(Closed, RuleValueType.Bool) { Readable = true });
    }

    public void Register(ModuleBuilder builder)
    {
        var goods = builder.AddTableStore(
            StoreId, Rows, typeof(Fixed64), typeof(Fixed64), typeof(long), typeof(Fixed64));
        Goods = goods;
        FillTheRows(goods);
        Bind(builder, goods);

        if (!builder.Rules.Compiled.TryFind(new NamespacedId(_rulesOn), PricingPack.Field, out var rule))
        {
            throw new InvalidOperationException($"No rule is written on '{PricingPack.Field}' of '{_rulesOn}'.");
        }

        Pricing = new PricingSystem(builder.Rules, rule, goods);
        builder.AddSystem(new SystemDeclaration(new NamespacedId("pricing:pricing"), SystemPhase.Update, Pricing)
        {
            Reads = [StoreId],
            Writes = [StoreId],
        });

        if (_effects != PricingEffects.NoneAtAll)
        {
            AddTheStocking(builder, goods);
        }
    }

    /// <summary>What a row of this store costs: a quarter a row, which no two rows share.</summary>
    internal static long CostOfRow(int row) => row * (RawOne / 4);

    // While the module registers, which is the only time its store is its own: once the world is built, a
    // store is written by a system that declared the write and by nothing else.
    private static void FillTheRows(TableStore goods)
    {
        var cost = MemoryMarshal.Cast<Fixed64, long>(goods.Write<Fixed64>(CostColumn));
        var freight = MemoryMarshal.Cast<Fixed64, long>(goods.Write<Fixed64>(FreightColumn));
        for (var row = 0; row < cost.Length; row++)
        {
            cost[row] = CostOfRow(row);
            freight[row] = FreightOfEveryRow;
        }
    }

    // The system that applies the pack's effects on the stock, declaring the write only when asked to: the
    // store's own check is what refuses the other case, and nothing in the rules repeats that check.
    private void AddTheStocking(ModuleBuilder builder, TableStore goods)
    {
        if (!builder.Rules.Compiled.Values.TryNumberOf(Stock, out var stock))
        {
            throw new InvalidOperationException($"The load registered no rule value called '{Stock}'.");
        }

        Stocking = new StockingSystem(
            builder.Rules, builder.Rules.Compiled.EffectsOn(Stock), stock, goods.RowCount, _stopOnFailure);
        builder.AddSystem(new SystemDeclaration(StockingId, SystemPhase.Update, Stocking)
        {
            Reads = [StoreId],
            Writes = _effects == PricingEffects.WithoutDeclaringTheWrite ? [] : [StoreId],
        });
    }

    private void Bind(ModuleBuilder builder, TableStore goods)
    {
        switch (_binding)
        {
            case PricingBinding.NothingAtAll:
                return;
            case PricingBinding.ANameNoModuleRegistered:
                builder.BindRuleValue("pricing.carriage", goods, CostColumn);
                return;
            case PricingBinding.AColumnOfAnotherType:
                builder.BindRuleValue(Cost, goods, StockColumn);
                return;
            case PricingBinding.ATrueOrFalseValue:
                builder.BindRuleValue(Closed, goods, StockColumn);
                return;
            case PricingBinding.TheSameValueTwice:
                builder.BindRuleValue(Cost, goods, CostColumn);
                builder.BindRuleValue(Cost, goods, FreightColumn);
                return;
            default:
                builder.BindRuleValue(Cost, goods, CostColumn);
                builder.BindRuleValue(Freight, goods, FreightColumn);
                builder.BindRuleValue(Stock, goods, StockColumn);
                return;
        }
    }
}
