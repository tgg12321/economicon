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
/// One sim thread and one reader thread: the sim side (<see cref="RowsToFill"/>, <see cref="Publish"/>) and
/// the reader side (<see cref="TryTake"/>, <see cref="Release"/>) each keep state no lock protects, so two
/// threads calling the same side race. A reader that falls behind loses the publications it did not take: the
/// hand-over keeps the newest, never a queue of them.
/// </para>
/// </remarks>
public sealed class PublicationHandover<T>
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

    private int _held;
    private bool _holding;

    /// <summary>
    /// Takes <paramref name="bufferCount"/> buffers of <paramref name="rowCapacity"/> rows each, which the
    /// side that builds the hand-over owns for as long as it lives.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Fewer buffers than <see cref="MinimumBufferCount"/>, or a capacity below one row.
    /// </exception>
    public PublicationHandover(int bufferCount, int rowCapacity)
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
        _buffers = new T[bufferCount][];
        for (var buffer = 0; buffer < bufferCount; buffer++)
        {
            _buffers[buffer] = new T[rowCapacity];
        }

        _ticks = new long[bufferCount];
        _rowCounts = new int[bufferCount];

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
    /// The rows the sim fills for its next publication, which are the reader's once <see cref="Publish"/>
    /// hands them over. The span belongs to a different buffer after each publish, so the sim asks again
    /// every tick.
    /// </summary>
    public Span<T> RowsToFill() => _buffers[_filling];

    /// <summary>
    /// Hands the first <paramref name="rowCount"/> rows the sim filled over as the publication of
    /// <paramref name="tick"/>, and takes a free buffer for the next one. Never waits: a reader that has not
    /// taken the publication before it loses it.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// More rows than <see cref="RowCapacity"/>, or a tick this hand-over has already published.
    /// </exception>
    public void Publish(long tick, int rowCount)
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

        _ticks[_filling] = tick;
        _rowCounts[_filling] = rowCount;
        _published = tick;

        // One exchange. Interlocked is a full fence in the .NET memory model, so the rows and their count
        // are observable to the reader no later than the index that points at them, on ARM64 as on x64.
        var previous = Interlocked.Exchange(ref _handedOver, _filling | UntakenBit);

        // Whatever the field held is the sim's again: the publication no reader took, or the buffer a reader
        // gave back when it took one. It goes to the back of the queue, so a buffer is filled again only
        // after every other free one has been, which is how far back a hand-over of more than the minimum
        // number of buffers keeps a publication.
        _free[_tail] = previous & IndexMask;
        _tail = Next(_tail);
        _filling = _free[_head];
        _head = Next(_head);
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
            publication = new PublishedRows<T>(NothingPublished, []);
            return false;
        }

        // The same exchange from the other side: the reader's own buffer goes in, without the bit, so the sim
        // may fill it and a second take finds nothing until the sim publishes again.
        var taken = Interlocked.Exchange(ref _handedOver, _held) & IndexMask;
        _held = taken;
        _holding = true;
        publication = new PublishedRows<T>(_ticks[taken], _buffers[taken].AsSpan(0, _rowCounts[taken]));
        return true;
    }

    /// <summary>
    /// Gives up the rows the last take handed over, so the next take may hand their buffer back to the sim.
    /// Whatever the reader still needs of them it copied; the rows are not to be read after this.
    /// </summary>
    public void Release() => _holding = false;

    private int Next(int inTheQueue) => (inTheQueue + 1) % _free.Length;
}
