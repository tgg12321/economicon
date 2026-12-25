// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// The typing screen at a size the fast tier can run: the same panels of every widget kind as the pointer
/// scene, the same text field among them, and the same walk of a typed character and a focus move each
/// frame, drawn into a small offscreen target. One fixture with one scene, because only one <c>App</c> may
/// exist in a process at a time.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class TypingLoadTests
{
    // Few widgets and a small target, because the owner games on this PC while agents work and every frame
    // here waits for the GPU; the scene's own 2,000-widget run at 2560x1440 is the benchmark's, not a test's.
    // Three panels is the smallest screen that still holds a grid row of several columns and the labels that
    // make the count exact.
    private const int Widgets = 33;
    private const int AreaWidth = 640;
    private const int AreaHeight = 240;

    // Enough frames for the focus to go right round the screen and come back to the field more than once, so
    // the run covers both the frames the field is typed into and the frames the character reaches nothing.
    private const int WarmUpFrames = 4;
    private const int MeasuredFrames = 20;

    private TypingLoad _load = null!;
    private string _jsonBeforeTheFirstFrame = null!;

    [OneTimeSetUp]
    public void StartTheScene()
    {
        _load = TypingLoad.AtSize(Widgets, AreaWidth, AreaHeight);
        _jsonBeforeTheFirstFrame = _load.LastFrameJson;
    }

    [OneTimeTearDown]
    public void ReleaseTheScene() => _load?.Dispose();

    [Test]
    public void RunTick_OverAWalkOfTheWholeScreen_TypesIntoTheFieldAndMovesTheFocusEveryFrame()
    {
        var frames = WarmUpFrames + MeasuredFrames;
        var typed = _load.CharactersTyped;
        var moved = _load.FocusMoves;
        var took = _load.CharactersTheFieldTook;

        for (var frame = 0; frame < frames; frame++)
        {
            RunAFrame(frame);
        }

        // The scene's own report, so a detailed test run shows what it answered and drew.
        TestContext.Out.WriteLine(_load.LastFrameJson);

        Assert.Multiple(() =>
        {
            Assert.That(_load.WidgetCount, Is.EqualTo(Widgets), "the widgets the screen was built with");
            Assert.That(_load.Panels, Is.GreaterThan(1), "the panels of every widget kind");
            Assert.That(
                _load.CharactersTyped - typed, Is.EqualTo(frames), "the characters the system reported");
            Assert.That(_load.FocusMoves - moved, Is.EqualTo(frames), "the frames whose press moved the focus");
            Assert.That(
                _load.FocusStops,
                Is.GreaterThan(1).And.LessThan(Widgets),
                "the widgets of the screen that take the keyboard");
            // The focus goes one widget on a frame, so the field is typed into once a lap and no oftener:
            // how many laps the frames cover, and one more where the walk began on the field itself.
            Assert.That(
                _load.CharactersTheFieldTook - took,
                Is.InRange(frames / _load.FocusStops, (frames / _load.FocusStops) + 1),
                "the characters that reached the field");
        });
    }

    [Test]
    public void RunTick_FrameAfterFrameOfTypingAndMovingTheFocus_AllocatesNothing()
    {
        var took = _load.CharactersTheFieldTook;

        var allocated = Allocation.MeasureEveryThread(
            WarmUpFrames, MeasuredFrames, RunAFrame, () => _load.BytesTheOtherThreadsAllocated);

        Assert.Multiple(() =>
        {
            Assert.That(allocated.OnTheCallingThread, Is.Zero, "the frame thread");
            Assert.That(allocated.OnOtherThreads, Is.Zero, "the other threads");
            Assert.That(
                _load.CharactersTheFieldTook - took,
                Is.GreaterThan(0),
                "characters the field took over the warmed and measured frames");
        });
    }

    [Test]
    public void LastFrameJson_AfterAFrame_ReportsTheKeyboardAndCarriesNoTextOfAnyKind()
    {
        RunAFrame(0);

        using var json = JsonDocument.Parse(_load.LastFrameJson);
        var frame = json.RootElement;

        Assert.Multiple(() =>
        {
            Assert.That(frame.GetProperty("focusedWidget").GetInt32(), Is.Not.EqualTo(-1), "the focused widget");
            // A typed character and the press of the focus key, which is the whole of what a frame reports.
            Assert.That(frame.GetProperty("eventsReceived").GetInt32(), Is.EqualTo(2), "the events received");
            Assert.That(frame.GetProperty("eventsDropped").GetInt32(), Is.Zero, "the events dropped");
            Assert.That(
                frame.GetProperty("glyphRunsRebuilt").GetInt32(),
                Is.GreaterThanOrEqualTo(0),
                "the glyph runs the layout rebuilt");
            Assert.That(
                frame.GetProperty("charactersInTheField").GetInt32(),
                Is.GreaterThan(0),
                "the characters the field holds");

            // Nothing the player typed, and nothing a clipboard holds, may be in a report an agent reads: a
            // report of counts alone cannot carry any of it (goal.md, Performance).
            foreach (var field in frame.EnumerateObject())
            {
                Assert.That(
                    field.Value.ValueKind,
                    Is.EqualTo(JsonValueKind.Number),
                    $"'{field.Name}' is a count and not text");
            }
        });
    }

    [Test]
    public void LastFrameJson_BeforeTheFirstFrame_IsTheJsonNull() =>
        Assert.That(_jsonBeforeTheFirstFrame, Is.EqualTo("null"));

    [Test]
    public void TheScenesShape_IsTheOneTheBudgetWasMeasuredOn()
    {
        Assert.Multiple(() =>
        {
            Assert.That(TypingLoad.Widgets, Is.EqualTo(2_000));
            Assert.That(TypingLoad.SceneWidth, Is.EqualTo(2_560));
            Assert.That(TypingLoad.SceneHeight, Is.EqualTo(1_440));
        });
    }

    [TestCase(12, TestName = "AtSize_WithNoRoomForAFieldBesideOnePanel_IsRefused")]
    [TestCase(0, TestName = "AtSize_WithNoWidgets_IsRefused")]
    public void AtSize_WithFewerWidgetsThanTheSceneNeeds_IsRefused(int widgets) =>
        Assert.That(
            () => TypingLoad.AtSize(widgets, AreaWidth, AreaHeight),
            Throws.TypeOf<ArgumentOutOfRangeException>());

    private void RunAFrame(int number)
    {
        _load.BeforeTick();
        _load.RunTick();
    }
}
