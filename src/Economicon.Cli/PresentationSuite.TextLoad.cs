// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The presentation suite's two text scenarios: <c>text-load</c>, a frame of 20,000 glyphs drawn offscreen at
/// 2,560 by 1,440 from a filled atlas, and <c>text-load-refill</c>, the same scene over an atlas page too
/// small for it, so pages are thrown out and filled again while the frames draw and a second font is read
/// part way through the run. They sit beside the frame of input because both open a GPU device through SDL,
/// which <c>econ bench engine</c> must stay free of; the suite keeps the latest pass of each, as its other
/// scenario does.
/// </summary>
public sealed partial class PresentationSuite
{
    /// <summary>The cached scene's full name, which <c>econ bench</c> reports it under.</summary>
    public const string TextLoadName = $"{Name}:text-load";

    /// <summary>The refilling scene's full name, which <c>econ bench</c> reports it under.</summary>
    public const string TextLoadRefillName = $"{Name}:text-load-refill";

    // The scene's run length, matching engine-render's sprites-load: an odd count of measured frames puts the
    // median on the middle frame, and 1,001 is the fewest odd count at or above the thousand frames goal.md
    // asks for. Sixty warm-up frames buy the GPU's own clocks climbing to their working speed; the first of
    // them also fills the cached run's atlas with all 20,000 glyphs, which is setup and not a measured frame.
    private const int TextLoadWarmUpFrames = 60;
    private const int TextLoadMeasuredFrames = 1_001;

    /// <summary>
    /// The frame the refilling scenario reads its second font at, counted from the first warm-up frame: it
    /// has to be a measured frame, because the maximum the run is held to is a promise about the frame a
    /// font load lands in (goal.md, *Performance*), and far enough from the last that the rest of the run
    /// draws with both fonts.
    /// </summary>
    public const int TextLoadRefillSecondFontFrame = TextLoadWarmUpFrames + 100;

    // The text scene's budget: a median of 2 ms, a 99th percentile of 6.9 ms - design section 9's frame at
    // 144 fps - and a maximum of 13.9 ms, twice that frame (goal.md, *Performance*). A frame is measured
    // where the GPU reports it finished (work/m4-render-core/progress.md, T5), so these are frame time and
    // not CPU time. The median is provisional and may be tightened from a measurement, never loosened; the
    // other two are design section 9's own and were never provisional. The refilling run is held to the same
    // three, because the epic's *Done when* says a full refill and a font load cause no frame over 13.9 ms.
    private static readonly TickBudget TextLoadBudget = new(
        Median: TimeSpan.FromMilliseconds(2),
        Percentile99: TimeSpan.FromMilliseconds(6.9),
        Maximum: TimeSpan.FromMilliseconds(13.9));

    private TextLoad? _textLoad;

    /// <summary>
    /// The frames the latest pass of a text scenario drew; none until one has run. A pass that skipped a
    /// frame or ran one twice reaches another number, so the count says which frames really ran.
    /// </summary>
    public long TextLoadFramesRun => _textLoad?.FramesRun ?? 0;

    /// <summary>
    /// The glyphs the frames of the latest pass of a text scenario reported drawn, which is the scene's own
    /// count a frame; zero until one has run. A frame that skipped a glyph still waiting for the atlas would
    /// leave it short.
    /// </summary>
    public long TextLoadGlyphsDrawn => _textLoad?.GlyphsDrawn ?? 0;

    private BenchmarkScenario TextLoadScenario() =>
        new(TextLoadName, TextLoadWarmUpFrames, TextLoadMeasuredFrames, TextLoadBudget, StartTextLoad)
        {
            Produced = ProducedByTheTextScene,

            // The last frame's own report and the text fields beside it: the frame's passes, batches, sprites
            // and target size, and the glyphs drawn, the glyphs still waiting and the atlas's own statistics
            // (goal.md, *Visibility*).
            LastTickJson = () => _textLoad?.LastFrameJson ?? "null",

            // The threads the frame hands work to: the renderer's upload thread and the thread glyphs are
            // rasterized on. Every glyph of this run is in the atlas before the first measured frame, so a
            // measured frame should leave both where they were; counted all the same, because no thread can
            // read another's byte count and a frame that started a rasterizing pass would allocate unseen.
            AllocatedOnOtherThreads = () => _textLoad?.BytesTheOtherThreadsAllocated ?? 0,

            // `econ bench presentation --pictures <folder>` asks here: the pages of the atlas the pass filled,
            // as pictures to open (goal.md, *Visibility*). Written on the thread glyphs are rasterized on,
            // after the pass, so no measured frame pays for them.
            WritePictures = WriteTheAtlasPages,
        };

    private BenchmarkScenario TextLoadRefillScenario() =>
        new(
            TextLoadRefillName, TextLoadWarmUpFrames, TextLoadMeasuredFrames, TextLoadBudget,
            StartTextLoadRefill)
        {
            Produced = ProducedByTheTextScene,
            LastTickJson = () => _textLoad?.LastFrameJson ?? "null",
            AllocatedOnOtherThreads = () => _textLoad?.BytesTheOtherThreadsAllocated ?? 0,

            // This run rasterizes a thrashing atlas and reads a font file while its frames draw, which
            // allocates by definition, so those threads' bytes are reported and no rule judges them (docs,
            // design section 4.2). The frame thread is judged all the same, at zero: no scenario-wide
            // allowance may exempt it (goal.md, *Loading and refill remain inside the measured proof*), and
            // a refill the frames draw through is exactly where a byte would hide.
            MayAllocate = true,
            TickThreadMustAllocateNothing = true,

            // The one promise about this pass that no rule above it can check: a frame that drew nothing is
            // far faster than one that drew the scene, so an empty pass reads as a fast one and sails under
            // every budget and every stored row. The scene fills its atlas before its first frame now, and
            // this says so when it did not (work/speed-test-isolation/progress.md, T10).
            Faults = TheRefillRunsFaults,
            WritePictures = WriteTheAtlasPages,
        };

    private IReadOnlyList<string> TheRefillRunsFaults() =>
        TextLoadGlyphsDrawn > 0
            ? []
            : [$"The refilling text scene drew no glyphs: {ProducedByTheTextScene()}."];

    // The pictures of the latest pass's atlas, which is the only atlas this suite has: a scenario is asked
    // for them after its own pass and before the next one starts (BenchCommand).
    private void WriteTheAtlasPages(string folder) => _textLoad?.WriteAtlasPages(folder);

    // What the pass drew and what it drew it on: the count says which frames really ran, and the backend and
    // the GPU say which of the three backends the numbers beside them were measured on (goal.md,
    // *Visibility*). The fonts read say the refilling run's second font arrived while its frames drew.
    private string ProducedByTheTextScene() =>
        _textLoad is { } load
            ? FormattableString.Invariant(
                $"{load.GlyphsDrawn} glyphs over {load.FramesRun} frames from {load.FontsRead} fonts on {load.GpuBackend}, {load.GpuDevice}")
            : "no pass";

    // A scene of its own for every start, as the suite's frame of input has. The pass before it goes first
    // and not after: it owns an App, and SDL allows one in a process at a time.
    private Action<long> StartTextLoad(TimeProvider time)
    {
        ReleaseTheLatestPass();
        var load = TextLoad.Cached(TextLoad.SceneWidth, TextLoad.SceneHeight);
        _textLoad = load;

        return load.FrameTick(time);
    }

    private Action<long> StartTextLoadRefill(TimeProvider time)
    {
        ReleaseTheLatestPass();
        var load = TextLoad.Refilling(
            TextLoad.SceneWidth, TextLoad.SceneHeight, TextLoadRefillSecondFontFrame);
        _textLoad = load;

        return load.FrameTick(time);
    }

    // The last pass holds an App, a GPU device, the atlas's textures and the thread glyphs are rasterized on,
    // which all end with the suite.
    private void DisposeTextLoad()
    {
        _textLoad?.Dispose();
        _textLoad = null;
    }
}
