// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Platform;

namespace Mercator.Render;

/// <summary>
/// One record for each cell of a surface a lit mesh draws: a colour, a height along the normal and a glow
/// (<see cref="CellRecord"/>). The mesh carries a cell number per vertex and the lit shader reads this set by
/// it, so the shape stays on the GPU while the records change. Create it on the renderer thread between
/// frames and dispose it before the App, after the renderer has shut down or its records have arrived.
/// </summary>
public sealed class CellRecords : IDisposable
{
    /// <summary>
    /// How many bytes of a frame's upload allowance each cell's record costs: its colour in one word, then
    /// its height and its glow (<see cref="RendererSettings.UploadBytesPerFrame"/>). Whoever budgets for a
    /// set reads it here, so no second copy of the number can go stale
    /// (work/lit-planets/progress.md, T8).
    /// </summary>
    public const int BytesPerCell = 12;

    // Three GPU buffers in rotation: the one the draws read, the one the next replacement is written into,
    // and one more. Two would not do. A replacement arrives as the frame that carried its last bytes retires,
    // and the frames submitted after that one are still in flight reading the buffer this arrival displaces;
    // with two buffers the replacement after it would write exactly that buffer while they read it. With
    // three, the buffer next in line was displaced one arrival earlier, and every frame that read it was
    // submitted before the frame whose retirement brought this arrival (progress.md, T6).
    private const int BuffersInRotation = 3;

    private readonly MeshBuffer<PackedCellRecord>[] _buffers = new MeshBuffer<PackedCellRecord>[BuffersInRotation];

    // The records as the GPU holds them, the one journey that carries them and the one piece of work that
    // checks and packs a hand-over off the frame's thread, all made once: a replacement packs into this
    // array and arms this upload again, so replacing allocates nothing.
    private readonly PackedCellRecord[] _packed;
    private readonly CellRecordUpload _upload;
    private readonly CellRecordPacking _packing;

    // Whether a hand-over is being checked and packed on a thread of the pool right now, and why the last
    // one was refused. Both are written by that thread as it finishes and by the thread handing a
    // replacement over, and read from either, so both are read and written through Volatile.
    private bool _preparing;
    private string? _refusal;

    // Where the per-cell work of the replacement this set last took really ran: how many records the thread
    // running frames checked and packed itself, and the thread that did the checking and the packing. Written
    // by whichever thread packed and read from any, so both go through Volatile.
    private int _recordsCheckedOnTheFrameThread;
    private int _threadThatPacked;

    // Which buffer the draws read and which the records on their way are written into. Nothing has arrived
    // yet, so no draw reads a buffer at all (IsReady is false) and the first records go into the first.
    private int _drawFrom = BuffersInRotation - 1;
    private int _writeTo;
    private bool _disposed;

    internal Renderer Owner { get; }

    /// <summary>How many cells this set holds records for; a cell number past this one has no record.</summary>
    public int Cells { get; }

    /// <summary>True once every record has reached the GPU. A lit mesh drawn from this set earlier is skipped.</summary>
    public bool IsReady { get; private set; }

    /// <summary>
    /// True while a replacement is being prepared or is on its way to the GPU: the set's own records the
    /// first time, and every replacement after it (<see cref="Replace"/>,
    /// <see cref="ReplaceOffTheFrame"/>). The set keeps drawing the records it already holds meanwhile, and
    /// refuses another replacement until this clears.
    /// </summary>
    public bool IsReplacing => IsPreparing || Waiting is not null;

    /// <summary>
    /// True while a hand-over is being checked and packed off the thread that draws
    /// (<see cref="ReplaceOffTheFrame"/>). The records handed over are read until this clears and are the
    /// caller's own again once it has, while <see cref="IsReplacing"/> stays true for the journey after it.
    /// </summary>
    public bool IsPreparing => Volatile.Read(ref _preparing);

    /// <summary>
    /// Why the last hand-over was refused, naming the cell at fault, or null if none was
    /// (<see cref="ReplaceOffTheFrame"/>). A record no lit mesh can be drawn from is found off the thread
    /// that draws, where there is no call left to throw out of, so the reason waits here; the set goes on
    /// drawing the records it already holds. It is null while a hand-over is still being prepared, so a set
    /// that gives a reason is one that can take another replacement, which clears it.
    /// </summary>
    public string? Refusal => IsPreparing ? null : Volatile.Read(ref _refusal);

    /// <summary>
    /// How many of this set's records the thread running frames checked and packed itself for the replacement
    /// the set last took: all of them for <see cref="Replace"/> and for the set's own first records, and none
    /// at all for <see cref="ReplaceOffTheFrame"/>, which leaves that thread one count check and one queueing
    /// however many cells there are. A hand-over refused part way counts the records read before the refusal.
    /// </summary>
    public int RecordsCheckedOnTheFrameThread => Volatile.Read(ref _recordsCheckedOnTheFrameThread);

    /// <summary>
    /// The managed id of the thread that checked and packed the replacement this set last took, which a test
    /// or an agent compares with the thread running frames
    /// (<see cref="FrameReport.FrameThread"/>).
    /// </summary>
    public int ThreadThatPacked => Volatile.Read(ref _threadThatPacked);

    internal MeshBuffer<PackedCellRecord> Buffer => _buffers[_drawFrom];

    // Which frame last counted these cells into its report, so a set two draws read from is counted once.
    internal long CountedInFrame { get; set; }

    /// <summary>Packs the records and makes the GPU buffers the upload thread carries them into.</summary>
    /// <exception cref="PlatformException">SDL could not create a GPU buffer the records travel in.</exception>
    internal CellRecords(App app, Renderer owner, ReadOnlySpan<CellRecord> records)
    {
        Owner = owner;
        Cells = records.Length;
        try
        {
            for (var buffer = 0; buffer < BuffersInRotation; buffer++)
            {
                _buffers[buffer] = new MeshBuffer<PackedCellRecord>(app, records.Length, stagedExternally: true);
            }

            _packed = new PackedCellRecord[records.Length];
            _upload = new CellRecordUpload(this);
            _packing = new CellRecordPacking(this);
            Pack(records, nameof(records));
        }
        catch
        {
            ReleaseTheBuffers();
            throw;
        }

        Arm();
    }

    /// <summary>
    /// Replaces every record in the set, without the mesh being sent to the GPU again. The records travel in
    /// the frames' shared upload allowance beside textures and meshes, over as many frames as that takes, and
    /// the set goes on drawing the records it already holds until every one of the new ones has arrived, so
    /// no frame draws half a replacement. Replacing allocates nothing. Run frames until
    /// <see cref="IsReplacing"/> clears before replacing again.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The replacement does not hold a record for each of this set's cells, a cell's height is not finite, or
    /// a cell's glow is not a fraction from zero to one.
    /// </exception>
    /// <exception cref="InvalidOperationException">Records are still on their way to the GPU.</exception>
    public void Replace(ReadOnlySpan<CellRecord> records)
    {
        ThrowIfItCannotTakeAReplacement(records.Length, nameof(records));
        Volatile.Write(ref _refusal, null);
        Pack(records, nameof(records));
        Arm();
        Owner.QueueCellRecords(_upload);
    }

    /// <summary>
    /// Replaces every record in the set with the checking and the packing done off the thread that draws, so
    /// a frame handing a replacement over does no work that grows with the number of cells. It promises
    /// everything <see cref="Replace"/> does - the records travel in the frames' shared upload allowance, the
    /// set goes on drawing the records it already holds until every new one has arrived, and handing one over
    /// allocates nothing - and differs in two ways.
    /// <para>
    /// First, the records handed over are read on another thread, so <paramref name="records"/> must stay
    /// unchanged until <see cref="IsPreparing"/> clears. That is the moment the memory is the caller's own
    /// again: the engine holds its own packed copy from then on, and the caller may fill its array for the
    /// next replacement while this one is still being carried. Writing to it before then draws cells of two
    /// different worlds at once.
    /// </para>
    /// <para>
    /// Second, only the number of records is checked here. A record no lit mesh can be drawn from is found
    /// where there is no call left to throw out of, so the hand-over is refused with the reason on
    /// <see cref="Refusal"/>, naming the cell, and the set goes on drawing the records it already holds.
    /// </para>
    /// Run frames until <see cref="IsReplacing"/> clears before replacing again.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The replacement does not hold a record for each of this set's cells.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// A replacement is still being prepared or is still on its way to the GPU.
    /// </exception>
    public void ReplaceOffTheFrame(ReadOnlyMemory<CellRecord> records)
    {
        ThrowIfItCannotTakeAReplacement(records.Length, nameof(records));
        Volatile.Write(ref _refusal, null);
        _packing.Take(records);
        Volatile.Write(ref _preparing, true);
        if (!Owner.TryStartPreparing())
        {
            Volatile.Write(ref _preparing, false);
            throw new ObjectDisposedException(nameof(Renderer));
        }

        ThreadPool.UnsafeQueueUserWorkItem(_packing, preferLocal: false);
    }

    // Checks and packs a hand-over on a thread of the pool and gives the upload thread the one journey. A
    // record no lit mesh can be drawn from leaves the set drawing what it holds with the reason on Refusal:
    // nothing here can throw at the caller, and an exception leaving a pool thread takes the program with it.
    // The set stops preparing only after the upload has been handed over, so a frame that sees IsReplacing
    // clear sees a replacement that has arrived, never one about to be armed.
    internal void PackAndArm(ReadOnlyMemory<CellRecord> records)
    {
        var allocatedBeforeTheWork = GC.GetAllocatedBytesForCurrentThread();
        try
        {
            Owner.BeforeRecordPacking?.Invoke();
            Pack(records.Span, nameof(records));
            Arm();
            Owner.QueueCellRecords(_upload);
        }
        catch (ArgumentOutOfRangeException refused)
        {
            Volatile.Write(ref _refusal, refused.Message);
            Owner.RecordsRefused();
        }
        finally
        {
            // Said before the set stops preparing, so a frame that sees a hand-over finished sees what it
            // cost the pool thread too (Renderer.BytesPackingRecordsAllocated).
            Owner.PackingAllocated(GC.GetAllocatedBytesForCurrentThread() - allocatedBeforeTheWork);
            Volatile.Write(ref _preparing, false);
            Owner.FinishedPreparing();
        }
    }

    // The records still being carried to the GPU, or null once they have all arrived.
    internal CellRecordUpload? Waiting { get; private set; }

    internal void Arrived()
    {
        Waiting = null;
        IsReady = true;
        _drawFrom = _writeTo;
        _writeTo = (_writeTo + 1) % BuffersInRotation;
    }

    internal void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    public void Dispose()
    {
        if (IsReplacing && !Owner.UploadsStopped)
        {
            throw new InvalidOperationException("Run frames until the records have reached the GPU before disposing them.");
        }

        if (Owner.InFrame)
        {
            throw new InvalidOperationException("Dispose a set of cell records between frames.");
        }

        _disposed = true;
        Waiting = null;
        ReleaseTheBuffers();
    }

    // What both ways of replacing refuse before they take anything: a set that is gone or whose renderer has
    // stopped, a replacement while one is still under way, and a count that is not this set's cells. The
    // count is the one check of a hand-over cheap enough to make the caller's own thread pay for it.
    private void ThrowIfItCannotTakeAReplacement(int cells, string name)
    {
        ThrowIfDisposed();
        ObjectDisposedException.ThrowIf(Owner.UploadsStopped, this);
        if (IsReplacing)
        {
            throw new InvalidOperationException(
                "Run frames until these records have reached the GPU before replacing them again.");
        }

        if (cells != Cells)
        {
            throw new ArgumentOutOfRangeException(
                name, cells, $"A replacement holds a record for each of this set's {Cells} cells.");
        }
    }

    private void Pack(ReadOnlySpan<CellRecord> records, string name)
    {
        var cell = 0;
        try
        {
            for (; cell < records.Length; cell++)
            {
                records[cell].ThrowIfACellCannotBeDrawnFromIt(name, cell);
                _packed[cell] = PackedCellRecord.Of(records[cell]);
            }
        }
        finally
        {
            // Said from here, once, rather than per cell: the records read before a refusal are per-cell work
            // the thread really did, and which thread did it is what the goal is measured by.
            var thread = Environment.CurrentManagedThreadId;
            Volatile.Write(ref _threadThatPacked, thread);
            Volatile.Write(ref _recordsCheckedOnTheFrameThread, thread == Owner.FrameThread ? cell : 0);
            Owner.RecordsPacked(cell, thread);
        }
    }

    // Points the one upload at the packed records and the buffer they are written into, and says they are on
    // their way. The renderer hands it to the upload thread after this.
    private void Arm()
    {
        _upload.Carry(_packed, _buffers[_writeTo]);
        Waiting = _upload;
    }

    private void ReleaseTheBuffers()
    {
        foreach (var buffer in _buffers)
        {
            buffer?.Dispose();
        }
    }
}
