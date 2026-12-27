// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Text.Json;
using Economicon.Cli.Tests;
using Economicon.Sim;
using NUnit.Framework;
using SampleScene.Run;
using ControlClient = Economicon.Cli.ControlClient;

namespace SampleScene.Control.Tests;

/// <summary>
/// A metric plot added to the development tools in the program the owner runs, by widget ID and with no
/// window: the series is typed into the plots panel, the plot is added, and the chart that appears draws its
/// line over the scene frame after frame (work/m5-acceptance/goal.md, <i>Done when</i>, "End to end by
/// widget ID"). The tools over this scene are the engine's one shipped composition of them, so a plot that
/// cannot be drawn here cannot be drawn in any game.
/// </summary>
/// <remarks>
/// Not parallel: a run owns a real device, and SDL's state is process-wide, so one host may exist at a time
/// in this assembly. Slow: the run loads packs, makes that device and draws the scene and the tools ready,
/// which is seconds and not the fast tier's one (.claude/rules/tests.md).
/// </remarks>
[TestFixture]
[NonParallelizable]
[Category("Slow")]
public sealed class PlottedOverTheSampleTests
{
    // The size the tools are driven at. Larger than the captures of them are taken at: the panel lays its
    // seven tools out in 900 by 700 logical pixels and a target that does not hold the whole of it leaves a
    // tool's own buttons under its neighbour, where a click by ID is refused as covered.
    private const int Width = 2560;
    private const int Height = 1440;

    /// <summary>The tick the run is held at, which is enough for the scene to have published its figures.</summary>
    private const long Tick = 5;

    /// <summary>The field a metric series is named in.</summary>
    private const string Series = "economicon.devtools:plot-series";

    /// <summary>The button that adds a plot of the series named.</summary>
    private const string AddIt = "economicon.devtools:plot-add";

    /// <summary>What the panel says it is plotting.</summary>
    private const string Plotted = "economicon.devtools:plots-plotted";

    /// <summary>The chart widget the first plot draws into.</summary>
    private const string FirstPlot = "economicon.devtools:plot-1";

    // How long the panel is given to show the plot a click asked for. Generous: a deadline against a hang on
    // a PC other agents are working on, not a budget.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);

    private string _folder = null!;
    private int _asked;

    [SetUp]
    public void NameARunFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), "sample-plotted-" + Path.GetRandomFileName());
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
    /// The bug this catches: the tools over the scene were given a draw list with room for quads and glyphs
    /// and none at all for lines, so the first plot a developer added took the whole run down on the next
    /// frame with an unhandled exception. The run going on drawing after the plot is what the case holds.
    /// </summary>
    [Test]
    public void APlotAddedByWidgetId_DrawsItsSeriesOverTheSceneAndLeavesTheRunDrawing()
    {
        using var run = ControlledRun.StartWithTheToolsOpen(_folder, Width, Height, Tick);
        using var client = ControlCaller.ConnectTo(_folder);
        this.Type(client, Series, World.PublicationRowSeries);

        this.Click(client, AddIt);

        this.Until(
            client,
            Plotted,
            said => said.Contains(World.PublicationRowSeries, StringComparison.Ordinal),
            "the panel said what it is plotting");
        var plot = this.WidgetOf(client, FirstPlot);
        var framesBefore = this.FramesDrawn(client);
        Until(
            () => this.FramesDrawn(client) > framesBefore,
            "the run drew another frame with the plot on it");

        _ = this.Call(client, "host:stop");
        Assert.That(run.FinishesWell(), Is.EqualTo(ExitCode.Ok), run.Reported);
        Assert.Multiple(() =>
        {
            Assert.That(plot.GetProperty("kind").GetString(), Is.EqualTo("engine:line-chart"));
            Assert.That(
                plot.GetProperty("state").GetProperty("series").GetInt32(),
                Is.EqualTo(1),
                "the one series the panel was asked to plot");
            Assert.That(
                plot.GetProperty("state").GetProperty("points").GetInt32(),
                Is.GreaterThan(0),
                "with the samples the run has published so far");
        });
    }

    // How many frames the run has drawn, which is how a case sees it still drawing rather than stopped on a
    // frame that threw.
    private long FramesDrawn(ControlClient client)
    {
        using var answer = JsonDocument.Parse(this.Call(client, "world:tick"));
        return answer.RootElement.GetProperty("result").GetProperty("framesDrawn").GetInt64();
    }

    // One widget of the tools' screen as the frame the request was served at laid it out.
    private JsonElement WidgetOf(ControlClient client, string widget)
    {
        var tree = JsonDocument.Parse(this.Call(client, "ui:tree")).RootElement.Clone();
        foreach (var each in tree.GetProperty("result").GetProperty("widgets").EnumerateArray())
        {
            if (string.Equals(each.GetProperty("id").GetString(), widget, StringComparison.Ordinal))
            {
                return each;
            }
        }

        Assert.Fail($"The tools' screen holds no widget '{widget}'.");
        return default;
    }

    // Reads frames until one of the panel's lines says what the case is waiting for, or fails naming it: a
    // click never waits for the plot it asked for, so this is what a developer watching the panel does.
    private void Until(ControlClient client, string widget, Func<string, bool> said, string what)
    {
        var shown = string.Empty;
        Until(
            () =>
            {
                shown = this.TextOf(client, widget);
                return said(shown);
            },
            what);
        Assert.That(said(shown), Is.True, what);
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

    private string TextOf(ControlClient client, string widget) =>
        this.WidgetOf(client, widget).GetProperty("text").GetString() ?? string.Empty;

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
