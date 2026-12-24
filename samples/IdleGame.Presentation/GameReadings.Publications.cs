// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace IdleGame.Presentation;

/// <summary>
/// The reader's side of the game's four screen publications: one small reader each, because a publication's
/// rows are the rows of the stores it copies and these four are of four different lengths. Each turns the
/// columns the sim copied into the rows a screen shows, on the thread that copies them, at the tick
/// boundary, so a frame does no converting of its own (design section 4.2).
/// </summary>
public sealed partial class GameReadings
{
    /// <summary>The column of the kinds publication holding what the next workshop of it costs.</summary>
    private const int NextCostColumn = 1;

    private sealed class PurseReader : IPublicationWriter<long>
    {
        internal PurseReader(int bufferCount)
        {
            // One row: the game keeps its coins in a store of one.
            this.Handover = new PublicationHandover<long>(bufferCount, rowCapacity: 1);
            this.Reader = new Publication<long>(this.Handover, this);
        }

        internal PublicationHandover<long> Handover { get; }

        private Publication<long> Reader { get; }

        internal void Subscribe(World world) => world.Subscribe(IdleModule.Purse, this.Reader);

        /// <summary>Carries the coins across as the whole number they are.</summary>
        public void Write(int column, ReadOnlySpan<long> values, Span<long> rows) => values.CopyTo(rows);

        public void Write(int column, ReadOnlySpan<Fixed64> values, Span<long> rows) =>
            throw NoFractionIn(IdleModule.Purse, column);

        public void Write(ReadOnlySpan<EntityId> ids, Span<long> rows) => throw NoEntitiesIn(IdleModule.Purse);
    }

    private sealed class GoodsReader : IPublicationWriter<GoodRow>
    {
        internal GoodsReader(int bufferCount, int goods)
        {
            this.Handover = new PublicationHandover<GoodRow>(bufferCount, goods);
            this.Reader = new Publication<GoodRow>(this.Handover, this);
        }

        internal PublicationHandover<GoodRow> Handover { get; }

        private Publication<GoodRow> Reader { get; }

        internal void Subscribe(World world) => world.Subscribe(IdleModule.GoodsOnOffer, this.Reader);

        public void Write(int column, ReadOnlySpan<long> values, Span<GoodRow> rows)
        {
            for (var row = 0; row < values.Length; row++)
            {
                rows[row].Stock = values[row];
            }
        }

        public void Write(int column, ReadOnlySpan<Fixed64> values, Span<GoodRow> rows)
        {
            for (var row = 0; row < values.Length; row++)
            {
                rows[row].Price = values[row];
            }
        }

        public void Write(ReadOnlySpan<EntityId> ids, Span<GoodRow> rows) =>
            throw NoEntitiesIn(IdleModule.GoodsOnOffer);
    }

    private sealed class KindsReader : IPublicationWriter<KindRow>
    {
        internal KindsReader(int bufferCount, int kinds)
        {
            this.Handover = new PublicationHandover<KindRow>(bufferCount, kinds);
            this.Reader = new Publication<KindRow>(this.Handover, this);
        }

        internal PublicationHandover<KindRow> Handover { get; }

        private Publication<KindRow> Reader { get; }

        internal void Subscribe(World world) => world.Subscribe(IdleModule.KindsOwned, this.Reader);

        public void Write(int column, ReadOnlySpan<long> values, Span<KindRow> rows)
        {
            if (column == NextCostColumn)
            {
                for (var row = 0; row < values.Length; row++)
                {
                    rows[row].NextCost = values[row];
                }

                return;
            }

            for (var row = 0; row < values.Length; row++)
            {
                rows[row].Standing = values[row];
            }
        }

        public void Write(int column, ReadOnlySpan<Fixed64> values, Span<KindRow> rows) =>
            throw NoFractionIn(IdleModule.KindsOwned, column);

        public void Write(ReadOnlySpan<EntityId> ids, Span<KindRow> rows) =>
            throw NoEntitiesIn(IdleModule.KindsOwned);
    }

    private sealed class UpgradesReader : IPublicationWriter<UpgradeRow>
    {
        // What each upgrade costs, by its row: its def's own number, which no tick changes, so it is carried
        // into the rows here rather than published every tick.
        private readonly long[] _costs;

        internal UpgradesReader(int bufferCount, IReadOnlyList<long> costs)
        {
            _costs = [.. costs];
            this.Handover = new PublicationHandover<UpgradeRow>(bufferCount, _costs.Length);
            this.Reader = new Publication<UpgradeRow>(this.Handover, this);
        }

        internal PublicationHandover<UpgradeRow> Handover { get; }

        private Publication<UpgradeRow> Reader { get; }

        internal void Subscribe(World world) => world.Subscribe(IdleModule.UpgradesBought, this.Reader);

        public void Write(int column, ReadOnlySpan<long> values, Span<UpgradeRow> rows)
        {
            for (var row = 0; row < values.Length; row++)
            {
                rows[row].Cost = _costs[row];
                rows[row].Bought = values[row];
            }
        }

        public void Write(int column, ReadOnlySpan<Fixed64> values, Span<UpgradeRow> rows) =>
            throw NoFractionIn(IdleModule.UpgradesBought, column);

        public void Write(ReadOnlySpan<EntityId> ids, Span<UpgradeRow> rows) =>
            throw NoEntitiesIn(IdleModule.UpgradesBought);
    }

    private static NotSupportedException NoFractionIn(NamespacedId publication, int column) =>
        new(FormattableString.Invariant(
            $"The publication '{publication}' holds whole numbers, so column {column} of it is no column of ")
            + "fractional values.");

    private static NotSupportedException NoEntitiesIn(NamespacedId publication) =>
        new($"The publication '{publication}' copies the rows of a store, so no row of it is of an entity.");
}
