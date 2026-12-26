// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Economicon.Testing;
using Economicon.UI;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using SampleScreen.Presentation;
using SampleScreen.Run;
using SampleScreenPack;

namespace Economicon.Quality.Tests;

/// <summary>
/// The screen the sample mod brings, as whoever runs the sample screen reaches it: both halves of the
/// committed mod built the way a modder builds them, both of its packs loaded beside the sample screen's own,
/// its screen opened through the bindings the mod handed over, and the table on it showing the store the
/// mod's own system fills (work/m6-sample-mod/goal.md, <i>Screen</i>). Everything here runs with no graphics
/// at all - no window, no device and no frame - so the screen an agent drives is the screen the picture is of
/// (.claude/rules/visibility.md).
/// </summary>
// Slow because both packs it loads are built from the packed feed.
[Category("Slow")]
[NonParallelizable]
public class SampleCodeModScreenTests
{
    /// <summary>The screen the mod brings, as its own layout file declares it.</summary>
    private const string TheModsScreen = "sample.code:tally";

    /// <summary>The button the mod adds to the sample's own screen to open that one.</summary>
    private const string TheWayIn = "sample.code:to-tally";

    /// <summary>The table on the mod's screen that shows its store.</summary>
    private const string TheParts = "sample.code:parts";

    /// <summary>The way back off the mod's screen, onto the sample's own.</summary>
    private const string TheWayBack = "sample.code:tally-back";

    /// <summary>The heading the mod's screen says, worded in its own pack's wordings.</summary>
    private const string TheHeading = "sample.code:tally-heading";

    /// <summary>The table of the sample's own screen, which is the widest thing a frame of it writes.</summary>
    private const string TheSamplesTable = "samplescreen:entries";

    /// <summary>And its chart, which the mod's own screen has none of.</summary>
    private const string TheSamplesChart = "samplescreen:spread";

    /// <summary>
    /// What each of the mod's defs says its row starts at and what one tick adds to it, as the mod's own def
    /// file writes them: a table showing anything else is not showing the store this mod's defs built.
    /// </summary>
    private static readonly (long Start, long Step)[] ThePartsTallied = [(0, 3), (10, 5)];

    /// <summary>
    /// Frames before the bytes are counted, enough for every buffer on the frame path to have grown: the
    /// mod's own table and its rows, the glyphs of its cells, and the chart's points on the screen beside it.
    /// </summary>
    private const int WarmUpFrames = 16;

    private const int MeasuredFrames = 8;

    /// <summary>
    /// How wide and tall the screen is laid out here. The mod's panel is written at 960 by 1080, so this
    /// holds the whole of it and of the sample's own screen beside it.
    /// </summary>
    private const int Width = 1920;
    private const int Height = 1080;

    private ScratchFolder _folder = null!;

    /// <summary>
    /// Builds both committed halves of the mod in a folder of a modder's own, once for every case below:
    /// what they load is the two packs that build laid out, exactly as a player would install them.
    /// </summary>
    [OneTimeSetUp]
    public async Task BuildBothHalvesOfTheCommittedModAsync()
    {
        _folder = ScratchFolder.CreateOutsideTheRepository();
        var build = await SampleCodeModBuild.BothHalvesInAsync(_folder);
        Assert.That(build.ExitCode, Is.Zero, build.Output);
    }

    [OneTimeTearDown]
    public void RemoveWhatTheBuildWrote() => _folder.Dispose();

    /// <summary>
    /// The mod's screen as whoever runs the sample reaches it: the sample opens on its own screen, the button
    /// the mod added to it opens the mod's, and the table there shows the store the mod's own system fills,
    /// growing by the step each part's own def names. The bug this catches is a mod's screen that opens empty
    /// - bindings of a view model nothing fills, or a publication nothing subscribed to.
    /// </summary>
    [Test]
    public void Screen_OfTheModReachedFromTheSampleScreen_ShowsTheStoreItsSimulationSideFills()
    {
        using var sample = new SampleScreenWithTheMod(_folder);

        var opened = sample.View.Click(TheWayIn, atMilliseconds: 0);
        sample.LayOut();
        var first = sample.ThePartsShown();
        sample.PlayOn();
        var later = sample.ThePartsShown();

        Assert.Multiple(() =>
        {
            Assert.That(opened, Is.EqualTo(InputRefusal.None), "the mod's own button on the sample's screen");
            Assert.That(sample.View.Screen?.ToString(), Is.EqualTo(TheModsScreen));
            Assert.That(first, Has.Length.EqualTo(ThePartsTallied.Length), "a row for each of the mod's parts");
            Assert.That(
                first.Select(part => part.Step),
                Is.EqualTo(ThePartsTallied.Select(part => part.Step)),
                "the step each part's own def names");
            Assert.That(later[0].Tallied, Is.GreaterThan(first[0].Tallied), "and the tally grows as it plays");
            Assert.That(
                (later[0].Tallied - first[0].Tallied) % ThePartsTallied[0].Step,
                Is.Zero,
                "by that part's own step and nothing else");
        });
    }

    /// <summary>
    /// The mod's screen read as a widget tree and driven by widget ID, which is how an agent sees it with no
    /// window anywhere: every widget the mod's layout declares is in the tree an agent reads, its heading
    /// says the words its own pack words it in, and a click by ID reaches the way back out of it. The bug
    /// this catches is a screen of a pack that cannot be driven or read without a display.
    /// </summary>
    [Test]
    public void TreeOfTheModsScreen_HoldsEveryWidgetItDeclares_AndIsDrivenByWidgetId()
    {
        using var sample = new SampleScreenWithTheMod(_folder);
        sample.Open(new NamespacedId(TheModsScreen));

        using var tree = sample.TreeAsJson();
        var ids = IdsIn(tree);
        var back = sample.View.Click(TheWayBack, atMilliseconds: 0);

        Assert.Multiple(() =>
        {
            Assert.That(
                ids,
                Is.SupersetOf(new[] { "sample.code:tally-panel", TheHeading, TheParts, TheWayBack }),
                string.Join(", ", ids));
            Assert.That(
                Text(WidgetNamed(tree, TheHeading)),
                Is.EqualTo("What the mod tallies"),
                "the heading, worded in the mod's own wordings");
            Assert.That(Kind(WidgetNamed(tree, TheParts)), Is.EqualTo("engine:table"));
            Assert.That(back, Is.EqualTo(InputRefusal.None), "a widget of the mod's screen, by its ID");
            Assert.That(sample.View.Screen?.ToString(), Is.EqualTo(SampleScreenArguments.DefaultScreen));
        });
    }

    /// <summary>
    /// The sample's own screen with the mod loaded, which the mod reaches by adding one widget to it: the
    /// button it put on the toolbar is there, and every widget the sample's own pack declares is still there
    /// beside it. The bug this catches is a mod whose way in replaces or moves what it was added beside.
    /// </summary>
    [Test]
    public void TreeOfTheSampleScreen_WithTheModLoaded_HoldsItsWayInBesideTheSamplesOwnWidgets()
    {
        using var sample = new SampleScreenWithTheMod(_folder);
        using var withTheMod = sample.TreeAsJson();

        using var plain = new SampleScreenWithTheMod(_folder, loadTheMod: false);
        using var withoutIt = plain.TreeAsJson();

        Assert.Multiple(() =>
        {
            Assert.That(IdsIn(withTheMod), Contains.Item(TheWayIn), "the mod's own way in");
            Assert.That(IdsIn(withoutIt), Does.Not.Contain(TheWayIn), "which only the mod brings");
            Assert.That(
                IdsIn(withTheMod),
                Is.SupersetOf(IdsIn(withoutIt)),
                "every widget the sample's own pack declares is still there");
        });
    }

    /// <summary>
    /// A run started on the mod's own screen, which is what the mod's picture is captured from, and taken
    /// back off it the one way the mod declares: the frame after that press writes the sample's own screen,
    /// chart and all, into the draw list the run sized before its first frame, and the tree an agent reads
    /// holds the sample's own widgets. The bug this catches is a run sized for the screen it opened on: the
    /// frame after the way back overflows the draw list, the program exits, and whoever was driving the run
    /// loses it.
    /// </summary>
    [Test]
    public void Screen_StartedOnTheModsScreen_DrawsTheSamplesOwnAfterTheWayBack()
    {
        using var sample = new SampleScreenWithTheMod(_folder, openOn: TheModsScreen);
        sample.DrawAFrame();

        var back = sample.View.Click(TheWayBack, atMilliseconds: 0);
        sample.PlayOn();

        Assert.That(back, Is.EqualTo(InputRefusal.None), "the way back, by its widget ID");
        Assert.That(
            sample.DrawAFrame,
            Throws.Nothing,
            "the sample's own screen must fit the draw list a run opened on the mod's screen sized");
        using var tree = sample.TreeAsJson();
        Assert.Multiple(() =>
        {
            Assert.That(
                sample.PointsTheChartDrew(),
                Is.GreaterThan(0),
                "and that frame really drew the chart's series, which is what the list had no room for");
            Assert.That(sample.View.Screen?.ToString(), Is.EqualTo(SampleScreenArguments.DefaultScreen));
            Assert.That(
                IdsIn(tree),
                Is.SupersetOf(new[] { TheSamplesTable, TheSamplesChart }),
                "the sample's own widgets are in the tree an agent reads");
        });
    }

    /// <summary>
    /// What a warmed frame of a run with both of the mod's packs loaded allocates while the mod's own screen
    /// is the one on view: its table takes the publication the mod's simulation side just made, the screen is
    /// laid out and written to the draw list the run sized, and nothing on that path allocates a byte, because
    /// a collection is a hitch (.claude/rules/performance.md). The tick is inside the measured frame because
    /// that is where a frame's publication comes from: a frame measured over a screen nothing publishes into
    /// would allocate nothing either.
    /// </summary>
    [Test]
    public void Frame_OfTheModsScreenWithBothPacksLoaded_AllocatesNothing()
    {
        using var sample = new SampleScreenWithTheMod(_folder, openOn: TheModsScreen);

        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ => sample.TickAndDrawAFrame());

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(
                sample.ThePartsShown()[0].Tallied,
                Is.GreaterThan(0),
                "and the frames drew the mod's table over a store its own ticks had filled");
        });
    }

    private static string[] IdsIn(JsonDocument tree) =>
        [.. tree.RootElement.GetProperty("widgets").EnumerateArray()
            .Select(widget => widget.GetProperty("id").GetString()!)];

    private static JsonElement WidgetNamed(JsonDocument tree, string id)
    {
        foreach (var widget in tree.RootElement.GetProperty("widgets").EnumerateArray())
        {
            if (string.Equals(widget.GetProperty("id").GetString(), id, StringComparison.Ordinal))
            {
                return widget;
            }
        }

        Assert.Fail($"The tree holds no widget of ID '{id}'.");
        return default;
    }

    private static string? Text(JsonElement widget) => widget.GetProperty("text").GetString();

    private static string? Kind(JsonElement widget) => widget.GetProperty("kind").GetString();

    /// <summary>
    /// The sample screen composed the way its own program composes it, with the mod's two packs named on the
    /// load as a player would name them: the code they carry loaded, the mod's module in the world beside the
    /// sample's own, and its screens subscribed to the publication its simulation half registers.
    /// </summary>
    private sealed class SampleScreenWithTheMod : IDisposable
    {
        /// <summary>How many ticks <see cref="PlayOn"/> runs, which is enough for every tally to have grown.</summary>
        private const int TicksOfPlay = 4;

        private readonly JsonLinesLog _log;
        private readonly MetricSampler _metrics;
        private readonly JobScheduler _jobs;
        private readonly PackSet _packs;
        private readonly PacksOwnCode _code;
        private readonly World _world;
        private readonly UiDrawList _list;

        public SampleScreenWithTheMod(
            ScratchFolder folder,
            bool loadTheMod = true,
            string openOn = SampleScreenArguments.DefaultScreen)
        {
            _log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
            _metrics = new MetricSampler(8);
            _jobs = new JobScheduler(1);
            _packs = SampleScreenRun.OpenPacks(
                modded: false,
                SampleScreenRun.BesideTheProgram,
                loadTheMod
                    ? [SampleCodeModBuild.PackIn(folder), SampleCodeModBuild.ScreensPackIn(folder)]
                    : []);
            _code = PacksOwnCode.Of(_packs, new TextLibrary(_log.CreateLogger("engine:text")));
            var (screens, themes, defs) = SampleScreenRun.TheScreensOf(_packs, keys: null, _code);
            var fonts = new FontLibrary(
                TrueTypeFonts.Read, SampleScreenRun.LargestFontBytes, _log.CreateLogger("engine:text"));
            var font = SampleScreenRun.TheFontOf(_packs, fonts);
            this.View = new ScreenView(
                screens,
                new NamespacedId(openOn),
                SampleScreenRun.TheFaceOf(fonts, font),
                SampleScreenRun.PixelSize,
                SampleScreenModule.DefaultLines,
                SampleScreenModule.DefaultEntries,
                PublicationHandover<PublishedLine>.MinimumBufferCount,
                themes.Resolve(SampleScreenRun.ScreenTheme),
                () => Assert.Fail("The screen ordered a step from a test that wired none."),
                screen => _code.BindingsFor(screens, screen));

            // Sized where the program sizes it, off the screens the load published and before the first
            // frame, so what a frame of this fixture can write is what a frame of a real run can write.
            _list = SampleScreenRun.TheDrawList(this.View, screens, new NamespacedId(openOn), Width, Height);
            _world = new WorldBuilder([new SampleScreenModule(), .. _code.Modules])
            {
                // The defs the load bound, which is what the mod's own module fills its store from.
                Defs = defs,

                // One seed: nothing the sample's lines or the mod's tally do is drawn from the world's
                // randomness, so every run of the same world reads the same values.
                Seed = new WorldSeed(1),
                Time = TimeProvider.System,
                Log = _log,
                Metrics = _metrics,
                Profiler = new Profiler(TimeProvider.System, 8),
                Jobs = _jobs,
                ChunkSize = 16,
                MaximumLiveEntityIds = SampleScreenModule.DefaultLines,
                TimedTickCapacity = 1,
            }.Build();

            // On the thread that owns the world and before its first tick, as the program subscribes: the
            // code the packs carry subscribes its own screens, and the sample's own view its three
            // publications, so a frame here draws what a frame of the program draws - the chart on the
            // sample's own screen included.
            _code.Subscribe(_world);
            this.View.SubscribeToLines(_world);
            this.View.SubscribeToEntries(_world);
            this.View.SubscribeToTheRange(_world);
            this.PlayOn();
            this.LayOut();
        }

        /// <summary>The screen as it was last laid out, which is what a click and a tree copy read.</summary>
        public ScreenView View { get; }

        /// <summary>Opens another screen of the load, as a press on a widget that leads to one would.</summary>
        public void Open(NamespacedId screen)
        {
            this.View.Open(screen);
            this.LayOut();
        }

        /// <summary>Runs the world on and takes what its packs published into the screens they belong to.</summary>
        public void PlayOn()
        {
            for (var tick = 0; tick < TicksOfPlay; tick++)
            {
                _world.Advance();
            }

            _code.TakeTheNewest();
            this.TakeWhatTheSamplesOwnSidePublished();
            this.LayOut();
        }

        /// <summary>
        /// One tick of the world and the frame that takes what it published, as a run's own frame does: the
        /// screens of the packs that carry code take theirs, the sample's own view takes its three, and the
        /// screen on view is laid out and written to the draw list the run sized.
        /// </summary>
        public void TickAndDrawAFrame()
        {
            _world.Advance();
            _code.TakeTheNewest();
            this.TakeWhatTheSamplesOwnSidePublished();
            this.DrawAFrame();
        }

        /// <summary>
        /// Takes the newest of the sample's own three publications into the view, which is what the host
        /// hands a frame of the program: without them the chart on the sample's own screen holds no point
        /// and a frame of that screen draws none of its series.
        /// </summary>
        private void TakeWhatTheSamplesOwnSidePublished()
        {
            if (this.View.Handover.TryTake(out var lines))
            {
                this.View.Show(lines.Tick, lines.Rows);
                this.View.Handover.Release();
            }

            if (this.View.EntryHandover.TryTake(out var entries))
            {
                this.View.ShowEntries(entries.Tick, entries.Rows);
                this.View.EntryHandover.Release();
            }

            if (this.View.RangeHandover.TryTake(out var range))
            {
                this.View.ShowTheRange(range.Tick, range.Rows);
                this.View.RangeHandover.Release();
            }
        }

        /// <summary>
        /// How many points the last frame drew of the chart on the sample's own screen, which is what a
        /// frame of that screen needs room for and a frame of the mod's screen needs none of.
        /// </summary>
        public int PointsTheChartDrew() =>
            this.View.Tree.StateOf<LineChartWidget>(this.View.Tree.WidgetOf(TheSamplesChart)).Report.PointsDrawn;

        /// <summary>Lays the screen out at the one size these cases read it at.</summary>
        public void LayOut() => this.View.Tree.LayOut(Width, Height, UiScale.One);

        /// <summary>
        /// One whole frame of the screen as the program draws it: laid out and written to the draw list the
        /// run sized, which is where a screen that writes more than that list holds is refused.
        /// </summary>
        public void DrawAFrame() => this.View.Draw(Width, Height, UiScale.One, _list);

        /// <summary>One copy of the tree, as the JSON an agent reads the screen through.</summary>
        public JsonDocument TreeAsJson()
        {
            var copy = new ScreenCopy();
            copy.Take(this.View.Tree, frame: 1);
            using var written = new MemoryStream();
            ScreenCopyJson.Write(copy, written);
            written.Position = 0;
            return JsonDocument.Parse(written);
        }

        /// <summary>Every row the mod's table shows, as the tree an agent reads holds them.</summary>
        public (long Tallied, long Step)[] ThePartsShown()
        {
            using var tree = this.TreeAsJson();
            return
            [
                .. WidgetNamed(tree, TheParts).GetProperty("rows").GetProperty("rows").EnumerateArray()
                    .Select(row => row.GetProperty("cells").EnumerateArray()
                        .Select(cell => long.Parse(cell.GetString()!, CultureInfo.InvariantCulture))
                        .ToArray())
                    .Select(cells => (cells[0], cells[1])),
            ];
        }

        public void Dispose()
        {
            _packs.Dispose();
            _jobs.Dispose();
            _metrics.Dispose();
            _log.Dispose();
        }
    }
}
