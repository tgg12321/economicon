// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Render;

namespace Economicon.Cli;

/// <summary>
/// The shape one pass of <see cref="MomentReportLoad"/> runs at: the window it draws into, the size of the
/// grid the report's save copies, whether that window is the visible one the acceptance asks for, and the
/// folder the reports are written under. The measured row runs at the goal's own numbers
/// (<see cref="MomentReportLoad.Full"/>); a test runs the same scene over a smaller grid and a folder of its
/// own.
/// </summary>
internal sealed record MomentReportShape
{
    /// <summary>The width of the window the scene draws into, in pixels.</summary>
    public required int Width { get; init; }

    /// <summary>The height of the window the scene draws into, in pixels.</summary>
    public required int Height { get; init; }

    /// <summary>The width of the grid the report's save copies, in cells.</summary>
    public required int GridWidth { get; init; }

    /// <summary>The height of the grid the report's save copies, in cells.</summary>
    public required int GridHeight { get; init; }

    /// <summary>
    /// Whether the window is shown. False by default, because a scene that draws runs offscreen; the
    /// acceptance's own visible run asks for it on the command line (goal.md, <c>How to work here</c>).
    /// </summary>
    public bool VisibleWindow { get; init; }

    /// <summary>
    /// The folder the pass's reports are collected into. The run's own housekeeping keeps the newest of them
    /// and removes the rest, as it does for a game's (<c>Economicon.Reports.ReportsInTheFolder</c>).
    /// </summary>
    public required string ReportsFolder { get; init; }

    /// <summary>
    /// The frames the scene draws before the flow begins, so the flow runs inside the measured window. The
    /// row's own is <see cref="MomentReportLoad.Warmup"/>; a test asks for a few, because on a machine
    /// without a GPU one frame of this scene takes tens of milliseconds.
    /// </summary>
    public int WarmUpFrames { get; init; } = MomentReportLoad.Warmup;

    /// <summary>
    /// The measured frames that run before the first press, which are the only ones that measure the warmed
    /// idle report path. The row runs <see cref="MomentReportLoad.FramesBeforeTheFirstPress"/> of them; a test
    /// runs a few, because on a machine without a GPU one frame of this scene takes tens of milliseconds.
    /// </summary>
    public int FramesBeforeTheFirstPress { get; init; } = MomentReportLoad.FramesBeforeTheFirstPress;

    /// <summary>
    /// The frames the hold counts before it lets the held report's background completion go. The row waits
    /// for enough that the count is evidence; a test waits for a few, for the warm-up's reason.
    /// </summary>
    public int FramesTheHoldWaitsFor { get; init; } = MomentReportLoad.FramesTheHoldWaitsFor;

    /// <summary>How many frames the scene leaves in flight on the GPU.</summary>
    public int FramesInFlight { get; init; } = RendererSettings.DefaultFramesInFlight;

    /// <summary>The cells of the grid a report's save copies, one row each.</summary>
    public int GridCells => this.GridWidth * this.GridHeight;
}
