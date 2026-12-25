// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// A run of the whole thing: a frame loop that clears and builds its screen from nothing every frame, and an
/// agent reading the tree from a thread of its own all the while. Every answer must be one frame's screen and
/// a whole one - no parent counting children the next frame gave it, no widget laid out by a different frame -
/// and the counts the mechanism reports must be the ones the two threads actually did between them.
/// </summary>
/// <remarks>
/// Nothing here is timed: the goal holds every timing on the owner's PC until he lifts the pause on heavy
/// performance runs. What is asserted is that the answers are whole and the counts add up.
/// </remarks>
internal sealed class ReadingWhileTheScreenIsRebuiltTests : IDisposable
{
    /// <summary>The reads the agent asks for, which is a read of the tree for every frame of the run.</summary>
    private const int Answers = 1_000;

    /// <summary>The frames the loop must have served by the time they are all in.</summary>
    private const long Frames = 1_000;

    private const long GiveUpAfterMilliseconds = 60_000;

    private readonly ScreenReads _reads = new();

    public void Dispose() => _reads.Dispose();

    [Test]
    public void ReadingATreeAFrameLoopKeepsRebuilding_IsAWholeAnswerOfOneFrameEveryTime()
    {
        var screen = new RebuiltScreen();
        using var agent = new AnAgentWatchingTheScreen(_reads, Answers);

        ServeRebuiltFrames(screen, agent);
        agent.Join();

        Assert.Multiple(() =>
        {
            Assert.That(agent.AnswersHoldingTwoFrames, Is.Zero);
            Assert.That(agent.AnswersOutOfShape, Is.Zero);
            Assert.That(_reads.AnswersWritten, Is.EqualTo(Answers));
            Assert.That(_reads.WidgetsAnswered, Is.EqualTo(agent.WidgetsRead));
            Assert.That(_reads.FramesServed, Is.GreaterThanOrEqualTo(Frames));
            Assert.That(_reads.InputsApplied, Is.Zero);
        });
    }

    // The frame loop a host runs: build this frame's screen from nothing, serve whoever is waiting, go on. It
    // runs at least the whole run of frames, and past them until the agent has every answer it asked for,
    // because an answer takes a frame and the loop is the faster of the two.
    private void ServeRebuiltFrames(RebuiltScreen screen, AnAgentWatchingTheScreen agent)
    {
        var giveUpAt = Environment.TickCount64 + GiveUpAfterMilliseconds;
        for (var frame = 0L; frame < Frames || !agent.HasFinished; frame++)
        {
            screen.BuildFor(frame);
            _reads.ServeTheFrame(screen.Screen, frame);
            if (Environment.TickCount64 > giveUpAt)
            {
                throw new TimeoutException(
                    $"The agent had {_reads.AnswersWritten} of {Answers} answers after {_reads.FramesServed} frames.");
            }
        }
    }

    /// <summary>
    /// An agent reading the tree over and over on a thread of its own, holding every answer to the shape the
    /// frame it names must have had: the buttons that frame's seed put on the screen, all of them laid out at
    /// that frame's height, hanging from a root that counts exactly them.
    /// </summary>
    private sealed class AnAgentWatchingTheScreen : IDisposable
    {
        private readonly ScreenReads _reads;
        private readonly int _answers;
        private readonly MemoryStream _json = new();
        private readonly ThreadOfItsOwn _thread;

        private bool _finished;
        private int _holdingTwoFrames;
        private int _outOfShape;
        private long _widgets;

        public AnAgentWatchingTheScreen(ScreenReads reads, int answers)
        {
            _reads = reads;
            _answers = answers;
            _thread = new ThreadOfItsOwn(ReadTheTree);
        }

        /// <summary>Whether every answer this agent asked for is in.</summary>
        public bool HasFinished => Volatile.Read(ref _finished);

        /// <summary>Answers holding a widget some other frame laid out.</summary>
        public int AnswersHoldingTwoFrames => Volatile.Read(ref _holdingTwoFrames);

        /// <summary>Answers whose widgets are not the screen that frame built.</summary>
        public int AnswersOutOfShape => Volatile.Read(ref _outOfShape);

        /// <summary>The widgets this agent read, which is what the mechanism's own count must come to.</summary>
        public long WidgetsRead => Volatile.Read(ref _widgets);

        public void Join() => _thread.Join();

        public void Dispose() => _json.Dispose();

        private void ReadTheTree()
        {
            for (var answer = 0; answer < _answers; answer++)
            {
                _json.SetLength(0);
                _reads.Read(_json);
                Look(AnswerRead.Of(_json.GetBuffer().AsSpan(0, (int)_json.Length)));
            }

            Volatile.Write(ref _finished, true);
        }

        private void Look(AnswerRead answer)
        {
            var height = RebuiltScreen.ButtonHeightAt(answer.Frame);
            var widgets = RebuiltScreen.ButtonsAt(answer.Frame) + 1;
            if (!answer.HeightsAgree || answer.Height != height)
            {
                Volatile.Write(ref _holdingTwoFrames, _holdingTwoFrames + 1);
            }

            if (answer.Total != widgets
                || answer.Widgets != widgets
                || answer.RootChildCount != widgets - 1
                || answer.WidgetsOutOfPlace != 0)
            {
                Volatile.Write(ref _outOfShape, _outOfShape + 1);
            }

            Volatile.Write(ref _widgets, _widgets + answer.Widgets);
        }
    }
}
