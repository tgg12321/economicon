// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What serving an agent costs the frame. A frame nobody is reading must touch the heap not at all, and a
/// frame that is read must pay for the copy of the screen and nothing else: the JSON is written on the thread
/// that asked, where bytes are no frame's business. A frame that allocated per answer would hitch the game
/// every time an agent looked at the screen.
///
/// <para>
/// A warmed answer costs the thread that asks nothing either: the copy and the writer behind it are both
/// reused. What the caller's own stream does with the bytes is the caller's, so these answers go to
/// <see cref="Stream.Null"/> and the figure is the mechanism's own.
/// </para>
/// </summary>
/// <remarks>
/// The frame loop runs on the test's thread, which is the thread <see cref="Allocation.Measure"/> counts. The
/// agent reads on a thread of its own and counts its own bytes, because a thread's allocations can be read by
/// that thread alone; what it allocates is none of the frame thread's count, which is the whole point of the
/// mechanism.
/// </remarks>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class ScreenReadsAllocationTests : IDisposable
{
    private const int PixelSize = 2;
    private const int ScreenWidth = 2560;
    private const int ScreenHeight = 1440;
    private const int RowHeight = 4;
    private const int Widgets = ScreenCopy.DefaultLimit;
    private const long TheFrame = 1;
    private const long GiveUpAfterMilliseconds = 30_000;

    private const int WarmUpFrames = 20;
    private const int MeasuredFrames = 200;
    private const int WarmUpAnswers = 20;

    // More answers than the frames that count one each, so the agent is still reading when the last of them
    // is served and no measured frame waits for an agent that has finished.
    private const int MeasuredAnswers = 400;

    private ScreenReads _reads = new();

    // One fixture serves every test in it, and the counts a test reads are cumulative, so each test gets a
    // mechanism that has served nothing yet.
    [SetUp]
    public void AMechanismThatHasServedNothing()
    {
        _reads.Dispose();
        _reads = new ScreenReads();
    }

    public void Dispose() => _reads.Dispose();

    [Test]
    public void ServeTheFrame_WithNobodyAskingForTheTree_AllocatesNothing()
    {
        var screen = AScreenOfButtons();

        var allocated = Allocation.Measure(
            WarmUpFrames, MeasuredFrames, _ => _reads.ServeTheFrame(screen, TheFrame));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(_reads.FramesServed, Is.EqualTo(WarmUpFrames + MeasuredFrames));
        });
    }

    [Test]
    public void ServeTheFrame_WhileAnAgentReadsTheTreeOverAndOver_AllocatesNothingOnTheFrameThread()
    {
        var screen = AScreenOfButtons();
        var agent = new AnAgentThatReads(_reads, WarmUpAnswers, MeasuredAnswers);

        // The agent's own warm-up answers first, so the buffers the copy grows are grown before the frames
        // that are counted, as a host warmed by the frames before them would have them.
        ServeUntil(screen, () => agent.HasWarmedUp);
        var answersBefore = _reads.AnswersWritten;

        // One measured run is the frames up to the next answer, so every run counted serves one: a run of
        // plain frames would be over long before an agent asked, and would prove nothing about the copy.
        var allocated = Allocation.Measure(
            WarmUpFrames, MeasuredFrames, _ => ServeUntilOneMoreAnswer(screen, agent));
        var answersWhileCounting = _reads.AnswersWritten - answersBefore;
        ServeUntil(screen, () => agent.HasFinished);
        agent.Join();

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(answersWhileCounting, Is.GreaterThanOrEqualTo(WarmUpFrames + MeasuredFrames));
        });
    }

    [Test]
    public void Read_AnAnswerAfterWarmUp_CostsTheThreadThatAsksNothingOfItsOwn()
    {
        var screen = AScreenOfButtons();
        var agent = new AnAgentThatReads(_reads, WarmUpAnswers, MeasuredAnswers);

        ServeUntil(screen, () => agent.HasFinished);
        agent.Join();

        // Written out so the figure behind the budget is read off a run and never guessed.
        TestContext.Out.WriteLine($"One answer cost the thread that asked {agent.BytesAnAnswerCost} bytes.");
        Assert.Multiple(() =>
        {
            Assert.That(agent.BytesAnAnswerCost, Is.Zero);
            Assert.That(_reads.AnswersWritten, Is.EqualTo(WarmUpAnswers + MeasuredAnswers));
        });
    }

    // The screen the goal's budget is written against: a screenful of named buttons at 2560 by 1440.
    private static WidgetTree AScreenOfButtons()
    {
        var screen = new WidgetTree();
        var face = new FixedAdvanceFontFace();
        var button = screen.KindFor(WidgetTree.Button);
        var holder = screen.Add(
            WidgetTree.Root, screen.KindFor(WidgetTree.Row), new WidgetLayout { Height = RowHeight }, id: "row");
        for (var widget = 2; widget < Widgets; widget++)
        {
            screen.Add(
                holder,
                button,
                new WidgetLayout { Height = RowHeight },
                new ButtonWidget("buy", face, PixelSize),
                id: $"buy-{widget}");
        }

        screen.LayOut(ScreenWidth, ScreenHeight);
        return screen;
    }

    // Frames until one more answer is in: the measured run of what the frame thread spends on serving an
    // agent. Nothing here allocates, not even a closure, so the run is the frames and the copy alone.
    private void ServeUntilOneMoreAnswer(WidgetTree screen, AnAgentThatReads agent)
    {
        var answers = _reads.AnswersWritten;
        var giveUpAt = Environment.TickCount64 + GiveUpAfterMilliseconds;
        while (_reads.AnswersWritten == answers && !agent.HasFinished)
        {
            _reads.ServeTheFrame(screen, TheFrame);
            if (Environment.TickCount64 > giveUpAt)
            {
                throw new TimeoutException($"No frame of {_reads.FramesServed} brought another answer.");
            }

            Thread.Yield();
        }
    }

    // The frame loop a host runs, on the test's own thread, until the agent has got where the test needs it.
    private void ServeUntil(WidgetTree screen, Func<bool> there)
    {
        var giveUpAt = Environment.TickCount64 + GiveUpAfterMilliseconds;
        while (!there())
        {
            _reads.ServeTheFrame(screen, TheFrame);
            if (Environment.TickCount64 > giveUpAt)
            {
                throw new TimeoutException(
                    $"No frame of {_reads.FramesServed} got the agent where it was going; it has {_reads.AnswersWritten} answers.");
            }

            Thread.Yield();
        }
    }

    /// <summary>
    /// An agent reading the tree as fast as the frames serve it, on a thread of its own, counting its own
    /// bytes over the answers after its warm-up ones.
    /// </summary>
    private sealed class AnAgentThatReads
    {
        private readonly ScreenReads _reads;
        private readonly int _warmUpAnswers;
        private readonly int _measuredAnswers;
        private readonly ThreadOfItsOwn _thread;

        private bool _warmedUp;
        private long _bytesAnAnswerCost = -1;

        public AnAgentThatReads(ScreenReads reads, int warmUpAnswers, int measuredAnswers)
        {
            _reads = reads;
            _warmUpAnswers = warmUpAnswers;
            _measuredAnswers = measuredAnswers;
            _thread = new ThreadOfItsOwn(ReadTheTreeOverAndOver);
        }

        /// <summary>Whether the warm-up answers are in, so the buffers behind an answer have stopped growing.</summary>
        public bool HasWarmedUp => Volatile.Read(ref _warmedUp);

        /// <summary>Whether every answer this agent asked for is in.</summary>
        public bool HasFinished => Volatile.Read(ref _bytesAnAnswerCost) >= 0;

        /// <summary>The bytes one answer cost this thread, over the answers after the warm-up ones.</summary>
        public long BytesAnAnswerCost => Volatile.Read(ref _bytesAnAnswerCost);

        public void Join() => _thread.Join();

        private void ReadTheTreeOverAndOver()
        {
            for (var answer = 0; answer < _warmUpAnswers; answer++)
            {
                _reads.Read(Stream.Null);
            }

            Volatile.Write(ref _warmedUp, true);
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var answer = 0; answer < _measuredAnswers; answer++)
            {
                _reads.Read(Stream.Null);
            }

            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Volatile.Write(ref _bytesAnAnswerCost, allocated / _measuredAnswers);
        }
    }
}
