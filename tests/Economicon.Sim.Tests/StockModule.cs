// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
using SampleBasePack;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module that reads content the way a game's does: it keeps the database its builder handed it, resolves
/// the one def it starts from while it registers, and from then on reads defs by slot and by reference on
/// the thread that runs the tick and on the workers a chunk job is split over. What it reads goes into the
/// two places a reference lives in a world's state: a table store column and an entity component.
/// </summary>
internal sealed class StockModule(int rows) : IModule
{
    /// <summary>The column of the store that holds what each row stocks.</summary>
    internal const int GoodColumn = 0;

    /// <summary>The column that holds how much of it that row stocks, as the def says.</summary>
    internal const int CountColumn = 1;

    internal static readonly NamespacedId StockId = new("stock:stock");

    internal static readonly NamespacedId HeldId = new("stock:held");

    public NamespacedId Id { get; } = new("stock:keeping");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>How many entities the first tick spawns, each holding what it stocks.</summary>
    internal int Holders { get; init; } = 8;

    /// <summary>
    /// What the store's first row and the first entity stock instead of the group member whose turn it is:
    /// no content leaves both reading the group, which is what two runs that do not differ do.
    /// </summary>
    internal ContentRef Instead { get; init; } = ContentRef.None;

    internal TableStore Stock { get; private set; } = null!;

    internal Component<Stockpile> Held { get; private set; } = null!;

    internal Archetype Holder { get; private set; } = null!;

    internal EntityQuery Stocking { get; private set; } = null!;

    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        Stock = builder.AddTableStore(StockId, rows, typeof(ContentRef), typeof(long));
        Held = builder.AddComponent<Stockpile>(HeldId);
        Holder = builder.AddArchetype(Held);
        Stocking = builder.AddQuery(Held);
        builder.AddSystem(
            new SystemDeclaration(new NamespacedId("stock:restocking"), SystemPhase.Update, new Restocking(this, builder.Defs))
            {
                Writes = [StockId, HeldId],
            });
    }

    /// <summary>What one store or one entity stocks: the good, and how much of it the good's def says.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal readonly record struct Stockpile(ContentRef Good, long Count);

    // Which member of the group a row stocks this tick: the tick shifts the members along the rows, so every
    // tick writes another reference into both the store and the components.
    private static ContentRef GoodOf(StockModule stock, GroupDef group, int row, int shift) =>
        row == 0 && stock.Instead.HasContent
            ? stock.Instead
            : group.Members[(row + shift) % group.Members.Count];

    private sealed class Restocking(StockModule stock, DefDatabase defs) : ISystem
    {
        private readonly int _groupSlot = SampleContent.SlotOf(defs, SampleContent.Group);
        private readonly RestockedChunks _chunks = new(stock, defs);

        public void Run(in SystemContext context)
        {
            if (context.Tick == 0)
            {
                for (var holder = 0; holder < stock.Holders; holder++)
                {
                    context.Spawn(stock.Holder);
                }
            }

            // By slot, on the thread that runs the tick: the def the module resolved when it registered.
            var group = defs.Get<GroupDef>(_groupSlot);
            _chunks.Shift = (int)(context.Tick % group.Members.Count);
            context.Jobs.Run(_chunks, stock.Stock.RowCount, context.ChunkSize);

            foreach (var rows in stock.Stocking)
            {
                var held = stock.Held.Write(rows);
                for (var row = 0; row < held.Length; row++)
                {
                    var good = GoodOf(stock, group, row, _chunks.Shift);

                    // By reference, on the thread that runs the tick.
                    held[row] = new Stockpile(good, defs.Get<ThingDef>(good).Count);
                }
            }
        }
    }

    private sealed class RestockedChunks(StockModule stock, DefDatabase defs) : ChunkJob
    {
        private readonly int _groupSlot = SampleContent.SlotOf(defs, SampleContent.Group);

        internal int Shift { get; set; }

        public override void RunChunk(in Chunk chunk)
        {
            // By slot, on a worker; the spans are taken in the chunk, because one cannot wait in a field.
            var group = defs.Get<GroupDef>(_groupSlot);
            var goods = stock.Stock.Write<ContentRef>(GoodColumn);
            var counts = stock.Stock.Write<long>(CountColumn);
            for (var row = chunk.Start; row < chunk.End; row++)
            {
                var good = GoodOf(stock, group, row, Shift);
                goods[row] = good;

                // By reference, on a worker.
                counts[row] = defs.Get<ThingDef>(good).Count;
            }
        }
    }
}
