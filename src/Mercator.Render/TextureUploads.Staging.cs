// SPDX-License-Identifier: AGPL-3.0-only

using SDL;
using static SDL.SDL3;

namespace Mercator.Render;

// What the upload thread itself does: wait for a texture and a free staging block, copy the texture's next
// rows into it, and hand the chunk to the frame thread. Nothing here runs on a frame.
internal sealed unsafe partial class TextureUploads
{
    internal Action? AfterBufferChunk { get; set; }

    // Called when the upload thread has found nothing to do and is about to wait, so a test can hand a
    // texture over at exactly that moment and show the wake is not lost.
    internal Action? BeforeTheUploadThreadWaits { get; set; }

    // The upload thread: one texture's rows into one free block at a time, until the renderer is disposed.
    private void Stage()
    {
        lock (_gate)
        {
            CountWhatThisThreadAllocated();
            _started = true;
            Monitor.PulseAll(_gate);
        }

        while (true)
        {
            _textures.Take();
            _writes.Take();
            _buffers.Take();

            if (Volatile.Read(ref _stopping))
            {
                return;
            }

            var texture = NextTexture();
            var stream = _preferABuffer || texture is null ? _buffers.Next : null;
            var block = FirstFreeBlock();
            if ((texture is null && stream is null) || block < 0)
            {
                // Anything handed over from here on sets the event, and an event already set returns from
                // the wait at once, so a texture that arrives in this moment is still staged.
                BeforeTheUploadThreadWaits?.Invoke();
                _wake.WaitOne();
                continue;
            }

            Volatile.Write(ref _free[block], false);
            if (!TryStage(texture, stream, block))
            {
                return;
            }

            if (stream is not null && !stream.Staged)
            {
                AfterBufferChunk?.Invoke();
            }

            CountWhatThisThreadAllocated();
        }
    }

    // The texture whose rows go next: one already on screen before one arriving for the first time, and the
    // two in turn while both wait, so neither art still loading nor text that never stops changing can hold
    // the other up.
    private Texture? NextTexture() =>
        _writes.Next is { } write && !(_preferAnArrival && _textures.Next is not null) ? write : _textures.Next;

    // Counted where the last of a texture's rows was copied, and only where the copying thread is not the one
    // the frames run on: a scenario reads this where it used to read the frames' waits, so it must say where
    // the work happened and not merely that it happened (work/frame-handoff/progress.md, T6).
    private void CountTheTextureCarried()
    {
        if (Environment.CurrentManagedThreadId != Volatile.Read(ref _frameThread))
        {
            Volatile.Write(ref _carriedOffTheFrameThread, _carriedOffTheFrameThread + 1);
        }
    }

    // Read where no chunk is in flight on this thread, so an allocation test's two readings differ by what the
    // chunks between them allocated and by nothing else.
    private void CountWhatThisThreadAllocated() =>
        Volatile.Write(ref _allocated, GC.GetAllocatedBytesForCurrentThread());

    private bool TryStage(Texture? texture, BufferUpload? stream, int block)
    {
        var buffer = (SDL_GPUTransferBuffer*)_blocks[block];
        var mapped = SDL_MapGPUTransferBuffer(_app.Device, buffer, cycle: false);
        if (mapped == 0)
        {
            Failed(stream is null ? $"map a staging block for a {texture!.Width} by {texture.Height} texture"
                : "map a staging block for a mesh or a set of cell records");
            return false;
        }

        var memory = new Span<byte>((void*)mapped, _bytesPerFrame);
        var chunk = stream is null ? StageTexture(texture!, block, memory)
            : new Chunk(block, null, 0, 0, stream, stream.Stage(memory));
        SDL_UnmapGPUTransferBuffer(_app.Device, buffer);

        // Alternate whole blocks when both handoffs are busy. Neither a full-width texture row nor a large
        // mesh can exclude the other from the shared allowance.
        _preferABuffer = stream is null;
        var written = stream is null && ReferenceEquals(texture, _writes.Next);
        if (stream is null)
        {
            _preferAnArrival = written;
        }

        lock (_gate)
        {
            // Unlink and publish as one step, the unlink first: the frame may finish the texture and start
            // another write as soon as the last chunk is visible, and between the two the handoff would say
            // nothing is left to stage while no frame can carry the chunk yet (T8). No frame takes this gate.
            if (stream is { Staged: true })
            {
                _buffers.Finished(stream);
            }
            else if (stream is null && texture!.RowsLeftToStage == 0)
            {
                (written ? _writes : _textures).Finished(texture);
                CountTheTextureCarried();
            }

            _staged[_stagedNext] = chunk;
            _stagedNext = (_stagedNext + 1) % Blocks;
            Interlocked.Increment(ref _stagedCount);

            // Wakes a test waiting for this chunk (WaitUntilAChunkIsStaged); no frame ever waits here.
            Monitor.PulseAll(_gate);
        }

        return true;
    }

    private Chunk StageTexture(Texture texture, int block, Span<byte> memory)
    {
        var rows = Math.Min(texture.RowsLeftToStage, _bytesPerFrame / texture.BytesPerRow);
        var firstRow = texture.StageNextRows(memory[..(rows * texture.BytesPerRow)], rows);
        Volatile.Write(ref _threadThatStaged, Environment.CurrentManagedThreadId);
        return new Chunk(block, texture, firstRow, rows, null, default);
    }

    // The upload thread cannot throw: an exception on it would take the process down, so what SDL said is
    // left for the next frame to throw on the thread that asked for the texture.
    private void Failed(string action)
    {
        Volatile.Write(ref _failure, GpuCommands.Failure(action).Message);
        lock (_gate)
        {
            Volatile.Write(ref _stopping, true);
            Monitor.PulseAll(_gate);
        }
    }

    // The lowest block nothing is using, or -1 when a frame still holds them all.
    private int FirstFreeBlock()
    {
        for (var block = 0; block < Blocks; block++)
        {
            if (Volatile.Read(ref _free[block]))
            {
                return block;
            }
        }

        return -1;
    }
}
