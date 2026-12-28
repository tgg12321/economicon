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

    // The records as the GPU holds them and the one journey that carries them, both made once: a replacement
    // packs into this array and arms this upload again, so replacing allocates nothing.
    private readonly PackedCellRecord[] _packed;
    private readonly CellRecordUpload _upload;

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
    /// True while records are on their way to the GPU: the set's own the first time, and every replacement
    /// after it (<see cref="Replace"/>). The set keeps drawing the records it already holds meanwhile.
    /// </summary>
    public bool IsReplacing => Waiting is not null;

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
        ThrowIfDisposed();
        ObjectDisposedException.ThrowIf(Owner.UploadsStopped, this);
        if (IsReplacing)
        {
            throw new InvalidOperationException(
                "Run frames until these records have reached the GPU before replacing them again.");
        }

        if (records.Length != Cells)
        {
            throw new ArgumentOutOfRangeException(
                nameof(records),
                records.Length,
                $"A replacement holds a record for each of this set's {Cells} cells.");
        }

        Pack(records, nameof(records));
        Arm();
        Owner.QueueCellRecords(_upload);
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

    private void Pack(ReadOnlySpan<CellRecord> records, string name)
    {
        for (var cell = 0; cell < records.Length; cell++)
        {
            records[cell].ThrowIfACellCannotBeDrawnFromIt(name, cell);
            _packed[cell] = PackedCellRecord.Of(records[cell]);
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
