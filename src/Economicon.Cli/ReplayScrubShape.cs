// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What one pass of the <c>replay-scrub</c> scene is a pass of: the window it draws into, the recording it
/// records and plays back, the tick it jumps to, the threads the playback's chunks run on, the size of the
/// <c>core-load</c> world under it, and the frames of the pass. The row's own shape is
/// <see cref="ReplayScrubLoad.Full"/>; a test hands in a shorter recording, an earlier tick and a smaller
/// world so the same wiring runs in the fast tier.
/// </summary>
internal sealed record ReplayScrubShape
{
    /// <summary>The width in pixels of the target the scene draws into.</summary>
    public required int Width { get; init; }

    /// <summary>The height in pixels of the target the scene draws into.</summary>
    public required int Height { get; init; }

    /// <summary>
    /// The ticks the recording holds, the world's own fill ticks among them. The run that records it advances
    /// exactly this many, so the last tick a jump may ask for is one less.
    /// </summary>
    public required int RecordingTicks { get; init; }

    /// <summary>The tick of the recording the measured jump is for.</summary>
    public required long TickJumpedTo { get; init; }

    /// <summary>
    /// The worker threads the recorded run's and the playback's ticks hand their chunks to: one pool for both,
    /// so the two tick medians of one pass are of the same threads.
    /// </summary>
    public required int Threads { get; init; }

    /// <summary>The entities the <c>core-load</c> world holds (<see cref="Economicon.Sim.CoreLoadModule"/>).</summary>
    public required int Entities { get; init; }

    /// <summary>The entities that world spawns and removes on every tick.</summary>
    public required int ChurnPerTick { get; init; }

    /// <summary>The rows of that world's field store, folded every tick.</summary>
    public required int FieldRows { get; init; }

    /// <summary>
    /// The frames of the pass before its measured window, which is where the jump is ordered: the scene reads
    /// the frame it is handed against this to know which frame is the first measured one
    /// (<see cref="Economicon.Core.BenchmarkScenario.BeforeEachTick"/>).
    /// </summary>
    public required int WarmUpFrames { get; init; }

    /// <summary>
    /// The measured frames of the pass, every one of which must be drawn while the jump is still running
    /// (<see cref="ReplayScrubLoad.Faults"/>).
    /// </summary>
    public required int MeasuredFrames { get; init; }

    /// <summary>
    /// Whether the scene draws into the visible window the acceptance asks for. Hidden by default, because a
    /// scene that draws runs offscreen (work/tool-speed-scenes/goal.md, <c>How to work here</c>).
    /// </summary>
    public bool VisibleWindow { get; init; }
}
