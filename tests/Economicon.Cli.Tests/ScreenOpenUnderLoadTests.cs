// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.DrivenHost;
using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The <c>screen-open-under-load</c> scene at a size a test can run: the 5,000-widget screen the goal names,
/// read from its pack's layout file on a thread of its own and opened while frames of a table load keep
/// running (work/m5-layout-files/goal.md, <c>Performance</c>). The screen is the scenario's own, because what
/// reading, checking and building it cost is what the goal is about; the table under it is small, so a test
/// pays for the opening and not for ten thousand rows.
/// </summary>
public class ScreenOpenUnderLoadTests
{
    private const int WarmUpFrames = 2;

    // Frames enough that the reading, which is milliseconds, finishes well inside the run, and bounded so a
    // scene whose screen never opens fails rather than running for ever. The scene paces its frames to 144 a
    // second, so these are seconds and not minutes.
    private const int MeasuredFrames = 2_000;

    private const int SortEveryFrames = 64;

    // What the frame thread may allocate on the frame the screen opens on: room in each bound widget for the
    // characters and the glyphs of the value it takes and in the bindings' own lists, 1,089,704 bytes over the
    // screen. Building the widgets there as well comes to 2 MB in the tree already made and more in a new one.
    private const long MostTheOpeningFrameAllocates = 1_400_000;

    // The 5,000 widgets less the column and the 239 rows of 20 that hold the others.
    private const int TextWidgets = 4_760;

    /// <summary>The frames of the screen the pass runs: its first and two after it.</summary>
    private const int FramesOfTheScreen = 3;

    // A table of its own under the screen: the rows the area shows and a few more, which is the least the
    // load accepts, so the frames beside the opening are the table's real work at a size a test can pay for.
    private static readonly TableLoadSize Small = new(64, 640, 480);

    // One pass for every test that only reads what it left behind: reading and building 5,000 widgets costs
    // most of a fast test's budget, and the same pass answers all of them.
    private ScreenOpenUnderLoad _scene = null!;
    private string _shared = null!;
    private long _frames;
    private long _allocatedByTheOpeningFrame;
    private int _staleOnTheOpeningFrame = -1;

    [OneTimeSetUp]
    public void RunThePass()
    {
        _shared = OwnFolder();
        _scene = SceneIn(_shared);
        var afterTheScreen = 0;
        while (afterTheScreen < FramesOfTheScreen && _frames < MeasuredFrames)
        {
            _scene.BeforeFrame(_frames);
            var allocated = GC.GetAllocatedBytesForCurrentThread();
            _scene.RunFrame(_frames);
            allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;
            _frames++;
            if (_scene.WidgetsBuilt > 0)
            {
                if (afterTheScreen == 0)
                {
                    _allocatedByTheOpeningFrame = allocated;
                    _staleOnTheOpeningFrame = _scene.WidgetsShowingAnotherValue();
                }

                afterTheScreen++;
            }
        }
    }

    [OneTimeTearDown]
    public void RemoveThePack()
    {
        _scene.Dispose();
        Remove(_shared);
    }

    [Test]
    public void RunFrame_TheFiveThousandWidgetScreenOpenedWhileTheTableLoadRuns_BuildsEveryWidgetAndDrawsIt()
    {
        TestContext.Out.WriteLine(_scene.Produced);
        TestContext.Out.WriteLine(FormattableString.Invariant(
            $"read {_scene.Read.TotalMilliseconds:F0} ms, frames while reading {_scene.FramesWhileReading}"));
        Assert.Multiple(() =>
        {
            Assert.That(_scene.WidgetsBuilt, Is.EqualTo(ScreenOpenUnderLoad.Widgets));
            Assert.That(_scene.FramesWhileReading, Is.GreaterThan(0),
                "the frame thread kept drawing while the pack was read and checked");
            Assert.That(_scene.ReaderThread, Is.Not.EqualTo(Environment.CurrentManagedThreadId));
            Assert.That(_scene.FramesOfTheScreen, Is.EqualTo(FramesOfTheScreen));
            Assert.That(_frames, Is.LessThan(MeasuredFrames), "the screen opened inside the run");

            // What a debug run on a busy PC may report is the time, which is measured in release on a quiet
            // machine and nowhere else (work/m5-layout-files/plan.json, T10); every other fault is one
            // whatever the machine.
            Assert.That(
                _scene.Faults().Where(fault => !fault.Contains("after the request", StringComparison.Ordinal)),
                Is.Empty);
        });
    }

    [Test]
    public void RunFrame_TheFrameTheScreenOpensOn_TakesATreeBuiltOffTheFrameThread() =>
        Assert.That(
            _allocatedByTheOpeningFrame,
            Is.LessThan(MostTheOpeningFrameAllocates),
            "a frame that built the widgets itself would allocate the state of every one of them");

    [Test]
    public void RunFrame_TheFrameTheScreenOpensOn_ShowsTheValuesOfThatFrameInEveryBoundWidget() =>
        Assert.Multiple(() =>
        {
            Assert.That(_scene.WidgetsBound(), Is.EqualTo(TextWidgets), "every text widget shows a live value");
            Assert.That(_staleOnTheOpeningFrame, Is.Zero, "though a value moved on every frame the build ran beside");
        });

    [Test]
    public void LastFrameJson_AfterTheScreenOpened_ReportsTheScreenItsWidgetsAndWhatTheOpeningCost()
    {
        var reported = JsonDocument.Parse(_scene.LastFrameJson).RootElement;

        Assert.Multiple(() =>
        {
            Assert.That(reported.GetProperty("screen").GetString(), Is.EqualTo(ScreenOpenPack.Screen));
            Assert.That(reported.GetProperty("widgets").GetInt32(), Is.EqualTo(ScreenOpenUnderLoad.Widgets));
            Assert.That(reported.GetProperty("openNanoseconds").GetInt64(), Is.GreaterThan(0));
            Assert.That(reported.GetProperty("readNanoseconds").GetInt64(), Is.GreaterThan(0));
            Assert.That(reported.GetProperty("framesWhileReading").GetInt64(), Is.GreaterThan(0));
            Assert.That(reported.GetProperty("glyphRuns").GetInt32(), Is.GreaterThan(0),
                "the frame drew the screen's text");
            Assert.That(reported.GetProperty("under").GetProperty("rowsLaidOut").GetInt32(), Is.GreaterThan(0),
                "the table load under the screen drew its rows");
        });
    }

    [Test]
    public void Counts_AfterThePass_HoldTheOpeningBesideTheTableLoadsOwnNumbers()
    {
        var counts = _scene.Counts();

        Assert.Multiple(() =>
        {
            Assert.That(counts["widgetsBuilt"], Is.EqualTo(ScreenOpenUnderLoad.Widgets));
            Assert.That(counts["openNanoseconds"], Is.GreaterThan(0));
            Assert.That(counts["buildNanoseconds"], Is.GreaterThan(0), "what the frames no longer pay is still reported");
            Assert.That(counts["bindNanoseconds"], Is.GreaterThan(0));
            Assert.That(counts["bindNanoseconds"], Is.LessThan(counts["openingFrameNanoseconds"]));
            Assert.That(counts["widgetsBound"], Is.EqualTo(TextWidgets));
            Assert.That(counts["openingFrameNanoseconds"], Is.LessThan(counts["openNanoseconds"]));
            Assert.That(counts["framesOfTheScreen"], Is.EqualTo(FramesOfTheScreen));
            Assert.That(counts["framesRun"], Is.EqualTo(_frames), "the table load ran under every frame");
            Assert.That(counts["visibleRows"], Is.EqualTo(Small.VisibleRows));
        });
    }

    [Test]
    public void LastFrameJson_BeforeTheScreenOpened_ReportsNoScreenAndNoWidgets()
    {
        using var waiting = SceneIn(_shared);

        var reported = JsonDocument.Parse(waiting.LastFrameJson).RootElement;

        Assert.Multiple(() =>
        {
            Assert.That(reported.GetProperty("screen").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(reported.GetProperty("widgets").GetInt32(), Is.Zero);
            Assert.That(reported.GetProperty("under").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    [Test]
    public void Folder_ThePackEveryPassMeasures_IsOneFixedFolderUnderTheMachinesTemporaryFolder() =>
        Assert.That(
            ScreenOpenUnderLoad.Folder,
            Is.EqualTo(Path.Combine(Path.GetTempPath(), "economicon-bench-screen-open")));

    private static ScreenOpenUnderLoad SceneIn(string folder) =>
        new(
            TimeProvider.System,
            ScreenOpenUnderLoad.Widgets,
            Small,
            new FixedAdvanceFace(),
            WarmUpFrames,
            MeasuredFrames,
            SortEveryFrames,
            folder);

    private static string OwnFolder() =>
        Path.Combine(Path.GetTempPath(), $"economicon-bench-screen-open-tests-{Guid.NewGuid():N}");

    private static void Remove(string folder)
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
