// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Render;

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

    /// <summary>How many line segments the pass drew (<see cref="IRenderer.DrawLine"/>).</summary>
    public int LineSegmentsDrawn { get; init; }

    /// <summary>How many runs of neighbouring line segments the pass drew.</summary>
    public int LineBatches { get; init; }

    /// <summary>How many times the pass told the GPU to draw line segments.</summary>
    public int LineDrawCalls { get; init; }
}
