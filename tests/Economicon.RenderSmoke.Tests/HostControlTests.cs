// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Text;
using System.Text.Json;
using Economicon.Core;
using Economicon.DrivenHost;
using Economicon.Render;
using Economicon.Session;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.RenderSmoke.Tests;

// The method tests run a real host, and SDL's state is process-wide: one App may exist at a time, so this
// fixture never runs beside another.
[NonParallelizable]
public sealed class HostControlTests
{
    private static readonly string[] TheNamesAHostAnswers =
    [
        "world:tick",
        "world:pause",
        "world:resume",
        "world:step",
        "world:run-to",
        "world:state-hash",
        "world:screenshot",
        "host:stop",
    ];

    // A view of this run's own, opened by the test that captures it: the run opens none, so a picture of the
    // window holds nothing but the colour its frame was drawn in.
    private static readonly NamespacedId Panel = new("test:panel");

    // The tick the frame a picture is taken of showed. Any number does; this one is not zero, so a picture
    // answered with nothing at all cannot pass for it.
    private const long Captured = 7;

    private string _folder = null!;

    [SetUp]
    public void MakeARunFolder() =>
        _folder = Path.Combine(Path.GetTempPath(), "econ-host-control-" + Path.GetRandomFileName());

    [TearDown]
    public void RemoveTheRunFolder()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public void AskedFor_WithNoRunFolderNamed_CreatesNoServeAtAll()
    {
        var control = HostControl.AskedFor(null, _ => [], TextWriter.Null);

        Assert.Multiple(() =>
        {
            // No server means no listener, no token and no thread accepting clients: there is nothing to own
            // them. The folder a serve would have used is not even created, so no client can find this host.
            Assert.That(control, Is.Null);
            Assert.That(Directory.Exists(_folder), Is.False);
        });
    }

    [Test]
    public void AskedFor_WithARunFolderNamed_SaysWhereTheHostIsReachedAndWithWhatToken()
    {
        using var control = HostControl.AskedFor(_folder, _ => [], TextWriter.Null);

        var published = ConnectionFile.ReadFrom(_folder);
        Assert.Multiple(() =>
        {
            Assert.That(published?.Endpoint, Is.EqualTo(control!.Endpoint));
            Assert.That(published?.RunId, Is.EqualTo(Path.GetFileName(_folder)));
            Assert.That(published?.Token, Has.Length.EqualTo(43));
        });
    }

    [Test]
    public void AskedFor_WhenTheHostCloses_WithdrawsWhereItWasReached()
    {
        using (HostControl.AskedFor(_folder, _ => [], TextWriter.Null))
        {
            Assert.That(ConnectionFile.ReadFrom(_folder), Is.Not.Null);
        }

        Assert.That(Directory.GetFiles(_folder), Is.Empty);
    }

    [Test]
    public void MethodsFor_NamesOnlyWhatTheShippedClientAlreadyAsksFor()
    {
        using var run = new HostedRun();

        Assert.That(
            HostControl.MethodsFor(run.Ticks, run.Host.RequestStop, _folder).Select(method => method.Name),
            Is.EqualTo(TheNamesAHostAnswers));
    }

    [Test]
    public void MethodsFor_Tick_AnswersTheTickAndTheFramesTheHostHasDrawn()
    {
        using var run = new HostedRun();
        var paused = run.Ticks.Pause();
        var frames = run.Ticks.FramesDrawn;

        var answer = JsonDocument.Parse(Answer(run, "world:tick")).RootElement;

        Assert.Multiple(() =>
        {
            Assert.That(answer.GetProperty("tick").GetInt64(), Is.EqualTo(paused));
            Assert.That(answer.GetProperty("framesDrawn").GetInt64(), Is.EqualTo(frames));
        });
    }

    [Test]
    public void MethodsFor_Pause_HoldsTheRunAndNamesTheBoundary()
    {
        using var run = new HostedRun();

        var answer = Answer(run, "world:pause");

        Assert.That(answer, Is.EqualTo($$"""{"tick":{{run.Ticks.Tick}},"paused":true}"""));
    }

    [Test]
    public void MethodsFor_Resume_LetsTheRunGoOnAndSaysSo()
    {
        using var run = new HostedRun();
        var paused = run.Ticks.Pause();

        Assert.That(Answer(run, "world:resume"), Is.EqualTo($$"""{"tick":{{paused}},"paused":false}"""));
    }

    [Test]
    public void MethodsFor_Step_RunsOneTickAndStaysPaused()
    {
        using var run = new HostedRun();
        var paused = run.Ticks.Pause();

        Assert.That(Answer(run, "world:step"), Is.EqualTo($$"""{"tick":{{paused + 1}},"paused":true}"""));
    }

    [Test]
    public void MethodsFor_RunTo_RunsOnToTheTickItWasGiven()
    {
        using var run = new HostedRun();
        var paused = run.Ticks.Pause();

        var answer = Answer(run, "world:run-to", $$"""{"tick":{{paused + 5}}}""");

        Assert.That(answer, Is.EqualTo($$"""{"tick":{{paused + 5}},"paused":true}"""));
    }

    [Test]
    public void MethodsFor_RunTo_WithNoTickAsked_IsRefused()
    {
        using var run = new HostedRun();
        run.Ticks.Pause();

        Assert.That(
            Assert.Throws<InvalidOperationException>(() => Answer(run, "world:run-to"))!.Message,
            Does.Contain("tick"));
    }

    [Test]
    public void MethodsFor_StateHash_AnswersTheHashAndTheTickItWasTakenAt()
    {
        using var run = new HostedRun();
        var paused = run.Ticks.Pause();
        var (_, hash) = run.Ticks.StateHash();

        Assert.That(
            Answer(run, "world:state-hash"),
            Is.EqualTo($$"""{"tick":{{paused}},"stateHash":"{{hash:x16}}"}"""));
    }

    // The screenshot must be the picture of the frame the host was showing when it was asked, not of a frame
    // drawn for the answer: the run is held at a tick, one frame is drawn in a colour only that tick gives,
    // and the file must hold that colour at the host's own size even though frames go on being drawn in the
    // run's ordinary colour while the capture is written.
    [Test]
    public void MethodsFor_Screenshot_WritesThePictureOfTheFrameTheHostWasShowing()
    {
        using var run = new HostedRun();
        Directory.CreateDirectory(_folder);
        var paused = run.Ticks.Pause();
        run.Ticks.Draw(ColourOfTick(paused));

        // The renderer keeps one report and writes each frame into it, so the frame just drawn is read out
        // before the screenshot draws any more.
        var drawn = JsonDocument.Parse(run.Host.Report.ToJson())
            .RootElement.GetProperty("render")
            .GetProperty("submittedFrame")
            .GetInt64();
        var answer = JsonDocument.Parse(Answer(run, "world:screenshot")).RootElement;

        var tick = answer.GetProperty("tick").GetInt64();
        var path = answer.GetProperty("path").GetString()!;
        var written = new PngDecoder().Read(File.ReadAllBytes(path), path);
        TestContext.Out.WriteLine(answer.ToString());
        Assert.Multiple(() =>
        {
            Assert.That(tick, Is.EqualTo(paused));
            Assert.That(answer.GetProperty("frame").GetInt64(), Is.EqualTo(drawn), "the frame captured");
            Assert.That((written.Width, written.Height), Is.EqualTo(run.Host.Size));
            Assert.That(answer.GetProperty("width").GetInt32(), Is.EqualTo(written.Width));
            Assert.That(answer.GetProperty("height").GetInt32(), Is.EqualTo(written.Height));
            Assert.That(answer.GetProperty("bytes").GetInt64(), Is.EqualTo(new FileInfo(path).Length));
            Assert.That(
                PixelsOtherThan(written.Pixels.Span, ColourOfTick(tick)), Is.Zero, "pixels of the tick's colour");
        });
    }

    // A picture of one view is the view's own, not the window's: the run is held at a tick and one frame is
    // drawn in that tick's colour, so a picture that merely copied the window would hold that colour instead
    // of the fresh surface this capture draws into, and the view must be handed the size that was asked for.
    [Test]
    public void MethodsFor_Screenshot_OfAView_DrawsThatViewAtTheSizeAsked()
    {
        using var run = new HostedRun();
        Directory.CreateDirectory(_folder);
        var drawnAt = new List<(int Width, int Height)>();
        run.Host.OpenView(Panel, frame => drawnAt.Add(frame.SizeInPixels));
        var paused = run.Ticks.Pause();
        run.Ticks.Draw(ColourOfTick(paused));
        var answer = JsonDocument.Parse(
            Answer(run, "world:screenshot", $$"""{"view":"{{Panel}}","width":6,"height":3}""")).RootElement;

        var path = answer.GetProperty("path").GetString()!;
        var written = new PngDecoder().Read(File.ReadAllBytes(path), path);
        TestContext.Out.WriteLine(answer.ToString());
        Assert.Multiple(() =>
        {
            Assert.That(answer.GetProperty("view").GetString(), Is.EqualTo(Panel.ToString()));
            Assert.That(answer.GetProperty("tick").GetInt64(), Is.EqualTo(paused));
            Assert.That((answer.GetProperty("width").GetInt32(), answer.GetProperty("height").GetInt32()),
                Is.EqualTo((6, 3)));
            Assert.That((written.Width, written.Height), Is.EqualTo((6, 3)), "the picture written");
            Assert.That(answer.GetProperty("bytes").GetInt64(), Is.EqualTo(new FileInfo(path).Length));
            // Ordinary frames go on being drawn while the file is written, each at the window's own size.
            Assert.That(
                drawnAt.Where(at => at != run.Host.Size), Is.EqualTo(new[] { (6, 3) }), "what the view drew at");
            Assert.That(
                PixelsOtherThan(written.Pixels.Span, HostedRun.Clear), Is.Zero, "pixels of the run's colour");
        });
    }

    // The tick a picture is answered with is the tick its pixels came from. Every frame reads the world's
    // newest publication, and frames go on being drawn while the file is written, so a run whose world is
    // advancing has a newer tick to offer by the time the picture is closed; reading it then would label the
    // pixels with state they never showed. The host keeps one report, which is why the read has to be the
    // first thing after the capture is accepted (work/m4-control-screenshots/progress.md, T13).
    [Test]
    public void Screenshot_WhileTheWorldGoesOnPublishing_AnswersTheTickItsPixelsCameFrom()
    {
        using var run = new HostedRun();
        Directory.CreateDirectory(_folder);
        var publication = new PublicationHandover<long>(PublicationHandover<long>.MinimumBufferCount, 1);
        run.Host.OpenView(Panel, publication, () => { }, () => { }, (_, _) => { });
        Publish(publication, Captured);
        run.Ticks.Draw(HostedRun.Clear);

        using var advancing = new AWorldThatGoesOnPublishing(publication, Captured);
        var shot = run.Ticks.Screenshot(Path.Combine(_folder, "shown.png"));

        // A frame of the test's own reads what the world has reached by now. The capture's own wait draws
        // frames too, but a file written before its first one leaves the report standing at the tick the
        // picture was taken of, and the newer tick this test is about would go unseen (progress.md, T19).
        run.Ticks.Draw(HostedRun.Clear);
        Assert.Multiple(() =>
        {
            Assert.That(
                run.Host.Report.PublicationTick,
                Is.GreaterThan(Captured),
                "the world published on while the file was written, so a later tick was there to be answered with");
            Assert.That(shot.ShownTick, Is.EqualTo(Captured), "the tick the captured frame showed");
        });
    }

    // The window's own picture is still the host's, and an answer about it says which view it is of: none.
    [Test]
    public void MethodsFor_Screenshot_OfTheWindow_NamesNoView()
    {
        using var run = new HostedRun();
        Directory.CreateDirectory(_folder);
        run.Ticks.Draw(HostedRun.Clear);

        var answer = JsonDocument.Parse(Answer(run, "world:screenshot")).RootElement;

        Assert.That(answer.GetProperty("view").ValueKind, Is.EqualTo(JsonValueKind.Null), answer.ToString());
    }

    [Test]
    public void MethodsFor_Screenshot_OfAViewTheHostHasNotOpened_IsRefusedNamingIt()
    {
        using var run = new HostedRun();
        Directory.CreateDirectory(_folder);
        run.Ticks.Draw(HostedRun.Clear);

        var refusal = Assert.Throws<ArgumentException>(() =>
            Answer(run, "world:screenshot", $$"""{"view":"{{Panel}}","width":6,"height":3}"""))!;

        Assert.Multiple(() =>
        {
            Assert.That(refusal.Message, Does.Contain(Panel.ToString()));
            Assert.That(Directory.GetFiles(_folder), Is.Empty, "nothing written");
        });
    }

    [TestCase("""{"view":"test:panel"}""", "width")]
    [TestCase("""{"view":"test:panel","width":6}""", "height")]
    [TestCase("""{"width":6,"height":3}""", "view")]
    public void MethodsFor_Screenshot_WithHalfOfAViewAsked_IsRefusedSayingWhatIsMissing(
        string arguments, string missing)
    {
        using var run = new HostedRun();
        Directory.CreateDirectory(_folder);
        run.Ticks.Draw(HostedRun.Clear);

        var refusal = Assert.Throws<InvalidOperationException>(() => Answer(run, "world:screenshot", arguments))!;

        Assert.Multiple(() =>
        {
            Assert.That(refusal.Message, Does.Contain(missing));
            Assert.That(Directory.GetFiles(_folder), Is.Empty, "nothing written");
        });
    }

    // 4294967296 is 2^32: cast to an int it is 0, and 4294967302 is 6, so a size past what an int holds
    // would otherwise be answered as a picture of a size nobody asked for.
    [TestCase("""{"view":"test:panel","width":4294967302,"height":3}""", "width")]
    [TestCase("""{"view":"test:panel","width":6,"height":4294967299}""", "height")]
    public void MethodsFor_Screenshot_OfAViewBiggerThanAWholeNumberOfPixels_IsRefusedRatherThanWrapped(
        string arguments, string refused)
    {
        using var run = new HostedRun();
        Directory.CreateDirectory(_folder);
        run.Host.OpenView(Panel, _ => { });
        run.Ticks.Draw(HostedRun.Clear);

        var refusal = Assert.Throws<InvalidOperationException>(() => Answer(run, "world:screenshot", arguments))!;

        Assert.Multiple(() =>
        {
            Assert.That(refusal.Message, Does.Contain(refused));
            Assert.That(Directory.GetFiles(_folder), Is.Empty, "nothing written");
        });
    }
    // The size a game runs at: the fast tests above capture small pictures, so nothing else proves a capture
    // of the full window size is within the renderer's limits and really written.
    [Test]
    [Category("Slow")]
    public void MethodsFor_Screenshot_OfAViewAtTheSizeAGameRunsAt_WritesEveryPixel()
    {
        using var run = new HostedRun();
        Directory.CreateDirectory(_folder);
        run.Host.OpenView(Panel, _ => { });
        run.Ticks.Draw(HostedRun.Clear);

        var answer = JsonDocument.Parse(
            Answer(run, "world:screenshot", $$"""{"view":"{{Panel}}","width":2560,"height":1440}""")).RootElement;

        var path = answer.GetProperty("path").GetString()!;
        var written = new PngDecoder().Read(File.ReadAllBytes(path), path);
        Assert.Multiple(() =>
        {
            Assert.That((written.Width, written.Height), Is.EqualTo((2560, 1440)));
            Assert.That(
                PixelsOtherThan(written.Pixels.Span, HostedRun.Clear), Is.Zero, "pixels of the run's colour");
        });
    }

    // A client can see what the run's frames cost without taking a picture at all, which is what the cost of
    // a capture is read against: the longest frame since it last asked, and how many frames that is of. The
    // bug this catches is a window answering only for its captures, leaving nothing to compare them with.
    [Test]
    public void MethodsFor_Tick_ReportsTheLongestFrameSinceItWasLastAsked()
    {
        using var run = new HostedRun();
        for (var frame = 0; frame < 4; frame++)
        {
            run.Ticks.Draw(HostedRun.Clear);
        }

        var drawn = JsonDocument.Parse(Answer(run, "world:tick")).RootElement;

        var again = JsonDocument.Parse(Answer(run, "world:tick")).RootElement;
        TestContext.Out.WriteLine($"{drawn} then {again}");
        Assert.Multiple(() =>
        {
            Assert.That(drawn.GetProperty("framesTimed").GetInt32(), Is.GreaterThan(0), "frames timed");
            Assert.That(drawn.GetProperty("framesUntimed").GetInt32(), Is.Zero, "frames left untimed");
            Assert.That(drawn.GetProperty("longestFrameMilliseconds").GetDouble(), Is.GreaterThan(0), "longest");

            // Asked twice with no frame drawn between, the second answer is of no frames at all: each answer
            // covers the frames since the last one, so two asks never report one frame twice.
            Assert.That(again.GetProperty("framesTimed").GetInt32(), Is.Zero, "frames timed again");
            Assert.That(again.GetProperty("longestFrameMilliseconds").GetDouble(), Is.Zero, "longest again");
        });
    }

    // What the owner's PC acceptance is read from (work/m4-control-screenshots/goal.md): every picture's own
    // answer says what it cost, from the accepted request to the file being closed, and the longest GPU frame
    // the run completed while it was written. Without it a run proves a picture but says nothing about
    // whether frames kept their budget while it was taken.
    [Test]
    public void MethodsFor_Screenshot_ReportsWhatTakingItCost()
    {
        using var run = new HostedRun();
        Directory.CreateDirectory(_folder);
        run.Ticks.Draw(HostedRun.Clear);

        var answer = JsonDocument.Parse(Answer(run, "world:screenshot")).RootElement;

        TestContext.Out.WriteLine(answer.ToString());
        Assert.Multiple(() =>
        {
            Assert.That(answer.GetProperty("tookMilliseconds").GetDouble(), Is.GreaterThan(0), "what it took");
            Assert.That(
                answer.GetProperty("longestFrameMilliseconds").GetDouble(),
                Is.GreaterThanOrEqualTo(0),
                "the longest frame");
            Assert.That(answer.GetProperty("framesTimed").GetInt32(), Is.GreaterThanOrEqualTo(0), "frames timed");
            // Nothing a one-frame-at-a-time reader can lose: the run reads each completion as it draws.
            Assert.That(answer.GetProperty("framesUntimed").GetInt32(), Is.Zero, "frames left untimed");
        });
    }

    // A 2560x1440 picture takes long enough to write that the run draws frames while it is written, and a
    // report that timed none of them would say nothing about the frame budget during the very capture the
    // owner's PC acceptance is about. Slow, because only the full size is written slowly enough.
    [Test]
    [Category("Slow")]
    public void MethodsFor_Screenshot_OfAViewAtTheSizeAGameRunsAt_TimesTheFramesDrawnWhileItIsWritten()
    {
        using var run = new HostedRun();
        Directory.CreateDirectory(_folder);
        run.Host.OpenView(Panel, _ => { });
        run.Ticks.Draw(HostedRun.Clear);

        var answer = JsonDocument.Parse(
            Answer(run, "world:screenshot", $$"""{"view":"{{Panel}}","width":2560,"height":1440}""")).RootElement;

        TestContext.Out.WriteLine(answer.ToString());
        Assert.Multiple(() =>
        {
            Assert.That(answer.GetProperty("framesTimed").GetInt32(), Is.GreaterThan(0), "frames timed");
            Assert.That(answer.GetProperty("framesUntimed").GetInt32(), Is.Zero, "frames left untimed");
            Assert.That(
                answer.GetProperty("longestFrameMilliseconds").GetDouble(), Is.GreaterThan(0), "the longest frame");
        });
    }

    [Test]
    public void MethodsFor_Stop_EndsTheHostAndSaysSo()
    {
        using var run = new HostedRun();

        var answer = Answer(run, "host:stop");

        Assert.Multiple(() =>
        {
            Assert.That(run.Host.StopRequested, Is.True);
            Assert.That(answer, Is.EqualTo("""{"stopping":true}"""));
        });
    }

    private string Answer(HostedRun run, string name, string? arguments = null)
    {
        var method = HostControl.MethodsFor(run.Ticks, run.Host.RequestStop, _folder).Single(m => string.Equals(m.Name, name, StringComparison.Ordinal)).Method;
        var request = new ControlRequest(
            name, default, arguments is null ? default : Encoding.UTF8.GetBytes(arguments));
        var written = new ArrayBufferWriter<byte>();
        using (var result = new Utf8JsonWriter(written))
        {
            method(request, result);
        }

        return Encoding.UTF8.GetString(written.WrittenSpan);
    }

    // A colour no other tick gives, so a picture of the wrong frame cannot pass for the right one.
    private static Rgba ColourOfTick(long tick) => new((byte)(17 + tick), 200, 40, 255);

    // Counted rather than compared byte for byte, so a failure says how much of the picture is wrong.
    private static int PixelsOtherThan(ReadOnlySpan<byte> pixels, Rgba colour)
    {
        var wrong = 0;
        for (var at = 0; at + 3 < pixels.Length; at += 4)
        {
            if (pixels[at] != colour.Red
                || pixels[at + 1] != colour.Green
                || pixels[at + 2] != colour.Blue
                || pixels[at + 3] != colour.Alpha)
            {
                wrong++;
            }
        }

        return wrong;
    }

    private static void Publish(PublicationHandover<long> publication, long tick)
    {
        publication.RowsToFill()[0] = tick;
        publication.Publish(tick, 1);
    }

    // A world on its own thread, publishing one tick after another for as long as it is kept: the sim side
    // of a hand-over belongs to one thread, and this is the thread a running simulation would publish from.
    private sealed class AWorldThatGoesOnPublishing : IDisposable
    {
        // A bound on a thread the operating system never runs, so the test fails instead of hanging. It is
        // not a speed limit: one publication is two writes (progress.md, T16).
        private static readonly TimeSpan LongestWaitForTheFirstPublication = TimeSpan.FromSeconds(30);

        private readonly CancellationTokenSource _stopped = new();
        private readonly ManualResetEventSlim _published = new();
        private readonly Thread _thread;

        internal AWorldThatGoesOnPublishing(PublicationHandover<long> publication, long from)
        {
            _thread = new Thread(() =>
            {
                for (var tick = from + 1; !_stopped.IsCancellationRequested; tick++)
                {
                    Publish(publication, tick);
                    _published.Set();
                }
            })
            {
                IsBackground = true,
                Name = "a world that goes on",
            };
            _thread.Start();

            // The world has gone on by at least one tick before the caller looks, so a frame of the caller's
            // own has a newer publication to read whatever the operating system does with this thread. Waited
            // for here rather than hoped for: on a busy PC the thread can miss the whole window the caller
            // measures, and the caller would then be reading a world that never advanced.
            Assert.That(
                _published.Wait(LongestWaitForTheFirstPublication),
                Is.True,
                "the world published nothing at all");
        }

        public void Dispose()
        {
            _stopped.Cancel();
            _thread.Join();
            _published.Dispose();
            _stopped.Dispose();
        }
    }
}
