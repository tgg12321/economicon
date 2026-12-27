// SPDX-License-Identifier: AGPL-3.0-only

using SDL;
using static SDL.SDL3;

namespace Economicon.Render;

// What the upload thread itself does: wait for a texture and a free staging block, copy the texture's next
// rows into it, and hand the chunk to the frame thread. Nothing here runs on a frame.
internal sealed unsafe partial class TextureUploads
{
    internal Action? AfterMeshChunk { get; set; }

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
            TakeWhatWasHandedOver();
            var texture = _waitingHead;
            MeshVersion? mesh;
            lock (_gate)
            {
                if (_stopping)
                {
                    return;
                }

                mesh = (_preferMesh || texture is null) && _meshes.Count > 0 ? _meshes.Peek() : null;
            }

            var block = FirstFreeBlock();
            if ((texture is null && mesh is null) || block < 0)
            {
                // Anything handed over from here on sets the event, and an event already set returns from
                // the wait at once, so a texture that arrives in this moment is still staged.
                BeforeTheUploadThreadWaits?.Invoke();
                _wake.WaitOne();
                continue;
            }

            Volatile.Write(ref _free[block], false);
            if (!TryStage(texture, mesh, block))
            {
                return;
            }

            if (mesh is not null && !mesh.Staged)
            {
                AfterMeshChunk?.Invoke();
            }

            CountWhatThisThreadAllocated();
        }
    }

    // Moves every texture handed over since the last take onto the upload thread's own queue. The handed-over
    // list holds the newest first, so walking it reverses it back into the order the textures were asked for,
    // and the batch goes on the end of what the thread is already working through. A pointer walk over the
    // links the textures carry themselves: nothing is allocated, here or on the thread that handed one over.
    private void TakeWhatWasHandedOver()
    {
        var newest = Interlocked.Exchange(ref _handedOver, null);
        if (newest is null)
        {
            return;
        }

        // The newest handed over is the last of the batch once it is reversed.
        var last = newest;
        Texture? oldestFirst = null;
        while (newest is not null)
        {
            var older = newest.TakeTheNextWaitingToUpload();
            newest.NextWaitingToUpload = oldestFirst;
            oldestFirst = newest;
            newest = older;
        }

        if (_waitingTail is null)
        {
            _waitingHead = oldestFirst;
        }
        else
        {
            _waitingTail.NextWaitingToUpload = oldestFirst;
        }

        _waitingTail = last;
    }

    // Read where no chunk is in flight on this thread, so an allocation test's two readings differ by what the
    // chunks between them allocated and by nothing else.
    private void CountWhatThisThreadAllocated() =>
        Volatile.Write(ref _allocated, GC.GetAllocatedBytesForCurrentThread());

    private bool TryStage(Texture? texture, MeshVersion? mesh, int block)
    {
        var buffer = (SDL_GPUTransferBuffer*)_blocks[block];
        var mapped = SDL_MapGPUTransferBuffer(_app.Device, buffer, cycle: false);
        if (mapped == 0)
        {
            Failed(mesh is null ? $"map a staging block for a {texture!.Width} by {texture.Height} texture"
                : "map a staging block for a mesh");
            return false;
        }

        var memory = new Span<byte>((void*)mapped, _bytesPerFrame);
        var chunk = mesh is null ? StageTexture(texture!, block, memory)
            : new Chunk(block, null, 0, 0, mesh, mesh.Stage(memory));
        SDL_UnmapGPUTransferBuffer(_app.Device, buffer);

        lock (_gate)
        {
            // Alternate whole blocks when both queues are busy. Neither a full-width texture row
            // nor a large mesh can exclude the other from the shared allowance.
            _preferMesh = mesh is null;
            if (mesh is { Staged: true })
            {
                _meshes.Dequeue();
            }
            else if (mesh is null && texture!.RowsLeftToStage == 0)
            {
                _waitingHead = texture.TakeTheNextWaitingToUpload();
                if (_waitingHead is null)
                {
                    _waitingTail = null;
                }

                Interlocked.Decrement(ref _texturesWaiting);
            }

            // Publish only after unlinking. The frame may finish the texture and start another
            // write as soon as the last chunk is visible.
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
