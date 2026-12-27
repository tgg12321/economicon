// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli.Tests;

// A GPU that submits when the pass draws and finishes when the test says so. Every frame's interval is
// its own number in microseconds unless the test says otherwise, so a measured time names its frame, and
// every count on the evidence is a multiple of the frame number for the same reason.
internal sealed class FakeFrames
{
    private long _submitted;

    internal long Completed { get; set; }

    internal int Drains { get; private set; }

    // Room for every frame any test here draws, so the list never grows while a test is counting the bytes
    // a frame allocates: what an allocation test measures must be the pass's own.
    internal List<long> Read { get; } = new(256);

    internal Func<long, TimeSpan> IntervalOf { get; init; } = frame => TimeSpan.FromMicroseconds(frame);

    // The two waits the renderer puts inside a frame, which a test about the engine's own frame sets: no
    // wait at all unless it says so (FrameEvidence.CpuFrameLessItsWaits).
    internal TimeSpan WaitedForAFrameInFlight { get; init; }

    internal TimeSpan WaitedForTheWindowsNextImage { get; init; }

    // The span the frame spent inside its submission, which a visible window's pacing lands in whenever the
    // renderer's own wait for a slot did not absorb it (FrameEvidence.CpuFrameLessItsWaits).
    internal TimeSpan SpentInsideTheSubmission { get; init; }

    internal FramePass Pass(TimeProvider time, Action? beforeTheFrame = null) =>
        new(
            () =>
            {
                beforeTheFrame?.Invoke();
                _submitted++;
            },
            () => new FrameEvidence(
                _submitted,
                _submitted * 10,
                TimeSpan.FromMicroseconds(1),
                default,
                DrawCalls: (int)_submitted,
                SpritesDrawn: (int)_submitted * 2,
                MeshInstancesDrawn: (int)_submitted * 3)
            {
                WaitedForAFrameInFlight = this.WaitedForAFrameInFlight,
                WaitedForTheWindowsNextImage = this.WaitedForTheWindowsNextImage,
                SpentInsideTheSubmission = this.SpentInsideTheSubmission,
            },
            () => Completed,
            frame =>
            {
                Read.Add(frame);
                return IntervalOf(frame);
            },
            () =>
            {
                Drains++;
                Completed = _submitted;
            },
            time);
}
