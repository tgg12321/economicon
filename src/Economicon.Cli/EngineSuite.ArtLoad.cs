// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Economicon.Core;

namespace Economicon.Cli;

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

    // The counts the pass reports beside its times: the budget is that the frame thread never waited, and the
    // textures on the GPU say the frames really drew the load the times were measured over.
    private const string ArtLoadBlockedCountName = "frame-thread-blocked-on-the-texture-handoff";
    private const string ArtLoadOnTheGpuCountName = "textures-on-the-gpu";

    private GeneratedArt? _artFiles;
    private SpritesLoad? _artLoad;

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

    private BenchmarkScenario ArtLoadScenario() =>
        new(ArtLoadName, ArtLoadWarmUpFrames, ArtLoadMeasuredFrames, ArtLoadBudget, StartArtLoad)
        {
            // What the pass drew, what it drew it on and where its files are, so a reader can look at the art
            // the numbers beside them were measured over (goal.md, *Visibility*).
            Produced = () => FormattableString.Invariant(
                $"{ArtLoadTexturesReady} of {ArtLoadTextures} textures on the GPU over {ArtLoadFramesRun} frames on {_artLoad?.GpuBackend}, {_artLoad?.GpuDevice}, from {_artFiles?.Folder}"),

            // The last frame's own report, the times a frame waited on a load, and what each texture's decode
            // and upload took: the goal's "Load while drawing" asks the scene's JSON for all three.
            LastTickJson = ArtLoadJson,

            Counts = ArtLoadCounts,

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
        var load = new SpritesLoad(_artFiles.Ids, _artFiles.Source);
        _artLoad = load;

        return _ => load.RunTick();
    }

    private Dictionary<string, long> ArtLoadCounts() =>
        new Dictionary<string, long>(StringComparer.Ordinal)
        {
            [ArtLoadBlockedCountName] = _artLoad?.TimesAFrameBlockedOnTheTextureHandoff ?? 0,
            [ArtLoadOnTheGpuCountName] = ArtLoadTexturesReady,
        };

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
            $",\"frameThreadBlockedOnTheTextureHandoff\":{load.TimesAFrameBlockedOnTheTextureHandoff},\"textures\":["));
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
    private void DisposeEveryRenderScene()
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
