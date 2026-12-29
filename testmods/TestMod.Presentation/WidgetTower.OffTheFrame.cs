// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Render;

namespace TestMod.Presentation;

/// <summary>
/// The tower's walls handed over with the checking and the packing done off the thread that draws, which is
/// how a game changes a surface of hundreds of thousands of cells without the frame doing work per cell.
/// </summary>
public sealed partial class WidgetTower
{
    /// <summary>
    /// Hands the walls a new record each, checked and packed off the thread that draws. The hand-over itself
    /// counts the records and queues the work; nothing in it grows with the number of cells.
    /// <para>
    /// The engine reads <paramref name="walls"/> on another thread, so leave it alone until
    /// <see cref="IsPreparingTheRecolouring"/> clears. That is the moment it is the caller's own again: the
    /// engine draws its own copy from then on, and the next set may be written into it while this one is
    /// still being carried to the GPU.
    /// </para>
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A record for each wall was not given.</exception>
    /// <exception cref="InvalidOperationException">The last hand-over has not arrived yet.</exception>
    public void RecolourOffTheFrame(ReadOnlyMemory<CellRecord> walls) => _records.ReplaceOffTheFrame(walls);

    /// <summary>
    /// Whether the engine is still reading the walls handed to <see cref="RecolourOffTheFrame"/>.
    /// <see cref="IsRecolouring"/> stays true for the journey to the GPU after this has cleared.
    /// </summary>
    public bool IsPreparingTheRecolouring => _records.IsPreparing;

    /// <summary>
    /// Why the last hand-over was refused, naming the wall at fault, or null if none was. A wall no lit mesh
    /// can be drawn from is found off the thread that draws, where there is no call left to throw out of, so
    /// the reason waits here and the tower goes on drawing the records it already holds.
    /// </summary>
    public string? RecolouringRefused => _records.Refusal;

    /// <summary>
    /// The thread that checked and packed the last hand-over, which beside <see cref="FrameReport.FrameThread"/>
    /// says where the work per cell really ran (.claude/rules/visibility.md).
    /// </summary>
    public int RecolouringPackedOnThread => _records.ThreadThatPacked;
}
