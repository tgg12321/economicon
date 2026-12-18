// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace TestMod;

/// <summary>
/// The stand-in mod's till: the module that registers a value rules may read and a value rules may write,
/// binds each to a column of a store of its own, and runs the effects the load writes on the written one over
/// every row. The price comes from the mod's own widget defs; what a rule makes of it is written in pack data
/// and not here, so a modder changes the takings without this code changing. All through the public API of
/// Economicon.Core, Economicon.Sim and Economicon.Content, which is all a mod has; nothing in the engine names
/// this class.
/// </summary>
public sealed class TillModule : IModule
{
    /// <summary>The mod's module ID, which a scenario file naming this module writes.</summary>
    public const string Named = "testmod:tills";

    /// <summary>The mod's store: one row per widget it prices, in the order it prices them.</summary>
    public const string Till = "testmod:till";

    /// <summary>The fixed-point value a rule may read: what the widget of this row is priced at.</summary>
    public const string Price = "testmod.price";

    /// <summary>The fixed-point value a rule may write: what this row takes, which no def of the mod holds.</summary>
    public const string Takings = "testmod.takings";

    /// <summary>The column <see cref="Price"/> is bound to, filled from the widget defs when the world is built.</summary>
    public const int PriceColumn = 0;

    /// <summary>The column <see cref="Takings"/> is bound to, which the load's effects write every tick.</summary>
    public const int TakingsColumn = 1;

    /// <summary>The ID of the system that applies those effects.</summary>
    public static NamespacedId System { get; } = new("testmod:tilling");

    public NamespacedId Id { get; } = new(Named);

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var till = builder.AddTableStore(
            new NamespacedId(Till), WidgetsPriced().Length, typeof(Fixed64), typeof(Fixed64));
        FillThePrices(builder.Defs, till);
        builder.BindRuleValue(Price, till, PriceColumn);
        builder.BindRuleValue(Takings, till, TakingsColumn);
        builder.AddSystem(
            new SystemDeclaration(System, SystemPhase.Update, new Tilling(builder.Rules, till))
            {
                Reads = [new NamespacedId(Till)],
                Writes = [new NamespacedId(Till)],
            });
    }

    /// <inheritdoc />
    public void RegisterRuleValues(RuleValueRegistry values)
    {
        ArgumentNullException.ThrowIfNull(values);
        values.Add(new RuleValue(Price, RuleValueType.Fixed64) { Readable = true });
        values.Add(new RuleValue(Takings, RuleValueType.Fixed64) { Writable = true });
    }

    /// <summary>
    /// The widgets the till holds a row for, in that order: a mod knows these IDs because they are its own
    /// content's. Read once while the world is built, never on a tick.
    /// </summary>
    private static NamespacedId[] WidgetsPriced() => [WidgetPack.FirstWidget, WidgetPack.SecondWidget];

    // What the defs price each widget at, read while the world is built. A world built without the mod's pack
    // holds none of these defs, which leaves the row at the zero a widget nobody declared is worth.
    private static void FillThePrices(DefDatabase defs, TableStore till)
    {
        var prices = till.Write<Fixed64>(PriceColumn);
        var widgets = WidgetsPriced();
        for (var row = 0; row < widgets.Length; row++)
        {
            if (defs.TryGetSlot(widgets[row], out var slot))
            {
                prices[row] = defs.Get<WidgetDef>(slot).Price;
            }
        }
    }

    private sealed class Tilling : ISystem
    {
        private readonly TableStore _till;
        private readonly ValueEffects _effects;
        private readonly RuleScratch _scratch;
        private readonly EffectFailure[] _failures;
        private readonly int _takings;

        // Held as a field, not asked for each tick: applying takes the values by reference, so the system must
        // own the one its world gave it.
        private WorldRules _values;

        internal Tilling(WorldRules values, TableStore till)
        {
            _values = values;
            _till = till;
            _effects = values.Compiled.EffectsOn(Takings);
            _scratch = new RuleScratch(_effects);
            _failures = new EffectFailure[till.RowCount];
            _takings = values.Compiled.Values.TryNumberOf(Takings, out var number)
                ? number
                : throw new InvalidOperationException(
                    $"The value '{Takings}' is not registered with this world's rules.");
        }

        // Every row of the store at once, since the store holds exactly the rows this mod prices: one span
        // of failures covers them, with no slice of it to take.
        public void Run(in SystemContext context)
        {
            var rows = _till.RowCount;
            _effects.Apply(
                ref _values,
                firstRow: 0,
                rows,
                _scratch,
                _values.Target(_takings, firstRow: 0, rows),
                _failures);
            _values.ReportAbandonedRows(in context, _effects, _failures);
        }
    }
}
