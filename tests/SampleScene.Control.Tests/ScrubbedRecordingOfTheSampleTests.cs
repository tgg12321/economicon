// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Economicon.Cli.Tests;
using Economicon.Persistence;
using NUnit.Framework;
using SampleScene.Run;
using ControlClient = Economicon.Cli.ControlClient;

namespace SampleScene.Control.Tests;

/// <summary>
/// The sample scrubbing a recording of its own run, in the program the owner runs: started with a run folder
/// to scrub, it records a run of itself there, opens it on the playback its host's simulation is, and draws
/// the scene of whatever tick the playback stands at with the development tools over it. Every step a case
/// takes is a request by widget ID or a method of the control API, with no window opened and nobody looking
/// (work/m5-replay-scrubber/plan.json, T7; .claude/rules/visibility.md).
/// </summary>
/// <remarks>
/// Not parallel: a run owns a real device, and SDL's state is process-wide, so one host may exist at a time
/// in this assembly. Slow: each case loads the packs, makes that device, records a run of the sample and
/// draws the scene and the tools ready, which is seconds and not the fast tier's one.
/// </remarks>
[TestFixture]
[NonParallelizable]
[Category("Slow")]
public sealed class ScrubbedRecordingOfTheSampleTests
{
    /// <summary>Room for the tools' own panel, which is 900 by 700 logical pixels, and the scene behind it.</summary>
    private const int Width = 1024;
    private const int Height = 768;

    /// <summary>The tick the run is held at, which is enough for the scene to have published its figures.</summary>
    private const long Tick = 5;

    /// <summary>The field a run folder to scrub is typed into.</summary>
    private const string Name = "economicon.devtools:scrub-name";

    /// <summary>The button that opens the recording in the folder named.</summary>
    private const string OpenIt = "economicon.devtools:scrub-open";

    /// <summary>The field a tick is typed into, which is the scrubber's own slider.</summary>
    private const string TickField = "economicon.devtools:scrub-tick";

    /// <summary>The button that jumps the playback to that tick.</summary>
    private const string GoToTheTick = "economicon.devtools:scrub-go";

    /// <summary>Where the playback stands: the recording, its ticks and a jump's progress.</summary>
    private const string State = "economicon.devtools:scrub-state";

    /// <summary>What the last opening or jump was answered with.</summary>
    private const string Answer = "economicon.devtools:scrub-answer";

    /// <summary>A tick of the recording past the one its recorded command lands on, to jump forward to.</summary>
    private const long AheadOfTheCommand = TheRecordingTheSampleScrubs.TicksRecorded - 1;

    /// <summary>And one behind it, to jump back to, which plays the recording again from its first tick.</summary>
    private const long BehindTheCommand = 2;

    /// <summary>One tick past the last the recording holds, which the panel refuses by name.</summary>
    private const long PastTheEnd = TheRecordingTheSampleScrubs.TicksRecorded;

    // How long a jump of a 32-tick recording of this world is given before the case says it never landed.
    // Generous: a deadline against a hang on a PC other agents are working on, not a budget.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);

    private string _folder = null!;
    private int _asked;

    [SetUp]
    public void NameARunFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), "sample-scrubbed-" + Path.GetRandomFileName());
        Directory.CreateDirectory(_folder);
        _asked = 0;
    }

    [TearDown]
    public void RemoveTheRunFolder()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    /// <summary>
    /// The whole of what the goal asks of a game's own program, driven by widget ID with no window: the
    /// panel opens the recording the run made of itself, takes the playback forward to a tick and back to an
    /// earlier one, and the state of the world the host holds there is the state the recording recorded at
    /// that tick (work/m5-replay-scrubber/goal.md, <i>Done when</i>: jumps to a tick forward and backward
    /// and the world's hash there equals the recording's).
    /// </summary>
    [Test]
    public void TheScrubber_TakenForwardAndBackByWidgetId_LeavesTheHostHoldingTheRecordingsOwnStateThere()
    {
        using var run = ControlledRun.StartScrubbing(_folder, Width, Height, Tick);
        using var client = ControlCaller.ConnectTo(_folder);
        this.OpenedTheRecording(client);

        var ahead = this.JumpedTo(client, AheadOfTheCommand);
        var back = this.JumpedTo(client, BehindTheCommand);

        _ = this.Call(client, "host:stop");
        Assert.That(run.FinishesWell(), Is.EqualTo(ExitCode.Ok), run.Reported);
        Assert.Multiple(() =>
        {
            Assert.That(ahead, Is.EqualTo(TheRecordedHashAt(AheadOfTheCommand)), "the jump forward");
            Assert.That(back, Is.EqualTo(TheRecordedHashAt(BehindTheCommand)), "and the jump back");
            Assert.That(ahead, Is.Not.EqualTo(back), "the recorded command left the two ticks different");
        });
    }

    /// <summary>
    /// A tick the panel refused, corrected and jumped from in the real program with nothing but widget IDs:
    /// the field the refused tick stands in is emptied by the editing actions the keyboard itself fires, so
    /// an agent that typed a tick the recording does not hold is never left with a scrubber only a keyboard
    /// could clear (work/m5-replay-scrubber/plan.json, T10; .claude/rules/visibility.md). The refusal stays
    /// up while the field is corrected, and the jump that follows lands with the recording's own state.
    /// </summary>
    [Test]
    public void TheScrubber_CorrectedAfterATickItRefused_IsJumpedByWidgetIdAloneToTheRecordingsOwnStateThere()
    {
        using var run = ControlledRun.StartScrubbing(_folder, Width, Height, Tick);
        using var client = ControlCaller.ConnectTo(_folder);
        this.OpenedTheRecording(client);
        this.Type(client, TickField, PastTheEnd.ToString(CultureInfo.InvariantCulture));
        this.Click(client, GoToTheTick);
        this.Until(
            client,
            Answer,
            said => said.Length > 0,
            "the panel refused the tick the recording does not hold");

        var refused = this.TextOf(client, Answer);
        this.Emptied(client, TickField);
        var emptied = this.TextOf(client, TickField);
        var stillRefused = this.TextOf(client, Answer);
        var landed = this.JumpedTo(client, AheadOfTheCommand);
        var afterTheJump = this.TextOf(client, Answer);

        _ = this.Call(client, "host:stop");
        Assert.That(run.FinishesWell(), Is.EqualTo(ExitCode.Ok), run.Reported);
        Assert.Multiple(() =>
        {
            Assert.That(
                refused,
                Is.EqualTo(
                    $"This recording holds ticks 0 to {TheRecordingTheSampleScrubs.TicksRecorded - 1}, so it "
                    + $"has no tick {PastTheEnd}."),
                "the panel said why it refused that tick");
            Assert.That(emptied, Is.Empty, "and nothing is left standing in the field an agent cleared");
            Assert.That(stillRefused, Is.EqualTo(refused), "with that sentence still up");
            Assert.That(
                landed,
                Is.EqualTo(TheRecordedHashAt(AheadOfTheCommand)),
                "the tick typed after it was jumped to, with the recording's own state there");
            Assert.That(afterTheJump, Is.Empty, "and the refusal cleared by that jump");
        });
    }

    /// <summary>
    /// What a scrubbing run reports with no window open, which is how an agent follows a jump it asked for:
    /// the recording that is open, the tick the playback stands at, the tick it was going to, and nothing
    /// stopped or refused (work/m5-replay-scrubber/plan.json, T7).
    /// </summary>
    [Test]
    public void AScrubbingRun_StoppedAfterAJump_ReportsTheRecordingAndWhereItsPlaybackStands()
    {
        using var run = ControlledRun.StartScrubbing(_folder, Width, Height, Tick);
        using (var client = ControlCaller.ConnectTo(_folder))
        {
            this.OpenedTheRecording(client);
            _ = this.JumpedTo(client, AheadOfTheCommand);
            _ = this.Call(client, "host:stop");
        }

        Assert.That(run.FinishesWell(), Is.EqualTo(ExitCode.Ok), run.Reported);
        var scrubbing = JsonDocument.Parse(run.Reported).RootElement.GetProperty("scrubbing");
        Assert.Multiple(() =>
        {
            Assert.That(scrubbing.GetProperty("recording").GetString(), Is.EqualTo(_folder));
            Assert.That(scrubbing.GetProperty("tick").GetInt64(), Is.EqualTo(AheadOfTheCommand));
            Assert.That(scrubbing.GetProperty("goingTo").GetInt64(), Is.EqualTo(AheadOfTheCommand));
            Assert.That(
                scrubbing.GetProperty("lastTick").GetInt64(),
                Is.EqualTo(TheRecordingTheSampleScrubs.TicksRecorded - 1),
                "the ticks the recording holds");
            Assert.That(scrubbing.GetProperty("jumping").GetBoolean(), Is.False);
            Assert.That(scrubbing.GetProperty("stopped").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(scrubbing.GetProperty("refusal").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    /// <summary>
    /// What a scrubbing run draws, with no window open: the engine's development tools over the playback,
    /// which is what a developer scrubbing looks at (goal.md, <i>How the owner will check it</i>), and its
    /// frames cost nothing once they are warm, as every other frame of this program (goal.md, <i>Done
    /// when</i>: 0 bytes per warmed frame while idle on a tick).
    /// </summary>
    [Test]
    public void ACaptureOfARunScrubbingItsOwnRecording_DrawsTheToolsOverItAndAllocatesNothing()
    {
        var report = this.Captured(scrubbing: true);

        Assert.Multiple(() =>
        {
            Assert.That(
                report.GetProperty("toolsQuadsDrawn").GetInt32(),
                Is.GreaterThan(0),
                "the tools' own widgets were drawn over the playback");
            Assert.That(report.GetProperty("toolsGlyphsDrawn").GetInt32(), Is.GreaterThan(0), "and what they say");
            Assert.That(
                report.GetProperty("scrubbing").GetProperty("tick").GetInt64(),
                Is.GreaterThanOrEqualTo(Tick),
                "the playback played the recording's ticks up to the one the line asked to see");
            Assert.That(report.GetProperty("steadyFrames").GetInt32(), Is.GreaterThan(0), "frames to count");
            Assert.That(
                report.GetProperty("steadyFrameBytes").GetInt64(),
                Is.EqualTo(SampleSceneReport.BytesSteadyFramesAllocate),
                "and a frame over a playback allocates nothing, as every other frame of this program");
        });
    }

    [Test]
    public void ACaptureOfARunThatScrubsNothing_ReportsNoPlaybackAtAll()
    {
        var report = this.Captured(scrubbing: false);

        Assert.That(
            report.GetProperty("scrubbing").ValueKind,
            Is.EqualTo(JsonValueKind.Null),
            "a run that plays a world of its own scrubs nothing");
    }

    // The recording the run made of itself, opened from the panel by widget ID: a developer types the run
    // folder into the panel's own field and clicks Open, which is the only thing that names it there. The
    // run is held first, as a developer scrubbing holds it: a playback that is running plays the recording's
    // own ticks on, and a case reading where a jump landed would read where the host had got to since.
    private void OpenedTheRecording(ControlClient client)
    {
        _ = this.Call(client, "world:pause");
        this.Type(client, Name, _folder);
        this.Click(client, OpenIt);
        this.Until(
            client,
            state => state.StartsWith($"Recording {_folder}:", StringComparison.Ordinal),
            "the panel showed the recording it opened");
        Assert.That(this.TextOf(client, Answer), Is.Empty, "with nothing refused");
    }

    // A tick typed into the panel and jumped to, waited out until the panel says the playback stands there,
    // and the state of the world the host holds at that tick, asked for over the control API.
    private ulong JumpedTo(ControlClient client, long tick)
    {
        this.Type(client, TickField, tick.ToString(CultureInfo.InvariantCulture));
        this.Click(client, GoToTheTick);
        this.Until(
            client,
            state => state.EndsWith(
                $"tick {tick} of {TheRecordingTheSampleScrubs.TicksRecorded - 1}", StringComparison.Ordinal),
            $"the panel showed the playback standing at tick {tick}");
        using var answer = JsonDocument.Parse(this.Call(client, "world:state-hash"));
        var hash = answer.RootElement.GetProperty("result").GetProperty("stateHash").GetString();
        return ulong.Parse(hash!, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
    }

    // What the recording itself says the state was after that tick, read back off the file the run wrote.
    private ulong TheRecordedHashAt(long tick)
    {
        using var file = File.OpenRead(Path.Combine(_folder, TheRecordingTheSampleScrubs.RecordingFile));
        var recorded = Replay.ReadFrom(file, new ReplayReadLimits());
        return recorded.Checkpoints.Single(checkpoint => checkpoint.Tick == tick).Hash;
    }

    // Draws frames until the panel's own state line says what the case is waiting for, or fails naming it:
    // a click never waits for the jump it asked for, so this is what a developer watching the panel does.
    private void Until(ControlClient client, Func<string, bool> said, string what) =>
        this.Until(client, State, said, what);

    // The same for any one of the panel's lines, which is how a case waits for a refusal rather than a jump.
    private void Until(ControlClient client, string widget, Func<string, bool> said, string what)
    {
        var giveUpAt = Stopwatch.GetTimestamp() + (long)(Stopwatch.Frequency * Patience.TotalSeconds);
        var state = string.Empty;
        while (Stopwatch.GetTimestamp() < giveUpAt)
        {
            state = this.TextOf(client, widget);
            if (said(state))
            {
                return;
            }
        }

        Assert.Fail($"{what} within {Patience}. The panel says: '{state}'.");
    }

    // One widget of the tools' screen as it says it now, read out of the widget tree the frame the request
    // was served at had laid out.
    private string TextOf(ControlClient client, string widget)
    {
        using var answer = JsonDocument.Parse(this.Call(client, "ui:tree"));
        foreach (var each in answer.RootElement.GetProperty("result").GetProperty("widgets").EnumerateArray())
        {
            if (string.Equals(each.GetProperty("id").GetString(), widget, StringComparison.Ordinal))
            {
                return each.GetProperty("text").GetString() ?? string.Empty;
            }
        }

        Assert.Fail($"The tools' screen holds no widget '{widget}'.");
        return string.Empty;
    }

    private void Type(ControlClient client, string widget, string text) =>
        this.Drove(client, "ui:type", widget, $$"""{"widget":"{{widget}}","text":{{JsonText(text)}}}""");

    private void Click(ControlClient client, string widget) =>
        this.Drove(client, "ui:click", widget, $$"""{"widget":"{{widget}}"}""");

    // Empties one of the panel's fields with no keyboard: the field is given the keyboard, which the click
    // on the button beside it took away, and the two editing actions a person would press then take all of
    // what stood in it.
    private void Emptied(ControlClient client, string widget)
    {
        this.Drove(client, "ui:focus", widget, $$"""{"widget":"{{widget}}"}""");
        this.Edited(client, "economicon.ui:select-all", widget);
        this.Edited(client, "economicon.ui:delete-back", widget);
    }

    // One editing action, which must be answered by the field that holds the keyboard: an action no widget
    // answered would leave whatever was typed standing.
    private void Edited(ControlClient client, string action, string widget)
    {
        using var answer = JsonDocument.Parse(this.Call(client, "ui:edit", $$"""{"action":"{{action}}"}"""));
        Assert.That(
            answer.RootElement.GetProperty("result").GetProperty("widget").GetString(),
            Is.EqualTo(widget),
            action);
    }

    // One input by widget ID, which must reach the widget: a refusal shows as the step that was refused
    // rather than as an answer that did not move.
    private void Drove(ControlClient client, string method, string widget, string arguments)
    {
        using var answer = JsonDocument.Parse(this.Call(client, method, arguments));
        var result = answer.RootElement.GetProperty("result");
        Assert.Multiple(() =>
        {
            Assert.That(result.GetProperty("widget").GetString(), Is.EqualTo(widget), method);
            Assert.That(result.GetProperty("refusal").GetString(), Is.EqualTo("none"), method + ' ' + widget);
        });
    }

    // Every request of a case carries an id of its own, as a client that may have two in flight does.
    private string Call(ControlClient client, string method, string? arguments = null) =>
        client.Call(method, ++_asked, arguments);

    // A run folder inside a hand-written request: a Windows path holds backslashes, and JSON takes each of
    // them doubled. Nothing else here needs escaping - the path is this test's own temporary folder.
    private static string JsonText(string text) =>
        $"\"{text.Replace("\\", "\\\\", StringComparison.Ordinal)}\"";

    // One capture of the sample in mod-development mode with its tools open, read as an agent reads it: the
    // one line of JSON the program writes about what it drew, with or without a recording to scrub.
    private JsonElement Captured(bool scrubbing)
    {
        string[] line =
        [
            "--capture", Path.Combine(_folder, "scene.png"),
            "--seed", "1",
            "--tick", Tick.ToString(CultureInfo.InvariantCulture),
            "--size", $"{Width}x{Height}",
            Economicon.Platform.ModDevelopmentMode.LaunchOption, "--open-the-tools",
            .. scrubbing ? new[] { "--scrub", _folder } : [],
        ];
        var printed = new StringWriter();
        var complained = new StringWriter();

        var code = Program.Run(line, printed, complained);

        Assert.That(code, Is.EqualTo(ExitCode.Ok), $"{complained}{printed}");
        return JsonDocument.Parse(printed.ToString()).RootElement;
    }
}
