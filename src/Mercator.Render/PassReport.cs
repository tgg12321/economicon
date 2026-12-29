// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Mercator.Render;

/// <summary>
/// What one pass of a frame drew. Totals include sprite and mesh batches. Scene carries mesh
/// upload counts, including pending work when recording ends, before submission.
/// </summary>
/// <param name="Pass">Which pass of the frame's fixed sequence this is.</param>
/// <param name="DrawCalls">How many times the pass told the GPU to draw.</param>
/// <param name="Batches">How many compatible runs the pass drew.</param>
/// <param name="SpritesDrawn">How many sprites the pass drew.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct PassReport(RenderPass Pass, int DrawCalls, int Batches, int SpritesDrawn)
{
    public int MeshInstancesDrawn { get; init; }

    public int MeshInstancesSkipped { get; init; }

    public int MeshBatches { get; init; }

    public int MeshDrawCalls { get; init; }

    public int MeshUploadedBytes { get; init; }

    public int MeshesPending { get; init; }

    /// <summary>
    /// How many cells the record sets the pass drew lit meshes from held between them, each set counted once
    /// however many draws read it (<see cref="CellRecords"/>).
    /// </summary>
    public int CellsInRecordSets { get; init; }

    /// <summary>
    /// How many bytes of per-cell records the frame carried to the GPU, apart from the mesh shape's own
    /// <see cref="MeshUploadedBytes"/>: the goal keeps the shape still while the records change.
    /// </summary>
    public int CellRecordBytesUploaded { get; init; }

    /// <summary>
    /// How many per-cell records the thread running frames checked and packed itself during this frame,
    /// counted from the frame's start, so a replacement handed over between two frames falls to the frame
    /// after it (<see cref="CellRecords.ReplaceOffTheFrame"/>). Zero is a frame that did no work growing with
    /// the number of cells.
    /// </summary>
    public int CellRecordsCheckedOnTheFrameThread { get; init; }

    /// <summary>
    /// The managed id of the thread that checked and packed the last replacement any of this renderer's
    /// record sets took, or 0 before any records have been packed. Read beside
    /// <see cref="FrameReport.FrameThread"/>, it says whether the per-cell work ran on the thread that draws
    /// (<see cref="CellRecords.ThreadThatPacked"/> says it for one set).
    /// </summary>
    public int CellRecordsPackedOnThread { get; init; }

    /// <summary>How many line segments the pass drew (<see cref="IRenderer.DrawLine"/>).</summary>
    public int LineSegmentsDrawn { get; init; }

    /// <summary>How many runs of neighbouring line segments the pass drew.</summary>
    public int LineBatches { get; init; }

    /// <summary>How many times the pass told the GPU to draw line segments.</summary>
    public int LineDrawCalls { get; init; }

    /// <summary>
    /// What the pass cost the frame thread: beginning it, recording its draw calls and ending it. Always
    /// measured, on every frame, whether or not anything is capturing zones, because this is what a profiler
    /// screen reads to say where a frame's CPU time went (work/m5-inspector-profiler/progress.md, T7). It is
    /// CPU time and not the GPU's: how long the GPU then took over these commands is not in it. Zero for a pass
    /// that drew nothing, which is never begun.
    /// </summary>
    public TimeSpan CpuTimeToRecord { get; init; }
}
