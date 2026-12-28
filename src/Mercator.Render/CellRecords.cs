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
    private bool _disposed;

    internal Renderer Owner { get; }

    /// <summary>How many cells this set holds records for; a cell number past this one has no record.</summary>
    public int Cells { get; }

    /// <summary>True once every record has reached the GPU. A lit mesh drawn from this set earlier is skipped.</summary>
    public bool IsReady { get; private set; }

    internal MeshBuffer<PackedCellRecord> Buffer { get; }

    // Which frame last counted these cells into its report, so a set two draws read from is counted once.
    internal long CountedInFrame { get; set; }

    /// <summary>Packs the records and makes the GPU buffer the upload thread carries them into.</summary>
    /// <exception cref="PlatformException">SDL could not create the GPU buffer the records travel in.</exception>
    internal CellRecords(App app, Renderer owner, ReadOnlySpan<CellRecord> records)
    {
        Owner = owner;
        Cells = records.Length;
        Buffer = new MeshBuffer<PackedCellRecord>(app, records.Length, stagedExternally: true);
        try
        {
            var packed = new PackedCellRecord[records.Length];
            for (var cell = 0; cell < records.Length; cell++)
            {
                records[cell].ThrowIfACellCannotBeDrawnFromIt(nameof(records), cell);
                packed[cell] = PackedCellRecord.Of(records[cell]);
            }

            Waiting = new CellRecordUpload(this, packed);
        }
        catch
        {
            Buffer.Dispose();
            throw;
        }
    }

    // The records still being carried to the GPU, or null once they have all arrived.
    internal CellRecordUpload? Waiting { get; private set; }

    internal void Arrived()
    {
        Waiting = null;
        IsReady = true;
    }

    internal void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    public void Dispose()
    {
        if (!IsReady && !Owner.UploadsStopped)
        {
            throw new InvalidOperationException("Run frames until the records have reached the GPU before disposing them.");
        }

        if (Owner.InFrame)
        {
            throw new InvalidOperationException("Dispose a set of cell records between frames.");
        }

        _disposed = true;
        Waiting = null;
        Buffer.Dispose();
    }
}
