// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Mercator.Core;

namespace Mercator.Cli;

/// <summary>
/// The rendering suite's second scenario, <c>art-load</c>: the sprites-load scene drawn while a hundred pack
/// textures of 1,024 by 1,024 are read, decoded and carried to the GPU (goal.md, *Performance*). Its art is
/// generated into a folder of its own before the first frame and deleted with the suite, so no image is
/// committed to the repository.
/// </summary>
public sealed partial class EngineSuite
{
    /// <summary>The scenario's full name, which <c>econ bench</c> reports it under.</summary>
    public const string ArtLoadName = $"{RenderSuiteName}:art-load";

    /// <summary>How many textures load while the scene draws (goal.md, *Performance*).</summary>
    public const int ArtLoadTextures = 100;

    /// <summary>The side of each of those textures, in texels (goal.md, *Performance*).</summary>
    public const int ArtLoadTextureSide = 1_024;

    // The counts the pass reports beside its times: the copying of every texture stayed off the frame thread,
    // and the textures on the GPU say the frames really drew the load the times were measured over.
    private const string ArtLoadCarriedOffTheFrameThreadCountName = "textures-carried-off-the-frame-thread";
    private const string ArtLoadOnTheGpuCountName = "textures-on-the-gpu";

    // Where the slow frames of the pass sat and what the runtime took from them: a measurement reports hitches
    // over the whole pass, and only these say whether a hitch belongs to the frames the art was still arriving
    // in or goes on after it, and whether a garbage collection is what it was (progress.md, T7).
    private const string ArtLoadSlowestWhileCountName = "slowest-frame-while-the-art-arrived-microseconds";
    private const string ArtLoadSlowestAfterCountName = "slowest-frame-after-the-art-arrived-microseconds";
    private const string ArtLoadFramesAfterCountName = "frames-after-the-art-arrived";
    private const string ArtLoadCollectionsCountName = "collections-of-generation-2";
    private const string ArtLoadCollectionPauseCountName = "collection-pause-microseconds";

    private GeneratedArt? _artFiles;
    private SpritesLoad? _artLoad;
    private int _artLoadCollectionsOfGeneration2;
    private TimeSpan _artLoadCollectionPause;

    /// <summary>
    /// The frames the latest pass of <c>art-load</c> drew; none until it has run.
    /// </summary>
    public long ArtLoadFramesRun => _artLoad?.FramesRun ?? 0;

    /// <summary>
    /// How many of the latest pass's textures have reached the GPU: it rises over the frames of the pass as
    /// each load arrives, and a reader waiting for the whole load to be drawn watches it.
    /// </summary>
    public int ArtLoadTexturesReady =>
        _artLoad is null ? 0 : _artLoad.ArtTextures.Count(texture => texture.IsReady);

    /// <summary>
    /// The scene the art loads over, the scenario's own unless a test asks for a smaller one: on a machine without
    /// a GPU a full-size frame takes seconds, and the art arrives over hundreds of them.
    /// </summary>
    internal (int Sprites, int Width, int Height) ArtLoadScene { get; set; } =
        (SpritesLoad.SceneSprites, SpritesLoad.SceneWidth, SpritesLoad.SceneHeight);

    private BenchmarkScenario ArtLoadScenario() =>
        new(ArtLoadName, ArtLoadWarmUpFrames, ArtLoadMeasuredFrames, ArtLoadBudget, StartArtLoad)
        {
            // A suite may measure this scene over fewer frames than its own, as the nightly does where there is
            // no GPU: it then goes on until the art it is measured under has all arrived, and never for longer
            // than the scene's own window.
            MoreMeasuredTicksNeeded = () => _artLoad!.ArtIsStillArriving,
            MostMeasuredTicks = ArtLoadMeasuredFrames,

            // What the pass drew, what it drew it on and where its files are, so a reader can look at the art
            // the numbers beside them were measured over (goal.md, *Visibility*).
            Produced = () => FormattableString.Invariant(
                $"{ArtLoadTexturesReady} of {ArtLoadTextures} textures on the GPU over {ArtLoadFramesRun} frames on {_artLoad?.GpuBackend}, {_artLoad?.GpuDevice}, from {_artFiles?.Folder}"),

            // The last frame's own report, the times a frame waited on a load, and what each texture's decode
            // and upload took: the goal's "Load while drawing" asks the scene's JSON for all three.
            LastTickJson = ArtLoadJson,

            Counts = ArtLoadCounts,

            // The garbage collector is read again as the first measured frame begins, so the counts cover the
            // frames the times were taken over and not the warm-up. It runs outside the timed region
            // (BenchmarkScenario.BeforeEachTick), so a measured frame pays nothing for it.
            BeforeEachTick = frame =>
            {
                if (frame == ArtLoadWarmUpFrames)
                {
                    ReadWhereTheGarbageCollectorStands();
                }
            },

            // The renderer's upload thread, which carries the loaded pixels to the GPU: it works through the
            // measured frames here, so its bytes are counted beside the frame thread's and the pass fails on
            // anything either of them allocates.
            AllocatedOnOtherThreads = () => _artLoad?.BytesTheUploadThreadAllocated ?? 0,

            Faults = ArtLoadFaults,

            SavePicture = path => (_artLoad ?? throw new InvalidOperationException(
                $"{ArtLoadName} has not run, so it has no frame to save as a picture.")).SavePicture(path),
        };

    // The art is generated once for the suite and the scene is built anew for every pass: generating it here
    // and not in the scene keeps the files off the two passes a measurement runs, and writing them before the
    // scene exists keeps them out of the frames (goal.md, "Load while drawing").
    private Action<long> StartArtLoad(TimeProvider time)
    {
        DisposeEveryRenderScene();
        _artFiles ??= new GeneratedArt(ArtLoadTextures, ArtLoadTextureSide);
        var load = new SpritesLoad(_artFiles.Ids, _artFiles.Source, ArtLoadScene);
        _artLoad = load;
        ReadWhereTheGarbageCollectorStands();

        return load.FrameTick(time);
    }

    // Kept as the reading to subtract from, the way the autosave scene keeps its own (AutosaveLoad).
    private void ReadWhereTheGarbageCollectorStands()
    {
        _artLoadCollectionsOfGeneration2 = GC.CollectionCount(2);
        _artLoadCollectionPause = GC.GetTotalPauseDuration();
    }

    private Dictionary<string, long> ArtLoadCounts()
    {
        _artLoad?.FinishArtTimes();
        return new Dictionary<string, long>(StringComparer.Ordinal)
        {
            [ArtLoadCarriedOffTheFrameThreadCountName] = _artLoad?.TexturesCarriedOffTheFrameThread ?? 0,
            [ArtLoadOnTheGpuCountName] = ArtLoadTexturesReady,
            [ArtLoadSlowestWhileCountName] = Microseconds(_artLoad?.SlowestFrameWhileTheArtArrived),
            [ArtLoadSlowestAfterCountName] = Microseconds(_artLoad?.SlowestFrameAfterTheArtArrived),
            [ArtLoadFramesAfterCountName] = _artLoad?.FramesAfterTheArtArrived ?? 0,
            [ArtLoadCollectionsCountName] = GC.CollectionCount(2) - _artLoadCollectionsOfGeneration2,
            [ArtLoadCollectionPauseCountName] =
                Microseconds(GC.GetTotalPauseDuration() - _artLoadCollectionPause),
        };
    }

    // Counts are whole numbers, and a frame of this scene is tens of thousands of microseconds at worst: fine
    // enough to tell a hitch from a frame that kept its budget, with nothing rounded through a double.
    private static long Microseconds(TimeSpan? span) =>
        span is { } time ? time.Ticks / TimeSpan.TicksPerMicrosecond : 0;

    // Read once after the pass and never between frames, so the string it builds costs a measured frame
    // nothing (BenchmarkScenario.LastTickJson).
    private string ArtLoadJson()
    {
        if (_artLoad is not { } load)
        {
            return "null";
        }

        var json = new StringBuilder("{\"frame\":").Append(load.LastFrameJson);
        json.Append(FormattableString.Invariant(
            $",\"texturesCarriedOffTheFrameThread\":{load.TexturesCarriedOffTheFrameThread},\"textures\":["));
        for (var texture = 0; texture < load.ArtTextures.Count; texture++)
        {
            var art = load.ArtTextures[texture];
            json.Append(texture == 0 ? string.Empty : ",").Append(FormattableString.Invariant(
                $"{{\"id\":\"{art.Id}\",\"decodeMilliseconds\":{art.DecodeTime.TotalMilliseconds:0.###},\"uploadMilliseconds\":{(art.Loaded?.UploadTime ?? TimeSpan.Zero).TotalMilliseconds:0.###}}}"));
        }

        return json.Append("]}").ToString();
    }

    // What makes the pass a failure beyond its times: a file that would not load, or textures still on their
    // way when the pass ended, either of which would mean the frames were measured without the load the
    // scenario exists to draw under (goal.md, "Load while drawing").
    private List<string> ArtLoadFaults()
    {
        var faults = new List<string>();
        if (_artLoad is not { } load)
        {
            return faults;
        }

        var failed = load.ArtTextures.Where(texture => texture.Failure is not null).ToList();
        if (failed.Count > 0)
        {
            faults.Add(FormattableString.Invariant(
                $"{failed.Count} of {ArtLoadTextures} textures could not be loaded, the first of them {failed[0].Id}: {failed[0].Failure?.Message}"));
        }

        if (ArtLoadTexturesReady < ArtLoadTextures)
        {
            faults.Add(FormattableString.Invariant(
                $"Only {ArtLoadTexturesReady} of {ArtLoadTextures} textures reached the GPU before the pass ended, so the frames after that were not measured under a load."));
        }

        return faults;
    }

    // The scene holds an App, and SDL allows one in a process at a time, so whichever of the suite's two
    // rendering scenes is alive goes before the next one starts.
    internal void DisposeEveryRenderScene()
    {
        DisposeSpritesLoad();
        _artLoad?.Dispose();
        _artLoad = null;
    }

    // The generated files outlive a pass, so the two passes of a measurement read the same art and only the
    // first pays for writing it; they end with the suite.
    private void DisposeTheGeneratedArt()
    {
        _artFiles?.Dispose();
        _artFiles = null;
    }
}
