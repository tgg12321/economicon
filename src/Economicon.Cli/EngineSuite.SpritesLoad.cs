// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The engine's rendering suite, <c>engine-render</c>, and its one scenario <c>sprites-load</c>: a frame of
/// 100,000 moving sprites drawn offscreen at 2,560 by 1,440. A suite of its own because a pass of it needs a
/// GPU and takes seconds a frame at a time, where every other scenario the engine brings is a tick of the
/// simulation on the processor alone (work/m4-render-core/questions.md, A5).
/// </summary>
public sealed partial class EngineSuite
{
    /// <summary>
    /// The rendering suite's name: the pack part of the scenario below, as <see cref="Name"/> is of the
    /// others. <c>econ bench engine-render</c> runs it.
    /// </summary>
    public const string RenderSuiteName = "engine-render";

    /// <summary>The scenario's full name, which <c>econ bench</c> reports it under.</summary>
    public const string SpritesLoadName = $"{RenderSuiteName}:sprites-load";

    private SpritesLoad? _spritesLoad;

    /// <summary>
    /// The frames the latest pass of <c>sprites-load</c> drew; none until it has run. A pass that skipped a
    /// frame or ran one twice reaches another number, so the count says which frames really ran.
    /// </summary>
    public long SpritesLoadFramesRun => _spritesLoad?.FramesRun ?? 0;

    /// <summary>
    /// The sprites the frames of the latest pass of <c>sprites-load</c> reported drawn, which is the scene's
    /// own count a frame; zero until it has run. A frame that skipped a sprite for a texture still on its way
    /// to the GPU would leave it short.
    /// </summary>
    public long SpritesLoadSpritesDrawn => _spritesLoad?.SpritesDrawn ?? 0;

    private BenchmarkScenario SpritesLoadScenario() =>
        new(SpritesLoadName, SpritesLoadWarmUpFrames, SpritesLoadMeasuredFrames, SpritesLoadBudget,
            StartSpritesLoad)
        {
            // What the pass drew and what it drew it on: the count says which frames really ran, and the
            // backend and the GPU say which of the three backends the numbers beside them were measured on,
            // which is what a reader comparing two machines came for (goal.md, *Visibility*).
            Produced = () => FormattableString.Invariant(
                $"{SpritesLoadSpritesDrawn} sprites over {SpritesLoadFramesRun} frames on {_spritesLoad?.GpuBackend}, {_spritesLoad?.GpuDevice}"),

            // The last frame's own report, which a reader of econ's JSON gets as a nested object: the passes
            // in the order they ran, the draw calls, the batches, the sprites drawn and skipped, the target's
            // pixel size, the frame time and the CPU time to submit (goal.md, *Visibility*).
            LastTickJson = () => _spritesLoad?.LastFrameJson ?? "null",

            // A single last submission can miss overlap seen earlier in the pass.
            Counts = () => new Dictionary<string, long>(StringComparer.Ordinal)
            {
                ["peak-unfinished-frames"] = _spritesLoad?.PeakUnfinishedFrames ?? 0,
            },

            // The renderer's upload thread, which carries textures' pixels to the GPU. The scene's textures
            // are all on the GPU before the first frame, so a measured frame should leave this at nothing;
            // counted all the same, because no thread can read another's byte count and a frame that started
            // an upload would otherwise allocate unseen.
            AllocatedOnOtherThreads = () => _spritesLoad?.BytesTheUploadThreadAllocated ?? 0,

            // econ bench --pictures: the frame the pass last drew, saved as a PNG so a reader can look at
            // what the numbers beside it were measured on. Asked for before a pass has run, it refuses
            // rather than writing a picture of a scene that does not exist.
            SavePicture = path => (_spritesLoad ?? throw new InvalidOperationException(
                $"{SpritesLoadName} has not run, so it has no frame to save as a picture.")).SavePicture(path),
        };

    // A pass of its own for every start, as the suite's other scenarios have. The pass before it goes first
    // and not after: it owns an App, and SDL allows one in a process at a time.
    private Action<long> StartSpritesLoad(TimeProvider time)
    {
        DisposeEveryRenderScene();
        var load = new SpritesLoad();
        _spritesLoad = load;

        return load.FrameTick(time);
    }

    // The last pass holds an App, a GPU device and the scene's textures, which end with the suite.
    private void DisposeSpritesLoad()
    {
        _spritesLoad?.Dispose();
        _spritesLoad = null;
    }
}
