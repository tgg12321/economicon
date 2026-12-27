// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Render;

namespace Economicon.Cli;

/// <summary>
/// What one submitted frame drew and cost on the CPU, kept from its submission until its own GPU completion
/// is observed, so a completion is never reported with a later frame's numbers. The GPU finishes a frame well
/// after the CPU has moved on and a measuring pass never waits for its own submission, so by the time a
/// completion arrives the renderer's report holds a newer frame (<see cref="FramePass"/>).
/// </summary>
/// <param name="SubmittedFrame">The one-based submission this evidence belongs to.</param>
/// <param name="ShownTick">The publication tick the frame drew, or null where the pass runs no session.</param>
/// <param name="CpuTimeToSubmit">
/// The renderer's own part of the frame: the start of <c>IRenderer.BeginFrame</c> until the GPU had the
/// commands (<see cref="Render.FrameReport.CpuTimeToSubmit"/>).
/// </param>
/// <param name="CpuFrameTime">
/// The whole CPU frame, which the pass times itself: everything the tick does, including the pump, the input
/// state and the published rows a view reads before <c>IRenderer.BeginFrame</c>. A source of evidence leaves
/// it at zero and <see cref="FramePass"/> fills it in, because the pass is what holds the frame's clock.
/// </param>
/// <param name="DrawCalls">How many times the frame told the GPU to draw.</param>
/// <param name="SpritesDrawn">How many sprites the frame drew, glyphs among them.</param>
/// <param name="MeshInstancesDrawn">How many mesh instances the frame drew.</param>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct FrameEvidence(
    long SubmittedFrame,
    long? ShownTick,
    TimeSpan CpuTimeToSubmit,
    TimeSpan CpuFrameTime,
    int DrawCalls,
    int SpritesDrawn,
    int MeshInstancesDrawn)
{
    /// <summary>
    /// How much of <see cref="CpuFrameTime"/> the frame spent blocked at its start waiting for the oldest
    /// frame in flight to complete (<see cref="Render.FrameReport.WaitedForAFrameInFlight"/>). It is the
    /// GPU's time inside the CPU's frame, so a pass that judges the CPU frame takes it out
    /// (<see cref="CpuFrameLessItsWaits"/>).
    /// </summary>
    public TimeSpan WaitedForAFrameInFlight { get; init; }

    /// <summary>
    /// How much of <see cref="CpuFrameTime"/> the frame spent blocked inside its submission waiting for the
    /// window to hand it the next image to show
    /// (<see cref="Render.FrameReport.WaitedForTheWindowsNextImage"/>). It is the display's own pacing inside
    /// the CPU's frame, so a pass that judges the CPU frame takes it out as it does the GPU's
    /// (<see cref="CpuFrameLessItsWaits"/>). Zero for a frame drawn into an offscreen target, which is every
    /// frame of a hidden scene.
    /// </summary>
    public TimeSpan WaitedForTheWindowsNextImage { get; init; }

    /// <summary>
    /// How much of <see cref="CpuFrameTime"/> went inside the frame's own submission, where SDL shows a
    /// window's picture (<see cref="Render.FrameReport.SpentInsideTheSubmission"/>). A window's pacing blocks
    /// there on every frame that found its slot free, so a pass that judges the CPU frame takes it out as it
    /// does the two waits (<see cref="CpuFrameLessItsWaits"/>).
    /// </summary>
    public TimeSpan SpentInsideTheSubmission { get; init; }

    /// <summary>
    /// The CPU frame with everything it spent on the display taken out of it: what the frame itself cost the
    /// CPU, whatever the driver underneath took to finish the frame before it, whatever the display took to
    /// hand it an image, and whatever its submission held it for, which is where a window's pacing blocks
    /// when the two waits found nothing to wait on. Never below zero, because the spans come from separate
    /// clocks and each is a part of the frame, not a span measured beside it.
    /// </summary>
    public TimeSpan CpuFrameLessItsWaits =>
        CpuFrameTime > this.ItsWaits ? CpuFrameTime - this.ItsWaits : TimeSpan.Zero;

    private TimeSpan ItsWaits =>
        WaitedForAFrameInFlight + WaitedForTheWindowsNextImage + SpentInsideTheSubmission;

    /// <summary>
    /// The frame the renderer's report holds, as the scene that drew it submitted it: every number a frame
    /// carries comes from that one report, both waits among them, so no scene can build its evidence without
    /// the waits a pass judging the CPU frame takes out (<see cref="CpuFrameLessItsWaits"/>).
    /// <see cref="CpuFrameTime"/> is the pass's to fill, because the pass holds the frame's clock.
    /// </summary>
    /// <param name="report">The renderer's report, read straight after the frame it describes was submitted.</param>
    /// <param name="shownTick">The publication tick the frame drew, or null where the scene runs no session.</param>
    internal static FrameEvidence Of(FrameReport report, long? shownTick)
    {
        ArgumentNullException.ThrowIfNull(report);

        return new FrameEvidence(
            report.SubmittedFrame,
            shownTick,
            report.CpuTimeToSubmit,
            CpuFrameTime: default,
            report.DrawCalls,
            report.SpritesDrawn,
            report.MeshInstancesDrawn)
        {
            WaitedForAFrameInFlight = report.WaitedForAFrameInFlight,
            WaitedForTheWindowsNextImage = report.WaitedForTheWindowsNextImage,
            SpentInsideTheSubmission = report.SpentInsideTheSubmission,
        };
    }
}
