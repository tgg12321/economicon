// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using Economicon.UI;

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
        private readonly CellWords[] _names;

        internal GoodsReader(int bufferCount, IReadOnlyList<string> names)
        {
            _names = NamesOfTheRows(names);
            this.Handover = new PublicationHandover<GoodRow>(bufferCount, _names.Length);
            this.Reader = new Publication<GoodRow>(this.Handover, this);
        }

        internal PublicationHandover<GoodRow> Handover { get; }

        private Publication<GoodRow> Reader { get; }

        internal void Subscribe(World world) => world.Subscribe(IdleModule.GoodsOnOffer, this.Reader);

        public void Write(int column, ReadOnlySpan<long> values, Span<GoodRow> rows)
        {
            for (var row = 0; row < values.Length; row++)
            {
                rows[row].Name = _names[row];
                rows[row].Stock = values[row];
            }
        }

        public void Write(int column, ReadOnlySpan<Fixed64> values, Span<GoodRow> rows)
        {
            for (var row = 0; row < values.Length; row++)
            {
                rows[row].Name = _names[row];
                rows[row].Price = values[row];
            }
        }

        public void Write(ReadOnlySpan<EntityId> ids, Span<GoodRow> rows) =>
            throw NoEntitiesIn(IdleModule.GoodsOnOffer);
    }

    private sealed class KindsReader : IPublicationWriter<KindRow>
    {
        private readonly CellWords[] _names;

        internal KindsReader(int bufferCount, IReadOnlyList<string> names)
        {
            _names = NamesOfTheRows(names);
            this.Handover = new PublicationHandover<KindRow>(bufferCount, _names.Length);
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
                    rows[row].Name = _names[row];
                    rows[row].NextCost = values[row];
                }

                return;
            }

            for (var row = 0; row < values.Length; row++)
            {
                rows[row].Name = _names[row];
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
        // What each upgrade is called and what it costs, by its row: its def's own, which no tick changes, so
        // both are carried into the rows here rather than published every tick.
        private readonly CellWords[] _names;
        private readonly long[] _costs;

        internal UpgradesReader(int bufferCount, IReadOnlyList<ShownUpgrade> upgrades)
        {
            _names = NamesOfTheRows(upgrades.Select(upgrade => upgrade.Name));
            _costs = [.. upgrades.Select(upgrade => upgrade.Cost)];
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
                rows[row].Name = _names[row];
                rows[row].Cost = _costs[row];
                rows[row].Bought = values[row];
            }
        }

        public void Write(int column, ReadOnlySpan<Fixed64> values, Span<UpgradeRow> rows) =>
            throw NoFractionIn(IdleModule.UpgradesBought, column);

        public void Write(ReadOnlySpan<EntityId> ids, Span<UpgradeRow> rows) =>
            throw NoEntitiesIn(IdleModule.UpgradesBought);
    }

    // The name of each row as a cell says it, cut to what a cell shows once here rather than on every
    // publication: a row carries its characters inline, and content gives them before the first tick.
    private static CellWords[] NamesOfTheRows(IEnumerable<string> names) =>
        [.. names.Select(name => CellWords.Of(name))];

    private static NotSupportedException NoFractionIn(NamespacedId publication, int column) =>
        new(FormattableString.Invariant(
            $"The publication '{publication}' holds whole numbers, so column {column} of it is no column of ")
            + "fractional values.");

    private static NotSupportedException NoEntitiesIn(NamespacedId publication) =>
        new($"The publication '{publication}' copies the rows of a store, so no row of it is of an entity.");
}
