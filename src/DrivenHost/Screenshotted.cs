// SPDX-License-Identifier: AGPL-3.0-only

// A composition root's own control wiring, compiled into every program that serves a game host: the smoke
// program and the sample both include this folder (their .csproj files link it), so there is one copy of the
// logic and no assembly between them. An engine library cannot hold it - a presentation project reaches no
// project that writes sim state (PresentationArchitectureTests), and the serve needs Economicon.Session -
// so the programs that compose both are where it lives (work/m4-control-screenshots/progress.md, T9).

using Economicon.Render;

namespace Economicon.DrivenHost;

/// <summary>
/// What one screenshot of a hosted run became, as the client that asked for it is told: the picture, the
/// frame it holds, the tick that frame showed, and what taking it cost the run.
/// </summary>
/// <param name="Picture">The file written, with the pixel size the capture reported.</param>
/// <param name="Frame">The submitted frame the picture holds.</param>
/// <param name="ShownTick">The publication tick the picture shows, or null where no view drew one.</param>
/// <param name="Took">
/// From the request being accepted to the picture's file being closed. Measured by the run and not by its
/// client, whose own clock would hold the network and its waiting too, and a second is what a 2560x1440
/// picture has on the owner's PC (work/m4-control-screenshots/goal.md).
/// </param>
/// <param name="LongestFrame">
/// The longest GPU completion interval among the frames the run finished while the picture was being
/// written, which is what says a capture did not stall the drawing. The first of those intervals began just
/// before the request was accepted, so a capture is charged with a little more than its own time, never less.
/// </param>
/// <param name="FramesTimed">How many completion intervals <paramref name="LongestFrame"/> is the longest of.</param>
/// <param name="FramesUntimed">
/// Completions whose interval could not be read, the renderer keeping only its last
/// <see cref="Economicon.Host.GameHost.FramesInFlight"/> of them. Zero in an ordinary run, where every frame
/// the run draws reads what has completed; a number here says the frame evidence has a hole in it rather than
/// letting one pass unseen.
/// </param>
internal readonly record struct Screenshotted(
    CapturedFrame Picture,
    long Frame,
    long? ShownTick,
    TimeSpan Took,
    TimeSpan LongestFrame,
    int FramesTimed,
    int FramesUntimed);
