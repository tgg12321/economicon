// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Economicon.Cli.Tests;
using SampleScene.Run;
using NUnit.Framework;

namespace SampleScene.Control.Tests;

/// <summary>
/// The sample driven the way a developer and CI drive it: started with <c>--control</c>, found through the
/// connection file it leaves in its run folder, and stepped and pictured by the client that ships. The run
/// is a game's own executable, so what holds here is what holds for a game built on the engine.
/// </summary>
/// <remarks>
/// Not parallel: the run owns a real device, and SDL's state is process-wide, so one host may exist at a
/// time in this assembly. Slow: each case loads the sample's packs, makes that device and draws the scene
/// ready before a client reaches it, which is seconds and not the fast tier's one (.claude/rules/tests.md).
/// </remarks>
[TestFixture]
[NonParallelizable]
[Category("Slow")]
public sealed class SampleSceneControlTests
{
    // The scene's own publication, which the sample's module registers and its view is opened under.
    private const string SceneView = "sample:scene";

    // The action the packs bind a key to, which one press of moves every figure along the pack's colours.
    private const string Recolour = "sample:scene-recolour";

    // One value of the scene a client reads: how far east the scene's first figure stands, which is a
    // decimal number, so reading it also shows the run printing one.
    private const string SceneEast = "sample:scene-east/0#1/0";

    // Small enough to draw in a moment on any machine, and the shape of the picture a reference is taken at.
    private const int Width = 256;
    private const int Height = 128;

    // How many ticks the client steps one at a time before it reads where the run has got to.
    private const int Steps = 10;

    // The tick a held run is started at: enough ticks for the scene to have published figures, and few
    // enough that a machine reaches it in a moment.
    private const long HeldAt = 25;

    // The speed a resumed run goes back to, which is the speed the host starts at.
    private const int ScheduledTicksASecond = 20;

    // How long a resumed run is given to run ten ticks of its own, which is half a second at its own speed.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private string _folder = null!;

    [SetUp]
    public void NameARunFolder() =>
        _folder = Path.Combine(Path.GetTempPath(), "sample-control-" + Path.GetRandomFileName());

    [TearDown]
    public void RemoveTheRunFolder()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public void ControlledRun_OfADevelopmentBuild_AnswersTheHitchCaptureItArmedWithTheFrame()
    {
        // The program a developer runs watches its own frames for hitches, and what the profiler panel lists
        // an agent reads as numbers off the same run (.claude/rules/visibility.md).
        using var run = ControlledRun.Start(_folder, Width, Height);
        using var client = ControlCaller.ConnectTo(_folder);

        // A frame first, so the report is of a run that has drawn one; the run is left to the fixture to
        // stop, as it is for a test that fails before it gets there.
        _ = client.Call("world:step");
        var hitches = Result(client.Call("host:frame")).GetProperty("hitches");

        Assert.Multiple(() =>
        {
            Assert.That(
                hitches.GetProperty("budgetMilliseconds").GetDouble(),
                Is.GreaterThan(0),
                "a capture is armed, with the budget a frame has to pass to be a hitch");
            Assert.That(hitches.GetProperty("total").GetInt32(), Is.GreaterThanOrEqualTo(0));
            Assert.That(hitches.GetProperty("captured").ValueKind, Is.EqualTo(JsonValueKind.Array));
        });
    }

    [Test]
    public void ControlledRun_AskedForItsFrame_SaysWhyItsLateFramesWereLate()
    {
        // An agent with no window to look at reads the cause of a late frame and what the run's frames were
        // put down to off the frame it is served, and nothing has to be switched on for it
        // (work/even-frames/goal.md, *A late frame says why*; docs/formats/late-frames.md).
        using var run = ControlledRun.Start(_folder, Width, Height);
        using var client = ControlCaller.ConnectTo(_folder);

        _ = client.Call("world:step");
        var frame = Result(client.Call("host:frame"));

        var late = frame.GetProperty("lateFrames");
        var went = frame.GetProperty("whereTheFrameWent");
        var slowest = frame.GetProperty("slowestView");
        Assert.Multiple(() =>
        {
            Assert.That(
                slowest.GetProperty("view").GetString(),
                Is.EqualTo(SceneView),
                "the view the frame's drawing went longest into, named as the game named it");
            Assert.That(
                slowest.GetProperty("cpuTimeMilliseconds").GetDouble(),
                Is.GreaterThan(0),
                "with what that view's own drawing cost the frame");
            Assert.That(
                late.GetProperty("budgetMilliseconds").GetDouble(),
                Is.GreaterThan(0),
                "the counting is armed, with the budget a frame has to stay inside");
            Assert.That(late.GetProperty("total").GetInt32(), Is.GreaterThanOrEqualTo(0));
            Assert.That(late.GetProperty("latestCause").GetString(), Is.Not.Null.And.Not.Empty);
            Assert.That(
                late.GetProperty("causes").EnumerateObject().Sum(cause => cause.Value.GetInt32()),
                Is.EqualTo(late.GetProperty("total").GetInt32()),
                "every late frame is under exactly one cause");
            Assert.That(
                went.GetProperty("cpuTimeMilliseconds").GetDouble(),
                Is.GreaterThan(0),
                "and the numbers the cause is judged from are there beside it");
        });
    }

    [Test]
    public void ControlledRun_AskedForItsFrame_SaysHowTheWindowsFirstPictureCameOut()
    {
        // An agent with no window to look at reads from the run itself how the opening went, at any point of
        // it, thousands of frames later (.claude/rules/visibility.md). What that reading promises is the
        // narrow thing the engine can promise: it is the run's very first submission, with that frame's own
        // counts, and it is kept unchanged while the frames go on. It does not promise any count is zero.
        // Whether the simulation had published anything by the time the first frame was begun, and whether
        // the art of what it published had reached the GPU, are races the engine deliberately does not wait
        // on - a frame never waits for an upload - so on this machine the first picture holds the whole
        // scene, nothing of it, or part of it, by how the threads fell out (docs/formats/late-frames.md,
        // *The first picture*). What the engine does owe the opening is tested where it is race-free, on a
        // host with no art at all: GameHostTests.NextFrame_TheFirstOfAHost_PutsTheRectangleItsViewDrewInThePicture.
        using var run = ControlledRun.Start(_folder, Width, Height);
        using var client = ControlCaller.ConnectTo(_folder);

        var opening = Result(client.Call("host:frame"));
        var first = opening.GetProperty("firstPicture");
        var settled = opening.GetProperty("render");
        var later = FirstPictureAfterMoreFrames(client, settled.GetProperty("submittedFrame").GetInt64());

        Assert.Multiple(() =>
        {
            Assert.That(first.GetProperty("frame").GetInt64(), Is.EqualTo(1), "the run's own first picture");
            Assert.That(
                settled.GetProperty("spritesSkipped").GetInt32(),
                Is.Zero,
                "and whatever the opening was missing has arrived by the time a client reaches the run");
            Assert.That(
                settled.GetProperty("spritesDrawn").GetInt32(),
                Is.Positive,
                "which is a settled frame drawing the scene whole");
            Assert.That(
                later,
                Is.EqualTo(first.GetRawText()),
                "and the opening's own reading is kept, not written over by the frames after it");
        });
    }

    [Test]
    public void ControlledRun_DrivenByTheClientThatShips_StepsTheWorldAndPicturesBothWays()
    {
        using var run = ControlledRun.Start(_folder, Width, Height);
        using var client = ControlCaller.ConnectTo(_folder);

        var paused = TickOf(client.Call("world:pause"));
        for (var step = 0; step < Steps; step++)
        {
            _ = client.Call("world:step");
        }

        var stepped = TickOf(client.Call("world:tick"));
        var hashed = client.Call("world:state-hash");
        var reached = TickOf(client.Call("world:run-to", arguments: $$"""{"tick":{{stepped + 5}}}"""));
        var window = Picture(client.Call("world:screenshot"));
        var view = Picture(client.Call(
            "world:screenshot",
            arguments: $$"""{"view":"{{SceneView}}","width":{{Width}},"height":{{Height}}}"""));
        _ = client.Call("host:stop");

        Assert.Multiple(() =>
        {
            Assert.That(stepped, Is.EqualTo(paused + Steps), "ten steps are ten ticks from the pause");
            Assert.That(hashed, Does.Contain("stateHash"), "the paused world answers for its own state");
            Assert.That(reached, Is.EqualTo(stepped + 5), "the run stops exactly where it was sent");
            Assert.That(window.Bytes, Is.GreaterThan(0), "a picture of the window frame was written");
            Assert.That((window.Width, window.Height), Is.EqualTo((Width, Height)));
            Assert.That(view.Bytes, Is.GreaterThan(0), "a picture of the scene's own view was written");
            Assert.That((view.Width, view.Height), Is.EqualTo((Width, Height)));
            Assert.That(view.Path, Is.Not.EqualTo(window.Path), "each picture of a run gets a file of its own");
        });

        Assert.That(run.FinishesWell(), Is.EqualTo(ExitCode.Ok), "the run ends where a client stopped it");
    }

    // What an agent looks at the running game's state with (.claude/rules/visibility.md): the same bounded
    // page the engine's own tools print, answered by the run's simulation owner at the boundary it is held
    // at, so what a client reads is of one tick and never of a world half a tick along.
    [Test]
    public void ControlledRun_AskedForAPageOfItsState_AnswersItAtTheTickItIsHeldAt()
    {
        using var run = ControlledRun.StartAt(_folder, Width, Height, HeldAt);
        using var client = ControlCaller.ConnectTo(_folder);

        var paused = TickOf(client.Call("world:pause"));
        var table = Result(client.Call("world:query", id: 2, arguments: """{"query":"ids","limit":4}"""));
        var value = Result(client.Call("world:query", id: 3, arguments: $$"""{"query":"{{SceneEast}}"}"""));
        _ = client.Call("host:stop", id: 4);

        Assert.Multiple(() =>
        {
            Assert.That(table.GetProperty("tick").GetInt64(), Is.EqualTo(paused));
            Assert.That(table.GetProperty("state").GetProperty("ids").GetArrayLength(),
                Is.EqualTo(4), "the ID table is answered a bounded page at a time");
            Assert.That(table.GetProperty("state").GetProperty("next").GetInt32(),
                Is.EqualTo(4), "and says where the next page of it starts");
            Assert.That(value.GetProperty("tick").GetInt64(), Is.EqualTo(paused),
                "every answer is of the boundary the run is held at");
            Assert.That(value.GetProperty("state").GetProperty("store").GetString(),
                Is.EqualTo("sample:scene-east"));
            Assert.That(value.GetProperty("state").GetProperty("value").GetDouble(),
                Is.Positive, "and holds the one value asked for, printed as a decimal number");
        });

        Assert.That(run.FinishesWell(), Is.EqualTo(ExitCode.Ok));
    }

    [Test]
    public void ControlledRun_StartedAtATick_ShowsThatTickUntilAClientDrivesItOn()
    {
        using var run = ControlledRun.StartAt(_folder, Width, Height, HeldAt);
        using var client = ControlCaller.ConnectTo(_folder);

        var held = Picture(client.Call("world:screenshot"));
        var paused = TickOf(client.Call("world:pause", id: 2));
        var reached = TickOf(client.Call("world:run-to", id: 3, arguments: $$"""{"tick":{{paused + Steps}}}"""));
        var driven = Picture(client.Call("world:screenshot", id: 4));
        _ = client.Call("host:stop", id: 5);

        Assert.Multiple(() =>
        {
            Assert.That(held.ShownTick, Is.EqualTo(HeldAt), "a run serves the tick its line asked for, not a later one");
            Assert.That(driven.ShownTick, Is.EqualTo(HeldAt + Steps), "and the tick the client drove it to");
        });

        Assert.That(run.FinishesWell(), Is.EqualTo(ExitCode.Ok));
    }

    [Test]
    public void ControlledRun_Resumed_RunsOnAtTheSpeedItWasGiven()
    {
        using var run = ControlledRun.StartAt(_folder, Width, Height, HeldAt);
        using var client = ControlCaller.ConnectTo(_folder);

        var watched = Stopwatch.StartNew();
        var released = TickOf(client.Call("world:resume"));
        var ranOn = SpinWait.SpinUntil(() => TickOf(client.Call("world:tick", id: 2)) > released + Steps, Patience);
        var ticked = TickOf(client.Call("world:tick", id: 3)) - released;
        var measured = watched.Elapsed;
        _ = client.Call("host:stop", id: 4);

        Assert.Multiple(() =>
        {
            Assert.That(ranOn, Is.True, $"a resumed run reached {Steps} more ticks on its own within {Patience}");

            // The stretch is timed from before the resume was asked for, so the rate it reads can only be
            // lower than the rate the run kept: a reading anywhere near the scheduled speed is that schedule.
            // A run let off its clock altogether reads six orders of magnitude above it.
            Assert.That(
                ticked / measured.TotalSeconds,
                Is.LessThan(2 * ScheduledTicksASecond),
                $"a resumed run advances at about {ScheduledTicksASecond} ticks a second, not as fast as the processor allows");
        });

        Assert.That(run.FinishesWell(), Is.EqualTo(ExitCode.Ok));
    }

    // The frames a client is told about are every frame the run drew, not only the ones it drew while a
    // request of its own waited: a run serving a paused world goes on drawing, and a count that left those
    // out would tell an agent a run of hundreds of frames had drawn a handful (goal.md, Visibility).
    [Test]
    public void Tick_WhileTheRunServesAPausedWorld_CountsTheFramesItGoesOnDrawing()
    {
        using var run = ControlledRun.StartAt(_folder, Width, Height, HeldAt);
        using var client = ControlCaller.ConnectTo(_folder);
        _ = client.Call("world:pause");

        var drawn = FramesDrawnOf(client.Call("world:tick", id: 2));
        var grew = SpinWait.SpinUntil(
            () => FramesDrawnOf(client.Call("world:tick", id: 3)) > drawn + Steps, Patience);
        _ = client.Call("host:stop", id: 4);

        Assert.That(grew, Is.True, $"a paused run drew {Steps} more frames of its own within {Patience}");
        Assert.That(run.FinishesWell(), Is.EqualTo(ExitCode.Ok));
    }

    [Test]
    public void ControlledRun_StartedWithAPress_IsHeldOnTheTickItsRecolourRan()
    {
        using var run = ControlledRun.StartAt(_folder, Width, Height, HeldAt, modded: true, press: true);
        using var client = ControlCaller.ConnectTo(_folder);

        var held = Picture(client.Call("world:screenshot"));
        _ = client.Call("host:stop", id: 2);

        Assert.That(
            held.ShownTick,
            Is.EqualTo(HeldAt + 1),
            "the command the pressed key asked for runs the tick after the one it was pressed on");
        Assert.That(run.FinishesWell(), Is.EqualTo(ExitCode.Ok));
    }

    [Test]
    public void Screenshot_AskedToPressABoundAction_PicturesTheFrameThatAnsweredIt()
    {
        using var run = ControlledRun.StartAt(_folder, Width, Height, HeldAt, modded: true, press: true);
        using var client = ControlCaller.ConnectTo(_folder);

        var quiet = Picture(client.Call("world:screenshot"));
        var pressed = Picture(client.Call("world:screenshot", id: 2, arguments: $$"""{"press":"{{Recolour}}"}"""));
        _ = client.Call("host:stop", id: 3);

        Assert.Multiple(() =>
        {
            Assert.That(pressed.ShownTick, Is.EqualTo(quiet.ShownTick), "a press runs no tick of its own");
            Assert.That(
                Fingerprint(pressed.Path),
                Is.Not.EqualTo(Fingerprint(quiet.Path)),
                "the picture carries the mark the frame drew for the press");
        });

        Assert.That(run.FinishesWell(), Is.EqualTo(ExitCode.Ok));
    }

    [Test]
    public void Screenshot_AskedToPressAnActionNoPackBinds_RefusesAndGoesOnServing()
    {
        using var run = ControlledRun.Start(_folder, Width, Height);
        using var client = ControlCaller.ConnectTo(_folder);

        var refused = client.Call("world:screenshot", arguments: """{"press":"sample:nothing"}""");
        var answered = client.Call("world:tick", id: 2);
        _ = client.Call("host:stop", id: 3);

        Assert.Multiple(() =>
        {
            Assert.That(refused, Does.Contain("sample:nothing"), "the refusal names the action nothing binds");
            Assert.That(answered, Does.Contain("tick"), "a refused press leaves the serve answering");
        });

        Assert.That(run.FinishesWell(), Is.EqualTo(ExitCode.Ok));
    }

    [Test]
    public void ControlledRun_AskedForAViewItNeverOpened_RefusesAndGoesOnServing()
    {
        using var run = ControlledRun.Start(_folder, Width, Height);
        using var client = ControlCaller.ConnectTo(_folder);

        var refused = client.Call(
            "world:screenshot", arguments: $$"""{"view":"sample:nothing","width":{{Width}},"height":{{Height}}}""");
        var answered = client.Call("world:tick", id: 2);
        _ = client.Call("host:stop", id: 3);

        Assert.Multiple(() =>
        {
            Assert.That(refused, Does.Contain("sample:nothing").And.Contain(SceneView));
            Assert.That(answered, Does.Contain("tick"), "a refused picture leaves the serve answering");
        });

        Assert.That(run.FinishesWell(), Is.EqualTo(ExitCode.Ok));
    }

    [Test]
    public void ControlledRun_WithNoClientAsking_WritesNoPictureOfItsOwn()
    {
        using var run = ControlledRun.Start(_folder, Width, Height);
        using (var client = ControlCaller.ConnectTo(_folder))
        {
            _ = client.Call("host:stop");
        }

        Assert.That(run.FinishesWell(), Is.EqualTo(ExitCode.Ok));
        Assert.That(
            Directory.GetFiles(_folder),
            Is.Empty,
            "a run nobody asked for a picture leaves nothing but the connection file it took away");
    }

    // A picture by its own bytes, so a comparison that fails names two hashes and not two PNGs.
    private static string Fingerprint(string picture) =>
        Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(picture)));

    // The firstPicture reading taken again once the run has submitted more frames, so what is compared is
    // the same object a later reader sees and not the same answer read twice.
    private static string FirstPictureAfterMoreFrames(Economicon.Cli.ControlClient client, long submitted)
    {
        var waited = Stopwatch.StartNew();
        while (waited.Elapsed < Patience)
        {
            var frame = Result(client.Call("host:frame"));
            if (frame.GetProperty("render").GetProperty("submittedFrame").GetInt64() > submitted)
            {
                return frame.GetProperty("firstPicture").GetRawText();
            }
        }

        Assert.Fail($"The run submitted no frame past {submitted} within {Patience}.");
        return string.Empty;
    }

    private static long TickOf(string answer) => Result(answer).GetProperty("tick").GetInt64();

    private static long FramesDrawnOf(string answer) => Result(answer).GetProperty("framesDrawn").GetInt64();

    private static (string Path, int Width, int Height, long Bytes, long? ShownTick) Picture(string answer)
    {
        var result = Result(answer);
        var shown = result.GetProperty("shownTick");
        return (
            result.GetProperty("path").GetString()!,
            result.GetProperty("width").GetInt32(),
            result.GetProperty("height").GetInt32(),
            result.GetProperty("bytes").GetInt64(),
            shown.ValueKind == JsonValueKind.Null ? null : shown.GetInt64());
    }

    private static JsonElement Result(string answer)
    {
        using var document = JsonDocument.Parse(answer);
        return document.RootElement.GetProperty("result").Clone();
    }
}
