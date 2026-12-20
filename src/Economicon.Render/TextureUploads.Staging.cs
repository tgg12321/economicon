// SPDX-License-Identifier: AGPL-3.0-only

using SDL;
using static SDL.SDL3;

namespace Economicon.Render;

// What the upload thread itself does: wait for a texture and a free staging block, copy the texture's next
// rows into it, and hand the chunk to the frame thread. Nothing here runs on a frame.
internal sealed unsafe partial class TextureUploads
{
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
            Texture? texture;
            int block;
            lock (_gate)
            {
                if (_stopping)
                {
                    return;
                }

                texture = _waitingHead;
                block = FirstFreeBlock();
            }

            if (texture is null || block < 0)
            {
                _wake.WaitOne();
                continue;
            }

            Volatile.Write(ref _free[block], false);
            if (!TryStage(texture, block))
            {
                return;
            }

            CountWhatThisThreadAllocated();
        }
    }

    // Read where no chunk is in flight on this thread, so an allocation test's two readings differ by what the
    // chunks between them allocated and by nothing else.
    private void CountWhatThisThreadAllocated() =>
        Volatile.Write(ref _allocated, GC.GetAllocatedBytesForCurrentThread());

    private bool TryStage(Texture texture, int block)
    {
        var buffer = (SDL_GPUTransferBuffer*)_blocks[block];
        var rows = Math.Min(texture.RowsLeftToStage, _bytesPerFrame / texture.BytesPerRow);
        var mapped = SDL_MapGPUTransferBuffer(_app.Device, buffer, cycle: false);
        if (mapped == 0)
        {
            Failed($"map a staging block for a {texture.Width} by {texture.Height} texture");
            return false;
        }

        var firstRow = texture.StageNextRows(new Span<byte>((void*)mapped, rows * texture.BytesPerRow), rows);
        Volatile.Write(ref _threadThatStaged, Environment.CurrentManagedThreadId);

        // SDL wants a transfer buffer unmapped before a copy of it is recorded, so this is where the block
        // passes to the frame thread.
        SDL_UnmapGPUTransferBuffer(_app.Device, buffer);

        lock (_gate)
        {
            if (texture.RowsLeftToStage == 0)
            {
                _waitingHead = texture.TakeTheNextWaitingToUpload();
                if (_waitingHead is null)
                {
                    _waitingTail = null;
                }
            }

            // Publish only after unlinking. The frame may finish the texture and start another
            // write as soon as the last chunk is visible.
            _staged[_stagedNext] = new Chunk(texture, block, firstRow, rows);
            _stagedNext = (_stagedNext + 1) % Blocks;
            Interlocked.Increment(ref _stagedCount);

            // Wakes a test waiting for this chunk (WaitUntilAChunkIsStaged); no frame ever waits here.
            Monitor.PulseAll(_gate);
        }

        return true;
    }

    // The upload thread cannot throw: an exception on it would take the process down, so what SDL said is
    // left for the next frame to throw on the thread that asked for the texture.
    private void Failed(string action)
    {
        Volatile.Write(ref _failure, GpuCommands.Failure(action).Message);
        lock (_gate)
        {
            _stopping = true;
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
