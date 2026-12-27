// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Testing;
using Economicon.UI;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// The screen whose whole widget tree an agent reads frame after frame, at a size the fast tier can run: the
/// same panels, the same one answer a frame and the same inputs by widget ID as the full-size scene, drawn
/// into a small offscreen target. One fixture with one scene, because only one <c>App</c> may exist in a
/// process at a time. Every frame here waits for the answer it asked for (<see cref="TreeReadFrames"/>), so
/// nothing in the fixture rests on this PC having scheduled the agent's thread inside the frames it ran.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class TreeReadLoadTests
{
    // Few frames and few widgets, because the owner games on this PC while agents work and every frame here
    // waits for the GPU; the scene's own 200-widget run at 2560x1440 over a thousand frames is the
    // benchmark's, not a test's.
    private const int WarmUpFrames = 4;
    private const int MeasuredFrames = 16;

    private const int Widgets = 100;
    private const int AreaWidth = 640;
    private const int AreaHeight = 240;

    // One frame of every four asks, so three of every four have nobody asking for the tree, which is where
    // the no-byte promise about an idle screen is read (goal.md of work/m5-ui-control, <c>Performance</c>).
    private const int ReadEveryFrames = 4;

    // An input instead of a read on every third ask, so the measured frames hold inputs of their own rather
    // than one in a hundred answers.
    private const int InputEveryAsks = 3;

    private TreeReadLoad _load = null!;
    private string _jsonBeforeTheFirstFrame = null!;

    [OneTimeSetUp]
    public void StartTheScene()
    {
        _load = TreeReadLoad.AtSize(
            TimeProvider.System, Widgets, AreaWidth, AreaHeight, ReadEveryFrames, InputEveryAsks);
        _jsonBeforeTheFirstFrame = _load.LastFrameJson;
    }

    [OneTimeTearDown]
    public void ReleaseTheScene() => _load?.Dispose();

    [Test]
    public void LastFrameJson_BeforeTheFirstFrame_IsTheJsonNull() =>
        Assert.That(_jsonBeforeTheFirstFrame, Is.EqualTo("null"));

    /// <summary>
    /// The whole run: the frames the agent reads at and the frames nobody asks at both allocate nothing, on
    /// the frame thread and on the agent's own. A frame that allocated per answer would hitch the game every
    /// time an agent looked at the screen.
    /// </summary>
    [Test]
    public void RunTick_FrameAfterFrameWhileAnAgentReadsTheTree_AllocatesNothing()
    {
        var answers = _load.AnswersWritten;

        var allocated = Allocation.MeasureEveryThread(
            WarmUpFrames, MeasuredFrames, RunAFrame, () => _load.BytesTheOtherThreadsAllocated);

        Assert.Multiple(() =>
        {
            Assert.That(allocated.OnTheCallingThread, Is.Zero, "the frame thread");
            Assert.That(allocated.OnOtherThreads, Is.Zero, "the agent's thread and the scene's own");
            Assert.That(
                _load.AnswersWritten - answers,
                Is.GreaterThan(0),
                "answers written over the warmed and measured frames");
        });
    }

    /// <summary>
    /// The frames nobody asks at, counted and weighed apart: a frame of a host no agent is reading must
    /// touch the heap not at all (goal.md of work/m5-ui-control, <c>Performance</c>).
    /// </summary>
    [Test]
    public void RunTick_OverTheFramesNobodyAsksTheTreeAt_AllocatesNothingOnTheFrameThread()
    {
        RunFrames(WarmUpFrames + MeasuredFrames);

        Assert.Multiple(() =>
        {
            Assert.That(_load.QuietFrames, Is.GreaterThan(0), "the frames nobody asked the tree at");
            Assert.That(_load.BytesOfQuietFrames, Is.Zero, "the bytes those frames allocated");
        });
    }

    /// <summary>
    /// Every input an agent asked for reached the screen at the frame after the one in flight when it asked,
    /// which is the promise <see cref="ScreenReads.Drive"/> makes. An input answered later than that is a
    /// frame of lag an agent driving a screen would see.
    /// </summary>
    [Test]
    public void RunTick_OverARunOfReadsAndInputs_AnswersEachInputInTheFrameAfterItAsked()
    {
        RunFrames(WarmUpFrames + MeasuredFrames);

        Assert.Multiple(() =>
        {
            Assert.That(_load.InputsApplied, Is.GreaterThan(0), "the inputs applied at a frame");
            Assert.That(
                _load.GreatestFramesAnInputWaited,
                Is.LessThanOrEqualTo(1),
                "the most frames an input waited to be applied");
            Assert.That(_load.InputsRefused, Is.Zero, "the inputs that reached no widget");
        });
    }

    [Test]
    public void TheScreen_HoldsTheWidgetsAndFitsThemInOneDefaultAnswer()
    {
        RunFrames(WarmUpFrames);

        Assert.Multiple(() =>
        {
            Assert.That(_load.WidgetCount, Is.EqualTo(Widgets), "the widgets the screen holds");
            Assert.That(
                _load.MostWidgetsInAnAnswer,
                Is.EqualTo(Widgets),
                "the widgets the largest default answer held, which is the whole tree");
            Assert.That(
                _load.MostWidgetsInAnAnswer,
                Is.LessThanOrEqualTo(ScreenCopy.DefaultLimit),
                "the limit a default answer holds to");
        });
    }

    /// <summary>
    /// What the pass finds wrong with itself, besides the time its answers took: that span is as much the
    /// agent's thread being scheduled as it is the screen being copied, so it is judged by the measured row
    /// on a quiet PC and not by a fast test here (<see cref="TreeReadAnswerLimitTests"/>).
    /// </summary>
    [Test]
    public void Faults_AfterARun_FindsNothingWrongBesidesTheTimeAnAnswerTook()
    {
        RunFrames(WarmUpFrames + MeasuredFrames);

        Assert.That(
            _load.Faults().Where(fault => !fault.StartsWith("an answer took", StringComparison.Ordinal)),
            Is.Empty);
    }

    [Test]
    public void LastFrameJson_AfterARun_ReportsTheAnswersAndTheInputsAgainstTheirLimits()
    {
        RunFrames(WarmUpFrames + MeasuredFrames);

        using var json = JsonDocument.Parse(_load.LastFrameJson);
        var frame = json.RootElement;

        // The scene's own report, so a detailed test run shows what it answered and drove.
        TestContext.Out.WriteLine(_load.LastFrameJson);

        Assert.Multiple(() =>
        {
            Assert.That(frame.GetProperty("widgets").GetInt32(), Is.EqualTo(Widgets));
            Assert.That(frame.GetProperty("widgetsInTheLastAnswer").GetInt32(), Is.EqualTo(Widgets));
            Assert.That(frame.GetProperty("answersWritten").GetInt64(), Is.GreaterThan(0));
            Assert.That(frame.GetProperty("inputsApplied").GetInt64(), Is.GreaterThan(0));
            Assert.That(frame.GetProperty("framesAnInputWaitedAtMost").GetInt64(), Is.LessThanOrEqualTo(1));
            Assert.That(frame.GetProperty("longestAnswerMilliseconds").GetDouble(), Is.Not.Negative);

            // The report names the limit and says whether it held; whether it held is the measured row's to
            // judge, on a PC that is not busy with anything else (TreeReadAnswerLimitTests).
            Assert.That(
                frame.GetProperty("anAnswerIsAllowedMilliseconds").GetDouble(),
                Is.EqualTo(TreeReadLoad.LongestAnswer.TotalMilliseconds),
                "the time the report says an answer is allowed");
            Assert.That(
                frame.GetProperty("everyAnswerInsideItsLimit").GetBoolean(),
                Is.EqualTo(
                    frame.GetProperty("longestAnswerMilliseconds").GetDouble()
                    <= frame.GetProperty("anAnswerIsAllowedMilliseconds").GetDouble()),
                "whether the report's verdict is the one its own two times give");
            Assert.That(frame.GetProperty("uiDrawCalls").GetInt32(), Is.EqualTo(2), "the draw calls");
        });
    }

    [Test]
    public void TheScenesShape_IsTheOneTheBudgetWasMeasuredOn()
    {
        Assert.Multiple(() =>
        {
            Assert.That(TreeReadLoad.Widgets, Is.EqualTo(ScreenCopy.DefaultLimit));
            Assert.That(TreeReadLoad.SceneWidth, Is.EqualTo(2_560));
            Assert.That(TreeReadLoad.SceneHeight, Is.EqualTo(1_440));
            Assert.That(TreeReadLoad.LongestAnswer, Is.EqualTo(TimeSpan.FromMilliseconds(100)));
            Assert.That(TreeReadLoad.ReadEveryFrame, Is.EqualTo(1), "an answer asked for at every frame");
        });
    }

    [TestCase(11, TestName = "AtSize_WithTooFewWidgetsToHoldOnePanel_IsRefused")]
    [TestCase(0, TestName = "AtSize_WithNoWidgets_IsRefused")]
    public void AtSize_WithFewerWidgetsThanTheSceneNeeds_IsRefused(int widgets) =>
        Assert.That(
            () => TreeReadLoad.AtSize(
                TimeProvider.System, widgets, AreaWidth, AreaHeight, ReadEveryFrames, InputEveryAsks),
            Throws.TypeOf<ArgumentOutOfRangeException>());

    [Test]
    public void AtSize_AskingForNoFrameAtAll_IsRefused() =>
        Assert.That(
            () => TreeReadLoad.AtSize(
                TimeProvider.System, Widgets, AreaWidth, AreaHeight, readEveryFrames: 0, InputEveryAsks),
            Throws.TypeOf<ArgumentOutOfRangeException>());

    private void RunFrames(int frames) => TreeReadFrames.RunAnsweredFrames(_load, frames);

    private void RunAFrame(int number)
    {
        _ = number;
        TreeReadFrames.RunAnAnsweredFrame(_load);
    }
}
