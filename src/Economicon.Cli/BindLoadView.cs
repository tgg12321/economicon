// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;
using Economicon.Sim;
using Economicon.UI;

namespace Economicon.Cli;

/// <summary>
/// The <c>bind-load</c> scenario's view model: every entity of the load's world as a row a table binds to.
/// It is marked and bound with the engine's own attributes, so the generator writes the by-name lookup a
/// layout uses into it, and it fills itself from the publication <see cref="BindLoadModule"/> registers
/// through the same writer interface every other reader uses.
/// </summary>
[ViewModel]
internal sealed partial class BindLoadView : IPublicationWriter<BindLoadRow>
{
    // The entity's own column comes first, so a value's column in the publication is one before its field.
    private const int FieldsBeforeTheValues = 1;

    private readonly Publication<BindLoadRow> _reader;

    /// <summary>
    /// Keeps <paramref name="bufferCount"/> buffers of <paramref name="rowCapacity"/> rows, which is what
    /// the load's publication hands over.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Fewer buffers than the hand-over needs (<see cref="PublicationHandover{T}.MinimumBufferCount"/>), or
    /// too few rows for the load's entities.
    /// </exception>
    internal BindLoadView(int bufferCount, int rowCapacity)
    {
        this.Handover = new PublicationHandover<BindLoadRow>(bufferCount, rowCapacity);
        _reader = new Publication<BindLoadRow>(this.Handover, this);
    }

    /// <summary>The buffers the load's rows are published into and handed back from.</summary>
    internal PublicationHandover<BindLoadRow> Handover { get; }

    /// <summary>The load's entities as the newest publication left them, a row an entity.</summary>
    [Bound]
    public partial RowsOf<BindLoadRow> Values { get; }

    /// <summary>
    /// Subscribes to the load's publication by the ID its module registered, from the calling thread. The
    /// world is not kept: presentation reads the buffers it is handed and never live simulation state.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> is null.</exception>
    /// <exception cref="ArgumentException">No module of the world registered the load's rows.</exception>
    internal void Subscribe(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        world.Subscribe(BindLoadModule.RowsId, _reader);
    }

    /// <summary>
    /// Binds a table to the bound list property called <paramref name="name"/> through the lookup the
    /// generator wrote, which is the path a layout file takes: it names the property, never the field.
    /// </summary>
    /// <exception cref="ArgumentException">No bound list property of this view model has that name.</exception>
    internal TableWidget TableOf(
        string name, ReadOnlySpan<int> columnWidths, int rowHeight, IFontFace face, int pixelSize)
    {
        if (!TryPropertyNamed(name, out var property) || KindOf(property) != BoundKind.Rows)
        {
            throw new ArgumentException(
                $"The bind-load view model has no bound list property called {name}.", nameof(name));
        }

        return new TableWidget(Rows(property), columnWidths, rowHeight, face, pixelSize);
    }

    /// <summary>
    /// Copies a tick's column of values into the field of every row that holds it. The row's fields are
    /// whole numbers of one width with the entity's first, so one column is every eighth number of the rows
    /// read as numbers, which is what makes the copy one loop over a span rather than a switch over columns.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The load's entities carry no value with that column's number.
    /// </exception>
    public void Write(int column, ReadOnlySpan<long> values, Span<BindLoadRow> rows)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(column, BindLoadModule.ValuesPerEntity);

        var fields = MemoryMarshal.Cast<BindLoadRow, long>(rows);
        var stride = BindLoadModule.ValuesPerEntity + FieldsBeforeTheValues;
        var at = column + FieldsBeforeTheValues;
        for (var row = 0; row < values.Length; row++)
        {
            fields[(row * stride) + at] = values[row];
        }
    }

    /// <summary>Numbers each row with the entity it shows.</summary>
    public void Write(ReadOnlySpan<EntityId> ids, Span<BindLoadRow> rows)
    {
        for (var row = 0; row < ids.Length; row++)
        {
            rows[row].Entity = ids[row].Slot;
        }
    }

    /// <summary>
    /// Refused: the load's entities carry whole numbers, so no column of its publication holds
    /// <see cref="Fixed64"/> values.
    /// </summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public void Write(int column, ReadOnlySpan<Fixed64> values, Span<BindLoadRow> rows) =>
        throw new NotSupportedException(FormattableString.Invariant(
            $"The bind-load world publishes whole numbers, so column {column} of it is no column of ")
            + "fractional values.");
}
