// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Host;

/// <summary>
/// Why one frame took longer than the budget it was judged against, so a late frame says why instead of
/// leaving a reader to guess (work/even-frames/goal.md, <i>A late frame says why</i>). Exactly one of these
/// is true of a frame, and <see cref="FrameNumbers.WhyItWasLate"/> says which from the frame's own numbers.
/// </summary>
public enum LateFrameCause
{
    /// <summary>The frame stayed inside its budget, so there is nothing to explain.</summary>
    NotLate,

    /// <summary>
    /// The frame thread's own work went over the budget with nothing outside the engine to account for it:
    /// the engine drew too slowly, and it is the engine's to fix.
    /// </summary>
    TheEnginesOwnWork,

    /// <summary>
    /// The frame was late only because it blocked on the window's next image or on an earlier frame the GPU
    /// had not finished (<see cref="FrameNumbers.WaitedForTheWindowsNextImage"/> and
    /// <see cref="FrameNumbers.WaitedForAFrameInFlight"/>): the display's own pacing, not engine work.
    /// </summary>
    WaitingForTheScreen,

    /// <summary>The runtime stopped the frame thread to collect, and that pause is what took it over.</summary>
    ACollectionByTheRuntime,

    /// <summary>
    /// The operating system did not run the frame thread for much of the frame: the thread was ready and
    /// something else on the PC held the processor.
    /// </summary>
    NoProcessorForTheThread,

    /// <summary>
    /// The frame went over and none of the causes above accounts for it, which is what a platform that
    /// cannot say how much processor time the frame thread was given always reads as. Named rather than
    /// guessed, so a run never blames the engine for time it cannot see.
    /// </summary>
    NotExplained,
}
