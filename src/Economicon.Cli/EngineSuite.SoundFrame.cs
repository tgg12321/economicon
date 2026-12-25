// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The suite's sound scenario, <c>engine:sound-frame</c>, and the pass it runs. In a file of its own because
/// it is the one scenario of the suite that writes a pack holding a sound file and keeps a decoder reading
/// it across its pass (work/engine-audio/progress.md, T8).
/// </summary>
public sealed partial class EngineSuite
{
    // Measured ticks enough that a stray allocation of a few bytes cannot hide in the count and the median
    // sits on a tick of its own. 2,048 blocks is about 22 seconds of sound, so the track has looped its file
    // and been read ahead many times over by the end of a pass.
    private const int SoundFrameWarmUpTicks = 256;
    private const int SoundFrameMeasuredTicks = 2_048;

    // The goal's own budget for the frame thread's share of 64 sounds and a music track: a median of 0.1 ms,
    // a seventieth of the 6.9 ms frame a game at 144 fps has (goal.md of engine-audio, *Performance*;
    // design section 9). The 99th percentile is left at half that frame and the slowest block at the frame
    // itself: a block that cost a whole frame is a hitch whatever the machine was doing. These are the goal's
    // provisional numbers and no measurement of any machine; T10 records the first baseline on the owner's PC
    // and may tighten them. A provisional budget is tightened from a measurement and never loosened.
    private static readonly TickBudget SoundFrameBudget = new(
        Median: TimeSpan.FromMilliseconds(0.1),
        Percentile99: TimeSpan.FromMilliseconds(3.45),
        Maximum: TimeSpan.FromMilliseconds(6.9));

    private SoundFrameLoad? _soundFrame;

    /// <summary>The voices every tick of the sound scenario mixes: the goal's sounds and its music track.</summary>
    public static int SoundFrameVoices => SoundFrameLoad.Sounds + SoundFrameLoad.MusicTracks;

    private BenchmarkScenario SoundFrameScenario() =>
        new($"{Name}:sound-frame", SoundFrameWarmUpTicks, SoundFrameMeasuredTicks, SoundFrameBudget,
            StartSoundFrame)
        {
            // What the pass really mixed, so a row of times is read beside the voices that made them and
            // beside whether the decoder kept up (.claude/rules/visibility.md).
            Produced = () => _soundFrame?.Report() ?? "no pass",
            Faults = () => _soundFrame?.Faults ?? [],
        };

    // The latest pass's own track and packs, closed with the suite. Its own method, as the other scenarios
    // that hold a file open have, so the suite's one Dispose stays inside the branch count the build allows.
    private void DisposeSoundFrame()
    {
        _soundFrame?.Dispose();
        _soundFrame = null;
    }

    // A pass of its own for every start, as the suite's other scenarios have: the pack, the content load, the
    // voices and the track are made here, so a tick only mixes. The pass before it is disposed, because each
    // holds its track's file open; the last pass goes on dispose.
    private Action<long> StartSoundFrame(TimeProvider time)
    {
        var load = new SoundFrameLoad(Path.Combine(Path.GetTempPath(), SoundFrameLoad.FolderPrefix));
        _soundFrame?.Dispose();
        _soundFrame = load;

        return _ => load.RunTick();
    }
}
