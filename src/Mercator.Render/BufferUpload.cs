// SPDX-License-Identifier: AGPL-3.0-only

using SDL;

namespace Mercator.Render;

/// <summary>
/// A GPU buffer whose bytes the shared upload thread carries over as many frames as the per-frame allowance
/// needs: a mesh's vertices and indices (<see cref="MeshVersion"/>) or a surface's per-cell records
/// (<see cref="CellRecords"/>). The item carries its own place in the upload queue, so handing one over
/// allocates nothing.
/// </summary>
internal abstract class BufferUpload : IWaitingToUpload<BufferUpload>
{
    BufferUpload? IWaitingToUpload<BufferUpload>.NextWaitingToUpload { get; set; }

    /// <summary>Whether every byte has been copied into a staging block and nothing is left to stage.</summary>
    internal abstract bool Staged { get; }

    /// <summary>
    /// Whether these bytes are a mesh's own shape rather than per-cell records, which the frame report counts
    /// apart: the goal keeps the shape still while the records change (goal.md, Approach).
    /// </summary>
    internal abstract bool CarriesGeometry { get; }

    /// <summary>
    /// Copies the next bytes into the staging block and says where on the GPU they belong. Runs on the upload
    /// thread, never on a frame.
    /// </summary>
    internal abstract SDL_GPUBufferRegion Stage(Span<byte> block);

    /// <summary>Takes the bytes a finished frame has copied to the GPU.</summary>
    internal abstract void Copied(int bytes);
}
