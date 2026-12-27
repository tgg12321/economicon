// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// The 100 ms an answer of the tree-read scene is allowed, judged on a clock sent past it while one answer
/// was in flight: the pass faults and its report says the limit did not hold. How long an answer takes is as
/// much the agent's thread being scheduled as it is the screen being copied, so the fast tests of the scene
/// itself leave that span to the measured row, which is run on a quiet PC; what they cannot leave to it is
/// whether the row judges it at all (work/tool-speed-scenes/questions.md, A9).
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class TreeReadAnswerLimitTests
{
    private const int Widgets = 100;
    private const int AreaWidth = 640;
    private const int AreaHeight = 240;

    // An input every other ask, and two answered frames before the late one, so the pass has read the tree
    // and driven an input by the time it is judged: the only promise left for it to break is then the time
    // its answers took, which is what the fixture is about.
    private const int InputEveryAsks = 2;
    private const int AnsweredFramesBeforeTheLateAnswer = 2;

    // How far the fixture's clock jumps once the answer it is about is in flight: past the 100 ms an answer is
    // allowed, and far short of the 30 s the scene waits for its agent, so every wait of the scene still ends
    // of its own accord rather than giving up.
    private static readonly long PastTheLimit = Stopwatch.Frequency / 8;

    private static readonly string ThePastItsLimitWording = FormattableString.Invariant(
        $"past the {TreeReadLoad.LongestAnswer.TotalMilliseconds:0} ms one is allowed");

    private IReadOnlyList<string> _faults = [];
    private string _report = "null";

    [OneTimeSetUp]
    public void ReadTheTreeWithOneAnswerTimedPastItsLimit()
    {
        var clock = new AClockThatCanPutAnAnswerPastItsLimit();
        using var scene = TreeReadLoad.AtSize(
            clock, Widgets, AreaWidth, AreaHeight, TreeReadLoad.ReadEveryFrame, InputEveryAsks);

        TreeReadFrames.RunAnsweredFrames(scene, AnsweredFramesBeforeTheLateAnswer);

        // The clock jumps between the agent taking its reading of the ask and the frame that serves it, so
        // the span the scene reads for that one answer is past the limit and every span before and after it
        // is the real one.
        scene.BeforeTick();
        TreeReadFrames.WaitUntilTheAgentIsWaitingForAFrame(scene);
        clock.PutTheAnswerInFlightPastItsLimit();
        scene.RunTick();
        scene.ServeUntilTheAgentIsIdle();

        _faults = scene.Faults();
        _report = scene.LastFrameJson;
    }

    /// <summary>
    /// The pass fails on an answer past its limit rather than passing quietly, which is what the measured row
    /// judges it by (<see cref="PresentationSuite.TreeReadName"/>).
    /// </summary>
    [Test]
    public void Faults_WhenEveryAnswerWentPastItsLimit_SaysSoAndFindsNothingElseWrong()
    {
        var found = string.Join(" | ", _faults);

        Assert.Multiple(() =>
        {
            Assert.That(_faults, Has.Exactly(1).Items, FormattableString.Invariant($"the faults the pass found: {found}"));
            Assert.That(found, Does.Contain(ThePastItsLimitWording), "the fault the pass found");
        });
    }

    /// <summary>The row's report says whether the limit held, and what the longest answer took against it.</summary>
    [Test]
    public void LastFrameJson_WhenEveryAnswerWentPastItsLimit_SaysTheLimitDidNotHold()
    {
        using var json = JsonDocument.Parse(_report);
        var frame = json.RootElement;
        TestContext.Out.WriteLine(_report);

        Assert.Multiple(() =>
        {
            Assert.That(
                frame.GetProperty("everyAnswerInsideItsLimit").GetBoolean(),
                Is.False,
                "whether every answer came inside the time one is allowed");
            Assert.That(
                frame.GetProperty("longestAnswerMilliseconds").GetDouble(),
                Is.GreaterThan(frame.GetProperty("anAnswerIsAllowedMilliseconds").GetDouble()),
                "the longest answer against the time one is allowed");
        });
    }

    // The system clock, which the test can send on by one jump: the answer whose reading was taken before the
    // jump is read as past its limit, and every span measured after it is the real one, so the waits the
    // scene's warm-up and its release make still end. Read from two threads, so the jump is taken and read
    // with interlocked reads rather than plain ones.
    private sealed class AClockThatCanPutAnAnswerPastItsLimit : TimeProvider
    {
        private long _ahead;

        public override long TimestampFrequency => Stopwatch.Frequency;

        public override long GetTimestamp() => Stopwatch.GetTimestamp() + Interlocked.Read(ref _ahead);

        public void PutTheAnswerInFlightPastItsLimit() => Interlocked.Exchange(ref _ahead, PastTheLimit);
    }
}
