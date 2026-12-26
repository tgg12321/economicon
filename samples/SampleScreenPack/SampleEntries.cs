// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace SampleScreenPack;

/// <summary>
/// The ten thousand rows the sample screen's table shows: one table store whose four columns are the row's
/// own number, the group it is in, the reading that moves every tick, and that reading as a share of the
/// range. A store and not entities, because the set is dense, its size is fixed and nothing is ever spawned
/// or removed: the rows are the store's own and a publication of them copies four spans.
/// </summary>
/// <remarks>
/// Two columns of whole numbers and two of fixed point, so the table on the screen shows both kinds of column
/// a table lays out and both of the orders it sorts by. The group has many rows to a value, so sorting by it
/// is a sort full of ties; the number is unique, so sorting by it is the store's own order.
/// </remarks>
internal sealed class SampleEntries
{
    private readonly TableStore _entries;
    private readonly int _rows;

    /// <summary>
    /// Registers the store with the world being built. A module registers one set of entries per world it is
    /// built into.
    /// </summary>
    /// <param name="builder">The world being built.</param>
    /// <param name="rows">How many rows the set holds.</param>
    internal SampleEntries(ModuleBuilder builder, int rows)
    {
        _entries = builder.AddTableStore(
            SampleScreenModule.EntriesId,
            rows,
            typeof(long),
            typeof(long),
            typeof(Fixed64),
            typeof(Fixed64));
        _rows = rows;
    }

    /// <summary>
    /// Numbers the rows and puts each in its group on the world's first tick. Neither ever moves again, so
    /// the only work a later tick does is the two columns that read.
    /// </summary>
    internal void Number(long tick)
    {
        if (tick != 0)
        {
            return;
        }

        var numbers = _entries.Write<long>(SampleScreenModule.EntryNumberColumn);
        var groups = _entries.Write<long>(SampleScreenModule.EntryGroupColumn);
        for (var row = 0; row < _rows; row++)
        {
            numbers[row] = row;
            groups[row] = row % SampleScreenModule.EntryGroups;
        }
    }

    /// <summary>
    /// Moves every row's reading and its share to where its own number, the tick and the steps ordered so far
    /// put them. One pass over two contiguous columns, which is what a store's rows are laid out for.
    /// </summary>
    /// <param name="tick">The tick being run.</param>
    /// <param name="steps">How far the sample's data has been stepped on by the commands applied so far.</param>
    internal void Move(long tick, long steps)
    {
        var numbers = _entries.Read<long>(SampleScreenModule.EntryNumberColumn);
        var readings = _entries.Write<Fixed64>(SampleScreenModule.EntryReadingColumn);
        var shares = _entries.Write<Fixed64>(SampleScreenModule.EntryShareColumn);
        for (var row = 0; row < readings.Length; row++)
        {
            var reading = SampleReading.At(tick + steps, numbers[row]);
            readings[row] = reading;
            shares[row] = SampleReading.ShareOf(reading);
        }
    }
}
