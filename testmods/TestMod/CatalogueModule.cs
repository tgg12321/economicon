// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;
using SampleBasePack;

namespace TestMod;

/// <summary>
/// The stand-in mod's content inside a world: a listing of the widgets the mod's own pack declares, holding
/// each widget's batch, what the base pack's thing it is made in counts, and how many batches are on order.
/// The widgets come from the mod's own def type, the thing from following that widget's reference into the
/// base pack's def type, and the number on order from a tunable the mod registers and its pack sets the
/// starting value of - all through the public API of Economicon.Core, Economicon.Sim and Economicon.Content,
/// which is all a mod has. Nothing in the engine names this class; whoever builds the world lists it.
/// </summary>
public sealed class CatalogueModule : IModule
{
    /// <summary>The mod's module ID, which a scenario file naming this module writes.</summary>
    public const string Named = "testmod:catalogue";

    /// <summary>The mod's table store: one row per widget the mod lists, in the order it lists them.</summary>
    public const string Listing = "testmod:listing";

    /// <summary>The column holding what the widget's own def says one batch of it is.</summary>
    public const int BatchColumn = 0;

    /// <summary>
    /// The column holding what the base pack's thing the widget is made in counts, which the mod reads by
    /// following the reference its own def writes.
    /// </summary>
    public const int MadeInCountColumn = 1;

    /// <summary>The column holding how many batches are on order, which is what the tunable is set to.</summary>
    public const int BatchesOrderedColumn = 2;

    /// <summary>The tunable the mod registers, which a pack of the mod's own sets the starting value of.</summary>
    public const string BatchesOrdered = "testmod:batches-ordered";

    /// <summary>
    /// How many batches are on order where no pack says: the number the mod's own code names, which a world
    /// built without the mod's pack starts at.
    /// </summary>
    public const long BatchesOrderedByDefault = 3;

    private const long FewestBatchesOrdered = 1;
    private const long MostBatchesOrdered = 99;

    /// <summary>The ID of the system that fills the listing.</summary>
    public static NamespacedId System { get; } = new("testmod:cataloguing");

    public NamespacedId Id { get; } = new(Named);

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var listing = builder.AddTableStore(
            new NamespacedId(Listing), WidgetsListed().Length, typeof(long), typeof(long), typeof(long));
        var batchesOrdered = builder.AddTunable(
            new NamespacedId(BatchesOrdered),
            FewestBatchesOrdered,
            MostBatchesOrdered,
            BatchesOrderedByDefault);
        builder.AddSystem(
            new SystemDeclaration(
                System, SystemPhase.Update, new Cataloguing(listing, builder.Defs, batchesOrdered))
            {
                Reads = [new NamespacedId(Tunables.Store)],
                Writes = [new NamespacedId(Listing)],
            });
    }

    /// <summary>
    /// The widgets the listing holds a row for, in that order: a mod knows these IDs because they are its
    /// own content's. Read once while the world is built, never on a tick.
    /// </summary>
    private static NamespacedId[] WidgetsListed() => [WidgetPack.FirstWidget, WidgetPack.SecondWidget];

    private sealed class Cataloguing : ISystem
    {
        private readonly TableStore _listing;
        private readonly Tunable<long> _batchesOrdered;

        // What the mod read out of the defs while it registered, as a game's module resolves its own: a tick
        // writes these and asks the database for nothing.
        private readonly long[] _batches;
        private readonly long[] _madeInCounts;

        internal Cataloguing(TableStore listing, DefDatabase defs, Tunable<long> batchesOrdered)
        {
            _listing = listing;
            _batchesOrdered = batchesOrdered;
            var widgets = WidgetsListed();
            _batches = new long[widgets.Length];
            _madeInCounts = new long[widgets.Length];
            for (var row = 0; row < widgets.Length; row++)
            {
                // A world built without the mod's pack holds none of these defs, which leaves the row at the
                // zeroes a widget nobody declared is worth.
                if (!defs.TryGetSlot(widgets[row], out var slot))
                {
                    continue;
                }

                var widget = defs.Get<WidgetDef>(slot);
                _batches[row] = widget.Batch;
                _madeInCounts[row] = defs.Get<ThingDef>(widget.MadeIn).Count;
            }
        }

        public void Run(in SystemContext context)
        {
            var batches = _listing.Write<long>(BatchColumn);
            var counts = _listing.Write<long>(MadeInCountColumn);
            var ordered = _listing.Write<long>(BatchesOrderedColumn);
            for (var row = 0; row < batches.Length; row++)
            {
                batches[row] = _batches[row];
                counts[row] = _madeInCounts[row];
                ordered[row] = _batchesOrdered.Value;
            }
        }
    }
}
