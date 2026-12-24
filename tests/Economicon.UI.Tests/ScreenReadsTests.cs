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
internal sealed class ScreenReadsTests
{
    private const int PixelSize = 2;
    private const int Screen = 64;
    private const int RowHeight = 8;
    private const long TheFrame = 7;
    private const long GiveUpAfterMilliseconds = 30_000;

    private ScreenReads _reads = new();

    // One fixture serves every test in it, and the counts a test reads are cumulative, so each test gets a
    // mechanism that has served nothing yet.
    [SetUp]
    public void AMechanismThatHasServedNothing() => _reads = new ScreenReads();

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

    // A screen of one named button, which is enough to read back by ID and to click by ID.
    private static WidgetTree AScreenWithAButton()
    {
        var screen = new WidgetTree();
        screen.Add(
            WidgetTree.Root,
            screen.KindFor(WidgetTree.Button),
            new WidgetLayout { Height = RowHeight },
            new ButtonWidget("buy", new FixedAdvanceFontFace(), PixelSize),
            "buy");
        screen.LayOut(Screen, Screen);
        return screen;
    }

    private static string Written(MemoryStream json) => Encoding.UTF8.GetString(json.ToArray());

    // The frame loop a host runs, on the test's own thread: one frame after another until the agent has what
    // it asked for. A loop that never satisfies it is a broken mechanism, not a slow machine, so this gives
    // up rather than hanging the suite.
    private void ServeUntil(WidgetTree screen, Func<bool> answered)
    {
        var giveUpAt = Environment.TickCount64 + GiveUpAfterMilliseconds;
        while (!answered())
        {
            _reads.ServeTheFrame(screen, TheFrame);
            if (Environment.TickCount64 > giveUpAt)
            {
                throw new TimeoutException(
                    $"No frame of {_reads.FramesServed} answered the agent, which has {_reads.AnswersWritten} answers.");
            }

            Thread.Yield();
        }
    }
}
