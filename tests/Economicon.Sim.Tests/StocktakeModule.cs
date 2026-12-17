// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using SampleBasePack;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module that takes stock of the content a world was handed: it is told which things to look for by their
/// <c>pack:name</c>, resolves each of them while it registers, and every tick writes what the database says
/// of each into that thing's row of its store - whether the database holds the def at all, its whole number,
/// its fixed-point number, and whether it carries the field a def file may leave out. What a pack over
/// another pack did to those defs is then state a world holds and a test reads back.
/// </summary>
internal sealed class StocktakeModule(IReadOnlyList<NamespacedId> things) : IModule
{
    /// <summary>What a row says of a thing the database holds, and of one it does not.</summary>
    internal const long Yes = 1;

    internal const long No = 0;

    /// <summary>The column saying whether the database holds the thing that row was asked about.</summary>
    internal const int PresentColumn = 0;

    /// <summary>The column holding that thing's whole number.</summary>
    internal const int CountColumn = 1;

    /// <summary>The column holding its fixed-point number, which a def may take from the def above it.</summary>
    internal const int RateColumn = 2;

    /// <summary>
    /// The column saying whether it carries the field a def file may leave out: a pack that brings a def
    /// whole writes every field that def is to have, so a field it carried before is gone.
    /// </summary>
    internal const int NoteColumn = 3;

    internal static readonly NamespacedId StoreId = new("stocktake:things");

    // A thing no pack of the load left has no slot to read: its row says it is not there and nothing else.
    private const int NoSlot = -1;

    public NamespacedId Id { get; } = new("stocktake:mod");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    internal TableStore Things { get; private set; } = null!;

    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        Things = builder.AddTableStore(
            StoreId, things.Count, typeof(long), typeof(long), typeof(Fixed64), typeof(long));
        builder.AddSystem(
            new SystemDeclaration(
                new NamespacedId("stocktake:taking"), SystemPhase.Update, new Taking(this, builder.Defs, things))
            {
                Writes = [StoreId],
            });
    }

    /// <summary>Whether the world's database holds <paramref name="thing"/>, as its row of the store says.</summary>
    internal bool Holds(NamespacedId thing) => Things.Read<long>(PresentColumn)[RowOf(thing)] == Yes;

    /// <summary>The whole number its row holds.</summary>
    internal long CountOf(NamespacedId thing) => Things.Read<long>(CountColumn)[RowOf(thing)];

    /// <summary>The fixed-point number its row holds.</summary>
    internal Fixed64 RateOf(NamespacedId thing) => Things.Read<Fixed64>(RateColumn)[RowOf(thing)];

    /// <summary>Whether its row says the def carries the field a def file may leave out.</summary>
    internal bool HasNote(NamespacedId thing) => Things.Read<long>(NoteColumn)[RowOf(thing)] == Yes;

    // The rows are the things in the order they were asked about, so a test names a thing and not a number.
    private int RowOf(NamespacedId thing)
    {
        for (var row = 0; row < things.Count; row++)
        {
            if (things[row] == thing)
            {
                return row;
            }
        }

        throw new InvalidOperationException($"This stocktake was not asked about '{thing}'.");
    }

    private sealed class Taking : ISystem
    {
        private readonly StocktakeModule _stocktake;
        private readonly DefDatabase _defs;

        // Resolved once, while the module registers, so the tick itself looks up nothing by name.
        private readonly int[] _slots;

        internal Taking(StocktakeModule stocktake, DefDatabase defs, IReadOnlyList<NamespacedId> things)
        {
            _stocktake = stocktake;
            _defs = defs;
            _slots = new int[things.Count];
            for (var row = 0; row < things.Count; row++)
            {
                _slots[row] = defs.TryGetSlot(things[row], out var slot) ? slot : NoSlot;
            }
        }

        public void Run(in SystemContext context)
        {
            var present = _stocktake.Things.Write<long>(PresentColumn);
            var counts = _stocktake.Things.Write<long>(CountColumn);
            var rates = _stocktake.Things.Write<Fixed64>(RateColumn);
            var notes = _stocktake.Things.Write<long>(NoteColumn);
            for (var row = 0; row < present.Length; row++)
            {
                if (_slots[row] == NoSlot)
                {
                    present[row] = No;
                    continue;
                }

                var thing = _defs.Get<ThingDef>(_slots[row]);
                present[row] = Yes;
                counts[row] = thing.Count;
                rates[row] = thing.Rate;
                notes[row] = thing.Note is null ? No : Yes;
            }
        }
    }
}
