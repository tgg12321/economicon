// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// Hands each finished publication from the sim thread to one reader on another thread, through buffers the
/// reader's side owns, without either side ever waiting for the other (design section 4.2: the frame never
/// waits for the sim, and the sim runs on its own threads).
/// </summary>
/// <remarks>
/// <para>
/// The scheme is a triple buffer swapped with one atomic exchange, as in Rust's <c>triple_buffer</c> crate
/// (work/m4-publication/progress.md, T1). The sim fills one buffer, one buffer holds the newest finished
/// publication, and the reader holds one; a publish and a take are each a single
/// <see cref="Interlocked.Exchange(ref int, int)"/> on the index of the middle one, so neither side has a
/// lock, a loop or a retry to be delayed by. More buffers than the minimum only lengthen how many
/// publications pass before the sim fills a given buffer again.
/// </para>
/// <para>
/// One sim thread and one reader thread: the sim side (<see cref="RowsToFill"/>, <see cref="Publish(long, int)"/>) and
/// the reader side (<see cref="TryTake"/>, <see cref="Release"/>) each keep state no lock protects, so two
/// threads calling the same side race. A reader that falls behind loses the publications it did not take: the
/// hand-over keeps the newest, never a queue of them.
/// </para>
/// </remarks>
public sealed class PublicationHandover<T> : Core.IViewBuffer<T>
    where T : struct
{
    /// <summary>
    /// What a take that found nothing reports as its tick, so "nothing yet" can never be read as a
    /// publication of tick 0.
    /// </summary>
    public const long NothingPublished = -1;

    /// <summary>
    /// The buffers the scheme needs: one the sim fills, one holding the newest finished publication, and one
    /// the reader holds.
    /// </summary>
    public const int MinimumBufferCount = 3;

    // The handed-over index, and the bit that says the publication it points at is one nobody has taken.
    private const int IndexMask = 0x3FFF_FFFF;
    private const int UntakenBit = 1 << 30;

    private readonly T[][] _buffers;
    private readonly long[] _ticks;
    private readonly int[] _rowCounts;

    // The tick and the row count of the previous values in each buffer's second half, which a publication
    // that opted into interpolation hands over beside the current rows. Empty for one that did not.
    private readonly long[] _previousTicks;
    private readonly int[] _previousRowCounts;

    // The sim's own queue of the buffers it may fill, oldest first. Every publish puts the buffer the
    // exchange gave back at the tail before it takes the one at the head, so the queue is never empty when a
    // publish needs it and the sim never has to wait for a buffer to fill.
    private readonly int[] _free;
    private int _head;
    private int _tail;

    // Both threads exchange this one field: the newest finished publication's buffer, with UntakenBit set
    // while no reader has taken it.
    private int _handedOver;

    private int _filling;
    private long _published = NothingPublished;

    // The publication before the one being filled: which buffer its rows are in, how many there are and
    // which tick they are of. A publication that opted into interpolation hands those rows over beside its
    // own, so a frame between the two ticks blends from them. False before the first publication of a
    // subscription, whose previous values are its own current ones.
    private bool _hasPublishedSinceSubscribing;
    private int _lastBuffer;
    private int _lastRowCount;
    private long _lastTick;

    private int _held;
    private bool _holding;

    /// <summary>
    /// Takes <paramref name="bufferCount"/> buffers of <paramref name="rowCapacity"/> rows each, which the
    /// side that builds the hand-over owns for as long as it lives.
    /// </summary>
    /// <param name="bufferCount">
    /// How many buffers, at least <see cref="MinimumBufferCount"/>. More only lengthen how many
    /// publications pass before the sim fills a given buffer again.
    /// </param>
    /// <param name="rowCapacity">The most rows one publication may have.</param>
    /// <param name="previousValues">
    /// Whether each publication also carries every row's value from the tick before, for a publication
    /// whose module opted into interpolation (<see cref="PublicationDeclaration.PreviousValues"/>). Each
    /// buffer then holds twice the rows.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Fewer buffers than <see cref="MinimumBufferCount"/>, or a capacity below one row.
    /// </exception>
    public PublicationHandover(int bufferCount, int rowCapacity, bool previousValues = false)
    {
        if (bufferCount < MinimumBufferCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(bufferCount),
                bufferCount,
                FormattableString.Invariant($"A hand-over needs at least {MinimumBufferCount} buffers: one the ")
                + "sim fills, one holds the newest finished publication, and one the reader holds.");
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(rowCapacity, 1);
        BufferCount = bufferCount;
        RowCapacity = rowCapacity;
        PreviousValues = previousValues;
        _buffers = new T[bufferCount][];

        // The previous values share each buffer with the current ones, in its second half, so a reader takes
        // both halves of one tick with the one exchange that hands the buffer over.
        var rowsPerBuffer = previousValues ? 2 * rowCapacity : rowCapacity;
        for (var buffer = 0; buffer < bufferCount; buffer++)
        {
            _buffers[buffer] = new T[rowsPerBuffer];
        }

        _ticks = new long[bufferCount];
        _rowCounts = new int[bufferCount];
        _previousTicks = previousValues ? new long[bufferCount] : [];
        _previousRowCounts = previousValues ? new int[bufferCount] : [];

        // The three buffers the scheme itself needs, and every buffer past them in the sim's queue, which
        // holds all but the one it is filling and the two the hand-over and the reader have.
        _filling = 0;
        _held = 1;
        _handedOver = 2;
        _free = new int[bufferCount - 2];
        for (var buffer = MinimumBufferCount; buffer < bufferCount; buffer++)
        {
            _free[_tail++] = buffer;
        }
    }

    /// <summary>How many buffers the side that built the hand-over gave it.</summary>
    public int BufferCount { get; }

    /// <summary>How many rows each of those buffers holds.</summary>
    public int RowCapacity { get; }

    /// <summary>
    /// Whether every publication also carries each row's value from the tick before
    /// (<see cref="PublishedRows{T}.Previous"/>). A publication whose module opted into interpolation is
    /// only handed to a reader that keeps room for both.
    /// </summary>
    public bool PreviousValues { get; }

    /// <summary>
    /// How many times the sim side blocked, spun or retried handing a publication over. Always 0: a publish
    /// is one atomic exchange over buffers that are already free, with no lock and no loop to be held up by.
    /// The frame's budget (design section 4.2) is stated in these two counts, so a world reports them.
    /// </summary>
    public long SimWaits => 0;

    /// <summary>
    /// How many times the reader side blocked, spun or retried taking a publication. Always 0, for the same
    /// reason: a take reads one field and, when that field holds a publication nobody took, exchanges it.
    /// </summary>
    public long ReaderWaits => 0;

    /// <summary>
    /// The rows the sim fills for its next publication, which are the reader's once <see cref="Publish(long, int)"/>
    /// hands them over. The span belongs to a different buffer after each publish, so the sim asks again
    /// every tick.
    /// </summary>
    public Span<T> RowsToFill() => _buffers[_filling].AsSpan(0, RowCapacity);

    /// <summary>
    /// Hands the first <paramref name="rowCount"/> rows the sim filled over as the publication of
    /// <paramref name="tick"/>, and takes a free buffer for the next one. Never waits: a reader that has not
    /// taken the publication before it loses it.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// More rows than <see cref="RowCapacity"/>, or a tick this hand-over has already published.
    /// </exception>
    public void Publish(long tick, int rowCount) => this.Publish(tick, rowCount, []);

    /// <summary>
    /// The same, with <paramref name="fromRows"/> saying where in the publication before it each row's
    /// previous value is: empty for rows that keep their place, and otherwise one entry a row, negative for
    /// a row that was not in the publication before (<see cref="Publication.Publish(long, ReadOnlySpan{int})"/>).
    /// </summary>
    internal void Publish(long tick, int rowCount, ReadOnlySpan<int> fromRows)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(rowCount);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(rowCount, RowCapacity);
        if (tick <= _published)
        {
            throw new ArgumentOutOfRangeException(
                nameof(tick),
                tick,
                FormattableString.Invariant(
                    $"Tick {tick} is not after tick {_published}: the sim publishes each tick once, so the ticks")
                + " a reader takes never go backwards.");
        }

        var filled = _filling;
        if (PreviousValues)
        {
            // Before the exchange, so the rows of the publication before this one are still where they were
            // put: nothing writes a handed-over buffer until the queue below gives it back to the sim.
            this.KeepThePreviousValuesIn(filled, rowCount, tick, fromRows);
        }

        _ticks[filled] = tick;
        _rowCounts[filled] = rowCount;
        _published = tick;

        // One exchange. Interlocked is a full fence in the .NET memory model, so the rows and their count
        // are observable to the reader no later than the index that points at them, on ARM64 as on x64.
        var previous = Interlocked.Exchange(ref _handedOver, filled | UntakenBit);

        // Whatever the field held is the sim's again: the publication no reader took, or the buffer a reader
        // gave back when it took one. It goes to the back of the queue, so a buffer is filled again only
        // after every other free one has been, which is how far back a hand-over of more than the minimum
        // number of buffers keeps a publication.
        _free[_tail] = previous & IndexMask;
        _tail = Next(_tail);
        _filling = _free[_head];
        _head = Next(_head);

        _lastBuffer = filled;
        _lastRowCount = rowCount;
        _lastTick = tick;
        _hasPublishedSinceSubscribing = true;
    }

    /// <summary>
    /// Takes the newest publication no reader has taken, and holds its buffer until
    /// <see cref="Release"/>. Reports false, with <see cref="PublishedRows{T}.Tick"/> of
    /// <see cref="NothingPublished"/> and no rows, when the sim has published nothing since the last take.
    /// Never waits.
    /// </summary>
    /// <exception cref="InvalidOperationException">The reader still holds the publication it last took.</exception>
    public bool TryTake(out PublishedRows<T> publication)
    {
        if (_holding)
        {
            throw new InvalidOperationException(
                "A reader holds one publication at a time: release the rows it took before taking the next, "
                + "because taking the next gives the sim the buffer they are in.");
        }

        // A plain read, so a take that finds nothing hands nothing back and leaves the buffers alone. Acquire
        // semantics, so the rows of the publication it finds cannot be read from before this read.
        if ((Volatile.Read(ref _handedOver) & UntakenBit) == 0)
        {
            publication = new PublishedRows<T>(NothingPublished, [], NothingPublished, []);
            return false;
        }

        // The same exchange from the other side: the reader's own buffer goes in, without the bit, so the sim
        // may fill it and a second take finds nothing until the sim publishes again.
        var taken = Interlocked.Exchange(ref _handedOver, _held) & IndexMask;
        _held = taken;
        _holding = true;
        publication = new PublishedRows<T>(
            _ticks[taken],
            _buffers[taken].AsSpan(0, _rowCounts[taken]),
            PreviousValues ? _previousTicks[taken] : NothingPublished,
            PreviousValues ? _buffers[taken].AsSpan(RowCapacity, _previousRowCounts[taken]) : default);
        return true;
    }

    /// <summary>
    /// Gives up the rows the last take handed over, so the next take may hand their buffer back to the sim.
    /// Whatever the reader still needs of them it copied; the rows are not to be read after this.
    /// </summary>
    public void Release() => _holding = false;

    private int _claimed;

    void Core.IViewBuffer<T>.ClaimReader()
    {
        if (Interlocked.Exchange(ref _claimed, 1) != 0)
        {
            throw new InvalidOperationException("A publication reader belongs to one view and world. Use a fresh buffer.");
        }
    }

    bool Core.IViewBuffer<T>.TryRead(
        out long tick, out ReadOnlySpan<T> rows, out long previousTick, out ReadOnlySpan<T> previous)
    {
        var taken = TryTake(out var pair);
        tick = pair.Tick;
        rows = pair.Rows;
        previousTick = pair.PreviousTick;
        previous = pair.Previous;
        return taken;
    }

    /// <summary>
    /// Forgets the previous values, because the next publication is the first of a new subscription: what
    /// this hand-over published before is of ticks the new subscription was not copied on, and a blend over
    /// that gap would move a row across every tick it missed.
    /// </summary>
    internal void StartsAfresh() => _hasPublishedSinceSubscribing = false;

    // The second half of the buffer about to be handed over: every row's value from the publication before
    // it, row for row with its own, and the tick that value is of.
    private void KeepThePreviousValuesIn(int buffer, int rowCount, long tick, ReadOnlySpan<int> fromRows)
    {
        var current = _buffers[buffer].AsSpan(0, rowCount);
        var previous = _buffers[buffer].AsSpan(RowCapacity, rowCount);
        if (!_hasPublishedSinceSubscribing)
        {
            // The first publication of a subscription has no earlier tick to blend from, so its previous
            // values are its own current ones and a frame blending over it does not move.
            current.CopyTo(previous);
        }
        else if (fromRows.IsEmpty)
        {
            // Row for row: the rows of a publication of table store columns are the store's own, so a row
            // means the same thing from one tick to the next.
            var kept = int.Min(rowCount, _lastRowCount);
            _buffers[_lastBuffer].AsSpan(0, kept).CopyTo(previous);
            current[kept..].CopyTo(previous[kept..]);
        }
        else
        {
            // Row by row: a publication of entities puts them where its own rows are this tick, because a
            // spawn or a removal moves every row after it. A row whose entity is new to the publication
            // blends from its own value and so does not move.
            var last = _buffers[_lastBuffer];
            for (var row = 0; row < rowCount; row++)
            {
                previous[row] = fromRows[row] < 0 ? current[row] : last[fromRows[row]];
            }
        }

        _previousTicks[buffer] = _hasPublishedSinceSubscribing ? _lastTick : tick;
        _previousRowCounts[buffer] = rowCount;
    }

    private int Next(int inTheQueue) => (inTheQueue + 1) % _free.Length;
}
