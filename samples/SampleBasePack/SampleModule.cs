// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace SampleBasePack;

/// <summary>
/// The sample base pack's module: how the first content pack declares its def types, registers the values its
/// rules may read and write, and hands a world the store and the system that run those rules, through the
/// same calls a mod's module uses (design section 4.6).
/// </summary>
public sealed class SampleModule : IModule
{
    /// <summary>The fixed-point value a rule may read and a modifier may change: each thing's own rate.</summary>
    public const string Rate = "sample.rate";

    /// <summary>The whole number a rule may read and an effect may write: each thing's own stock.</summary>
    public const string Stock = "sample.stock";

    /// <summary>The column <see cref="Rate"/> is bound to, filled from each thing's def when the world is built.</summary>
    public const int RateColumn = 0;

    /// <summary>The column <see cref="Stock"/> is bound to, which the load's effects then write every tick.</summary>
    public const int StockColumn = 1;

    /// <summary>The column each thing's own formula writes its result into; a thing with no formula keeps zero.</summary>
    public const int OutputColumn = 2;

    /// <summary>The column holding the rate with every modifier the load carries combined into it.</summary>
    public const int AdjustedColumn = 3;

    /// <summary>
    /// The column holding the def each thing needs, as this run numbers that def. A reference is the one
    /// kind of state whose meaning is a run's own, so a save of this store is what a load has to put on the
    /// numbering of the content it was handed (design section 6).
    /// </summary>
    public const int NeedsColumn = 4;

    /// <summary>The store those five columns are in, one row a thing the pack brings.</summary>
    public static readonly NamespacedId Things = new("sample:things");

    /// <summary>The system that runs the load's rules over that store, once a tick.</summary>
    public static readonly NamespacedId Rating = new("sample:rating");

    // The field a thing's own formula is written on, as its def file writes it and the load keys it.
    private const string OutputField = "output";

    // A thing no pack of the load left has no def to read, and its row keeps the zeros the store was made
    // with: a world built from no content at all still holds the store, so nothing here needs content.
    private const int NoSlot = -1;

    /// <inheritdoc />
    public NamespacedId Id { get; } = new("sample:base");

    /// <inheritdoc />
    public ModuleVersion Version => new(1, 0, 0);

    /// <inheritdoc />
    public IReadOnlyList<NamespacedId> DependsOn => [];

    // The rows, in the order a reader of the store counts them, named by the defs the pack's own files write.
    private static IReadOnlyList<NamespacedId> Rows => [BasePack.FirstThing, BasePack.SecondThing];

    /// <summary>
    /// Adds the store the pack's rules work on, binds the two values to the columns that hold them, and adds
    /// the system that evaluates each thing's own formula and the whole load's modifiers and effects.
    /// </summary>
    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var things = builder.AddTableStore(
            Things, Rows.Count, typeof(Fixed64), typeof(long), typeof(Fixed64), typeof(Fixed64),
            typeof(ContentRef));
        FillTheRows(builder.Defs, things);
        builder.BindRuleValue(Rate, things, RateColumn);
        builder.BindRuleValue(Stock, things, StockColumn);
        builder.AddSystem(
            new SystemDeclaration(Rating, SystemPhase.Update, new SampleRating(builder.Rules, things, FormulasOf(builder.Rules)))
            {
                Reads = [Things],
                Writes = [Things],
            });
    }

    /// <inheritdoc />
    public void RegisterDefTypes(DefTypeRegistry defTypes) => BasePack.Register(defTypes);

    /// <inheritdoc />
    public void RegisterRuleValues(RuleValueRegistry values)
    {
        ArgumentNullException.ThrowIfNull(values);
        values.Add(new RuleValue(Rate, RuleValueType.Fixed64)
        {
            Readable = true,
            AcceptsAdd = true,
            AcceptsMultiply = true,
        });
        values.Add(new RuleValue(Stock, RuleValueType.Whole) { Readable = true, Writable = true });
    }

    // What the defs say each thing starts the tick with: the rate its rules read, and the stock its effects
    // write over. Read once, while the world is built, so no tick asks the database anything.
    private static void FillTheRows(DefDatabase defs, TableStore things)
    {
        var rates = things.Write<Fixed64>(RateColumn);
        var stocks = things.Write<long>(StockColumn);
        var needs = things.Write<ContentRef>(NeedsColumn);
        for (var row = 0; row < Rows.Count; row++)
        {
            if (SlotOf(defs, Rows[row]) is var slot and not NoSlot)
            {
                var thing = defs.Get<ThingDef>(slot);
                rates[row] = thing.Rate;
                stocks[row] = thing.Count;
                needs[row] = thing.Needs;
            }
        }
    }

    // Each thing's own formula, in row order, asked for once: a thing whose def writes none, or that the
    // load does not hold, has no rule and its row of the output column is left as it was.
    private static CompiledRule?[] FormulasOf(WorldRules rules)
    {
        var formulas = new CompiledRule?[Rows.Count];
        for (var row = 0; row < Rows.Count; row++)
        {
            formulas[row] = rules.Compiled.TryFind(Rows[row], OutputField, out var formula)
                ? formula
                : null;
        }

        return formulas;
    }

    private static int SlotOf(DefDatabase defs, NamespacedId thing) =>
        defs.TryGetSlot(thing, out var slot) ? slot : NoSlot;
}
