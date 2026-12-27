// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Text.Json;
using Economicon.Cli.Tests;
using NUnit.Framework;
using SampleScene.Run;
using ControlClient = Economicon.Cli.ControlClient;

namespace SampleScene.Control.Tests;

/// <summary>
/// The console of the development tools in the program the owner runs, driven by widget ID with no window: a
/// line is typed into its field, the button beside it is pressed, and what the line answered is read out of
/// the transcript the next frame laid out (work/m5-acceptance/goal.md, <i>Done when</i>, "End to end by
/// widget ID"). Both kinds of line a run of this program takes are driven here: the command its own module
/// registered, and a method of the control API the same run answers its clients.
/// </summary>
/// <remarks>
/// Not parallel: a run owns a real device, and SDL's state is process-wide, so one host may exist at a time
/// in this assembly. Slow: the run loads packs, makes that device and draws the scene and the tools ready,
/// which is seconds and not the fast tier's one (.claude/rules/tests.md).
/// </remarks>
[TestFixture]
[NonParallelizable]
[Category("Slow")]
public sealed class ConsoleOverTheSampleTests
{
    // The size the tools are driven at. Larger than the captures of them are taken at: the panel lays its
    // seven tools out in 900 by 700 logical pixels and a target that does not hold the whole of it leaves a
    // tool's own buttons under its neighbour, where a click by ID is refused as covered.
    private const int Width = 2560;
    private const int Height = 1440;

    /// <summary>The tick the run is held at, which is enough for the scene to have published its figures.</summary>
    private const long Tick = 5;

    /// <summary>The field a line is typed into.</summary>
    private const string Entry = "economicon.devtools:console-entry";

    /// <summary>The button that runs the line standing in the field.</summary>
    private const string RunIt = "economicon.devtools:console-run";

    /// <summary>Where the lines run and their answers are shown.</summary>
    private const string Transcript = "economicon.devtools:console-transcript";

    // How long the transcript is given to show a line a click asked for. Generous: a deadline against a hang
    // on a PC other agents are working on, not a budget.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);

    private string _folder = null!;
    private int _asked;

    [SetUp]
    public void NameARunFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), "sample-console-" + Path.GetRandomFileName());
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
    /// The command the sample's own module registered, run from the console by widget ID: the console orders
    /// it through the same mapping the key bound to it goes through, so a line typed into the tools and a
    /// press of that key reach the world the same way.
    /// </summary>
    [Test]
    public void TheConsole_DrivenByWidgetId_RunsTheCommandTheModuleRegisteredAndSaysSoInTheTranscript()
    {
        using var run = ControlledRun.StartWithTheToolsOpen(_folder, Width, Height, Tick);
        using var client = ControlCaller.ConnectTo(_folder);

        var shown = this.Ran(client, DevelopmentToolsOverTheScene.TheLineItRuns);

        _ = this.Call(client, "host:stop");
        Assert.That(run.FinishesWell(), Is.EqualTo(ExitCode.Ok), run.Reported);
        Assert.That(
            shown,
            Is.EqualTo($"> {DevelopmentToolsOverTheScene.TheLineItRuns}\n"
                + DevelopmentToolsOverTheScene.TheAnswerToTheLineItRuns));
    }

    /// <summary>
    /// A method of the run's own control API, run from the console by widget ID: the console runs the very
    /// method a client reaches over the socket and shows the JSON it answered, so a developer at the keyboard
    /// and an agent with a client ask the run the same things (work/m5-devtools-console/goal.md, <i>One
    /// registry</i>). The bug this catches: the console ran one hard-written line and nothing of the run.
    /// </summary>
    [Test]
    public void TheConsole_DrivenByWidgetId_RunsAMethodOfTheRunsOwnControlApiAndShowsWhatItAnswered()
    {
        using var run = ControlledRun.StartWithTheToolsOpen(_folder, Width, Height, Tick);
        using var client = ControlCaller.ConnectTo(_folder);

        var shown = this.Ran(client, "world:tick");

        _ = this.Call(client, "host:stop");
        Assert.That(run.FinishesWell(), Is.EqualTo(ExitCode.Ok), run.Reported);
        var answered = shown[(shown.IndexOf('\n', StringComparison.Ordinal) + 1)..];
        Assert.Multiple(() =>
        {
            Assert.That(shown, Does.StartWith("> world:tick\n"));
            Assert.That(
                JsonDocument.Parse(answered).RootElement.GetProperty("tick").GetInt64(),
                Is.GreaterThanOrEqualTo(0),
                "the tick the method answered, as the same method answers a client");
        });
    }

    /// <summary>
    /// And a line the console must not run from the thread that draws: a page of the world's state is read
    /// by the simulation's own thread and a picture needs a frame of its own, so a console inside a frame
    /// refuses both by name rather than racing the one or re-entering the other.
    /// </summary>
    [TestCase("world:query")]
    [TestCase("world:screenshot")]
    public void TheConsole_GivenALineNoFrameCanAnswer_RefusesItRatherThanReadingTheWorldOrDrawing(string line)
    {
        using var run = ControlledRun.StartWithTheToolsOpen(_folder, Width, Height, Tick);
        using var client = ControlCaller.ConnectTo(_folder);

        var shown = this.Ran(client, line);

        _ = this.Call(client, "host:stop");
        Assert.That(run.FinishesWell(), Is.EqualTo(ExitCode.Ok), run.Reported);
        Assert.That(
            shown,
            Is.EqualTo($"> {line}\n" + DevelopmentToolsOverTheScene.TheReasonALineIsRefused));
    }

    // One line typed into the console's field and run by a press of the button beside it, and the transcript
    // the frame after it laid out. The field is emptied first: a case that ran a line before this one left
    // what it typed standing there.
    private string Ran(ControlClient client, string line)
    {
        this.Emptied(client, Entry);
        this.Type(client, Entry, line);
        this.Click(client, RunIt);
        var shown = string.Empty;
        Until(
            () =>
            {
                shown = this.TextOf(client, Transcript);
                return shown.StartsWith($"> {line}\n", StringComparison.Ordinal);
            },
            $"the transcript showed the line '{line}' and an answer");
        return shown;
    }

    // Empties the field with no keyboard: the field is given the keyboard, which the click on the button
    // beside it took away, and the two editing actions a person would press then take all of what stood in it.
    private void Emptied(ControlClient client, string widget)
    {
        this.Drove(client, "ui:focus", widget, $$"""{"widget":"{{widget}}"}""");
        this.Edited(client, "economicon.ui:select-all", widget);
        this.Edited(client, "economicon.ui:delete-back", widget);
    }

    private void Edited(ControlClient client, string action, string widget)
    {
        using var answer = JsonDocument.Parse(this.Call(client, "ui:edit", $$"""{"action":"{{action}}"}"""));
        Assert.That(
            answer.RootElement.GetProperty("result").GetProperty("widget").GetString(),
            Is.EqualTo(widget),
            action);
    }

    private static void Until(Func<bool> held, string what)
    {
        var giveUpAt = Stopwatch.GetTimestamp() + (long)(Stopwatch.Frequency * Patience.TotalSeconds);
        while (Stopwatch.GetTimestamp() < giveUpAt)
        {
            if (held())
            {
                return;
            }
        }

        Assert.Fail($"{what} within {Patience}.");
    }

    // One widget of the tools' screen as the frame the request was served at laid it out.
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
        this.Drove(client, "ui:type", widget, $$"""{"widget":"{{widget}}","text":"{{text}}"}""");

    private void Click(ControlClient client, string widget) =>
        this.Drove(client, "ui:click", widget, $$"""{"widget":"{{widget}}"}""");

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
}
