// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Reading a screen and driving it from a thread that is not the frame's. The frame thread takes a copy of
/// the screen at one point of its frame and carries on; the thread that asked writes the JSON out of that
/// copy, so nothing but the copy is ever on the frame's bill and the frame never waits for an agent.
/// </summary>
/// <remarks>
/// The test thread is the frame thread throughout, and the agent reads on a thread of its own: that is the
/// way round a host works, and it lets a test say which thread wrote an answer. The loops serve one frame
/// number over and over, because which frame answers a read is a race and the number an answer carries is
/// not: a host passes its own rising count, and holding it still here is what makes the answer's number a
/// fact to assert.
/// </remarks>
internal sealed class ScreenReadsTests : IDisposable
{
    private const int PixelSize = 2;
    private const int Screen = 64;
    private const int RowHeight = 8;
    private const long TheFrame = 7;
    private const long TheFrameAfterIt = 8;
    private const long AtMilliseconds = 1_000;
    private const long GiveUpAfterMilliseconds = 30_000;

    // Frames a held answer is left to run beside, which is more than one so that a loop that happened to take
    // one more frame before blocking would not pass for a loop that was never held up.
    private const long FramesBesideAHeldAnswer = 3;

    // The root column and the button under it: what every answer of this screen holds.
    private const int WidgetsOfTheScreen = 2;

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
    public void Read_TheScreenAFrameServes_CarriesTheNumberOfTheFrameThatServedIt()
    {
        var screen = AScreenWithAButton();
        var json = new MemoryStream();
        long frame = 0;

        var agent = new ThreadOfItsOwn(() => frame = _reads.Read(json));
        ServeUntil(screen, () => _reads.AnswersWritten == 1);
        agent.Join();

        Assert.Multiple(() =>
        {
            Assert.That(frame, Is.EqualTo(TheFrame));
            Assert.That(Written(json), Does.Contain("\"frame\":7").And.Contain("\"id\":\"buy\""));
        });
    }

    [Test]
    public void Read_AScreenAFrameLoopServes_IsWrittenOnTheThreadThatAskedAndNotTheFramesOwn()
    {
        var screen = AScreenWithAButton();

        var agent = new ThreadOfItsOwn(() => _reads.Read(Stream.Null));
        ServeUntil(screen, () => _reads.AnswersWritten == 1);
        agent.Join();

        Assert.Multiple(() =>
        {
            Assert.That(_reads.ThreadThatWroteTheLastAnswer, Is.EqualTo(agent.Id));
            Assert.That(
                _reads.ThreadThatWroteTheLastAnswer, Is.Not.EqualTo(Environment.CurrentManagedThreadId));
        });
    }

    [Test]
    public void ServeTheFrame_WhileAnAnswerIsStillBeingWritten_GoesOnTakingFrames()
    {
        var screen = AScreenWithAButton();
        var held = new HeldWrites();

        var agent = new ThreadOfItsOwn(() => _reads.Read(held));
        ServeUntil(screen, () => held.IsWriting);
        var whenTheAnswerBegan = _reads.FramesServed;
        ServeUntil(screen, () => _reads.FramesServed > whenTheAnswerBegan + FramesBesideAHeldAnswer);
        var answersWhileItWasHeld = _reads.AnswersWritten;
        held.LetGo();
        agent.Join();

        Assert.Multiple(() =>
        {
            Assert.That(answersWhileItWasHeld, Is.Zero);
            Assert.That(_reads.AnswersWritten, Is.EqualTo(1));
        });
    }

    [Test]
    public void Drive_AskedOnceAFramesPointHasPassed_IsAppliedAtTheFrameAfterIt()
    {
        var screen = AScreenWithAButton();
        var answer = default(InputAnswer);

        _reads.ServeTheFrame(screen, TheFrame);
        var agent = new ThreadOfItsOwn(() => answer = _reads.Drive(Clicking("buy")));
        ServeUntil(screen, () => _reads.InputsApplied == 1, TheFrameAfterIt);
        agent.Join();

        Assert.That(answer, Is.EqualTo(new InputAnswer(InputRefusal.None, TheFrameAfterIt)));
    }

    [Test]
    public void Drive_AClickByIdAtAFrame_ShowsAsPressedInTheTreeTheNextReadGives()
    {
        var screen = AScreenWithAButton();
        var json = new MemoryStream();

        var clicking = new ThreadOfItsOwn(() => _reads.Drive(Clicking("buy")));
        ServeUntil(screen, () => _reads.InputsApplied == 1);
        clicking.Join();
        var reading = new ThreadOfItsOwn(() => _reads.Read(json));
        ServeUntil(screen, () => _reads.AnswersWritten == 1);
        reading.Join();

        Assert.That(Written(json), Does.Contain("\"pressed\":true"));
    }

    [Test]
    public void Drive_AWidgetTheScreenDoesNotHold_IsRefusedByNameAtTheFrameThatTried()
    {
        var screen = AScreenWithAButton();
        var answer = default(InputAnswer);

        var agent = new ThreadOfItsOwn(() => answer = _reads.Drive(Clicking("sell")));
        ServeUntil(screen, () => _reads.InputsApplied == 1);
        agent.Join();

        Assert.That(answer, Is.EqualTo(new InputAnswer(InputRefusal.NoSuchWidget, TheFrame)));
    }

    [Test]
    public void Read_AScreenNoFrameHasLaidOut_ThrowsOnTheThreadThatAskedAndLeavesTheLoopServing()
    {
        var screen = new WidgetTree();
        InvalidOperationException? refused = null;

        var agent = new ThreadOfItsOwn(() => refused = WhatReadingThrows());
        ServeUntil(screen, () => Volatile.Read(ref refused) is not null);
        var frames = _reads.FramesServed;
        agent.Join();

        Assert.Multiple(() =>
        {
            Assert.That(refused?.Message, Does.Contain("laid out"));
            Assert.That(_reads.AnswersWritten, Is.Zero);
            Assert.That(ServingOneMoreFrame(screen), Is.EqualTo(frames + 1));
        });
    }

    [Test]
    public void Read_APageBeyondWhatOneCopyOfAScreenHolds_IsRefusedBeforeAnyFrameIsAsked()
    {
        Assert.Multiple(() =>
        {
            Assert.That(
                () => _reads.Read(Stream.Null, limit: ScreenCopy.LargestLimit + 1),
                Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(_reads.FramesServed, Is.Zero);
        });
    }

    [Test]
    public void Read_TwoAgentsAskingAtOnce_AreBothAnsweredInFull()
    {
        var screen = AScreenWithAButton();

        var first = new ThreadOfItsOwn(() => _reads.Read(Stream.Null));
        var second = new ThreadOfItsOwn(() => _reads.Read(Stream.Null));
        ServeUntil(screen, () => _reads.AnswersWritten == 2);
        first.Join();
        second.Join();

        Assert.That(_reads.WidgetsAnswered, Is.EqualTo(2 * WidgetsOfTheScreen));
    }

    /// <summary>
    /// What a frame loop reads to know the screen owes an answer before it runs the frame that gives it: no
    /// ask waiting before an agent asks, one waiting once it has, and none again once a frame has served it.
    /// A loop that could not see a lodged ask would have to guess which of its frames answered one.
    /// </summary>
    [Test]
    public void AnAskIsWaitingForAFrame_FromNoAskToOneLodgedToOneServed_SaysWhichOfTheThreeItIs()
    {
        var screen = AScreenWithAButton();
        var nothingLodged = _reads.AnAskIsWaitingForAFrame;

        var agent = new ThreadOfItsOwn(() => _reads.Read(Stream.Null));
        var lodged = SpinWait.SpinUntil(() => _reads.AnAskIsWaitingForAFrame, (int)GiveUpAfterMilliseconds);
        ServeUntil(screen, () => _reads.AnswersWritten == 1);
        agent.Join();

        Assert.Multiple(() =>
        {
            Assert.That(nothingLodged, Is.False, "before an agent asked");
            Assert.That(lodged, Is.True, "once the agent had asked and no frame had served it");
            Assert.That(_reads.AnAskIsWaitingForAFrame, Is.False, "once a frame had served it");
        });
    }

    private static DrivenInput Clicking(string id) =>
        screen => screen.Click(id, AtMilliseconds);

    // A screen of one named button, which is enough to read back by ID and to click by ID.
    private static WidgetTree AScreenWithAButton()
    {
        var screen = new WidgetTree();
        screen.Add(
            WidgetTree.Root,
            screen.KindFor(WidgetTree.Button),
            new WidgetLayout { Height = RowHeight },
            new ButtonWidget("buy", new FixedAdvanceFontFace(), PixelSize),
            id: "buy");
        screen.LayOut(Screen, Screen);
        return screen;
    }

    private static string Written(MemoryStream json) => Encoding.UTF8.GetString(json.ToArray());

    // What a read throws, caught on the thread that asked: the screen is the frame loop's, so the agent never
    // touches it, and the exception is published for the loop to see rather than thrown on a thread nobody
    // joins until the loop has stopped.
    private InvalidOperationException? WhatReadingThrows()
    {
        try
        {
            _reads.Read(Stream.Null);
            return null;
        }
        catch (InvalidOperationException refused)
        {
            return refused;
        }
    }

    private long ServingOneMoreFrame(WidgetTree screen)
    {
        _reads.ServeTheFrame(screen, TheFrame);
        return _reads.FramesServed;
    }

    // The frame loop a host runs, on the test's own thread: one frame after another until the agent has what
    // it asked for. A loop that never satisfies it is a broken mechanism, not a slow machine, so this gives
    // up rather than hanging the suite.
    private void ServeUntil(WidgetTree screen, Func<bool> answered, long frame = TheFrame)
    {
        var giveUpAt = Environment.TickCount64 + GiveUpAfterMilliseconds;
        while (!answered())
        {
            _reads.ServeTheFrame(screen, frame);
            if (Environment.TickCount64 > giveUpAt)
            {
                throw new TimeoutException(
                    $"No frame of {_reads.FramesServed} answered the agent, which has {_reads.AnswersWritten} answers.");
            }

            Thread.Yield();
        }
    }

    /// <summary>
    /// A stream that holds the thread writing to it until the test lets it go, so a test can look at the
    /// frame loop while an answer is half written.
    /// </summary>
    private sealed class HeldWrites : Stream
    {
        private readonly object _gate = new();
        private bool _writing;
        private bool _letGo;

        public override bool CanRead => false;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        /// <summary>Whether a thread is held inside a write right now.</summary>
        public bool IsWriting
        {
            get
            {
                lock (_gate)
                {
                    return _writing;
                }
            }
        }

        /// <summary>Lets the held thread finish its write.</summary>
        public void LetGo()
        {
            lock (_gate)
            {
                _letGo = true;
                Monitor.PulseAll(_gate);
            }
        }

        public override void Flush()
        {
        }

        public override void Write(byte[] buffer, int offset, int count) => Hold();

        public override void Write(ReadOnlySpan<byte> buffer) => Hold();

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        private void Hold()
        {
            lock (_gate)
            {
                _writing = true;
                Monitor.PulseAll(_gate);
                while (!_letGo)
                {
                    Monitor.Wait(_gate, (int)GiveUpAfterMilliseconds);
                }
            }
        }
    }
}
