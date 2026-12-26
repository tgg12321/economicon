// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using NUnit.Framework;

namespace Economicon.DevTools.Tests;

/// <summary>
/// The three tools driven the way an agent drives any screen of this engine: typed text, clicks and reads
/// asked for by widget ID over the UI control methods, with no window, no graphics card and no human
/// (work/m5-devtools-console/goal.md, <i>Driven by widget ID</i>). Every answer a tool gives is read back out
/// of the tools' own widget tree as JSON, so whatever an agent can do here it can do against a running game.
/// </summary>
// One process holds one SDL app, and the host these tools open over starts one.
[NonParallelizable]
public class ToolsOverTheControlApiTests
{
    private const string Transcript = "economicon.devtools:console-transcript";
    private const string Entry = "economicon.devtools:console-entry";
    private const string Run = "economicon.devtools:console-run";
    private const string TunableName = "economicon.devtools:tunable-name";
    private const string TunableValue = "economicon.devtools:tunable-value";
    private const string Set = "economicon.devtools:tunable-set";
    private const string Answer = "economicon.devtools:tunables-answer";
    private const string Listing = "economicon.devtools:tunables-listing";
    private const string TimeState = "economicon.devtools:time-state";
    private const string PlotSeries = "economicon.devtools:plot-series";
    private const string PlotAdd = "economicon.devtools:plot-add";
    private const string Plotted = "economicon.devtools:plots-plotted";
    private const string FirstPlot = "economicon.devtools:plot-1";
    private const string Pause = "economicon.devtools:pause";
    private const string Step = "economicon.devtools:step";

    /// <summary>A speed other than the one the run starts at, so the state line has to have moved.</summary>
    private const int ASpeedOtherThanTheStartingOne = 4;

    private static readonly string Speed =
        FormattableString.Invariant($"economicon.devtools:speed-{ASpeedOtherThanTheStartingOne}");

    [Test]
    public void TheTree_OfTheToolsThemselves_HoldsEveryWidgetOfTheThreeToolsUnderItsOwnId()
    {
        using var tools = ToolsOverTheControlApi.Open();

        using var tree = JsonDocument.Parse(tools.Ask("ui:tree"));

        TestContext.Out.WriteLine(tree.RootElement.ToString());
        Assert.Multiple(() =>
        {
            Assert.That(tree.RootElement.GetProperty("frame").GetInt64(), Is.GreaterThan(0));
            Assert.That(
                tree.RootElement.GetProperty("widgets").EnumerateArray()
                    .Select(widget => widget.GetProperty("id").GetString()),
                Is.SupersetOf(new[] { Transcript, Entry, Run, TunableName, Set, TimeState, Pause, Step }),
                "the widgets of all three tools, each under the ID its own layout file gave it");
        });
    }

    // goal.md, Plots, and .claude/rules/visibility.md: an agent adds a plot by widget ID and reads the plot
    // itself off the tree - how many series it draws and how many points they hold - with no graphics at all.
    [Test]
    public void APlotAddedByWidgetId_ShowsTheSeriesChosenAndIsReadOffTheTreeAsItsOwnWidget()
    {
        using var tools = ToolsOverTheControlApi.Open();

        Drove(tools, "ui:type", PlotSeries, TheField(PlotSeries, CountingModule.Series(1)));
        Drove(tools, "ui:click", PlotAdd);

        using var tree = JsonDocument.Parse(tools.Ask("ui:tree"));
        var plot = tree.RootElement.GetProperty("widgets").EnumerateArray()
            .Single(widget => string.Equals(
                widget.GetProperty("id").GetString(), FirstPlot, StringComparison.Ordinal));
        Assert.Multiple(() =>
        {
            Assert.That(plot.GetProperty("kind").GetString(), Is.EqualTo("engine:line-chart"));
            Assert.That(plot.GetProperty("state").GetProperty("series").GetInt32(), Is.EqualTo(1));
            Assert.That(
                TextOf(tools, Plotted),
                Does.Contain(CountingModule.Series(1)),
                "and the plots say which series each of them draws");
        });
    }

    [TestCase(ConsoleOfKnownLines.TheLineItRuns, ConsoleOfKnownLines.TheAnswerItGives)]
    [TestCase(ConsoleOfKnownLines.TheLineItRefuses, ConsoleOfKnownLines.TheReasonItRefuses)]
    public void AConsoleLineTypedInAndRun_ShowsTheLineAndWhatItWasAnsweredWithInTheConsolesOwnWidget(
        string line, string shown)
    {
        using var tools = ToolsOverTheControlApi.Open();

        Drove(tools, "ui:type", Entry, $$"""{"widget":"{{Entry}}","text":"{{line}}"}""");
        Drove(tools, "ui:click", Run);

        Assert.Multiple(() =>
        {
            Assert.That(tools.Console.LinesRun, Is.EqualTo(1), "the lines the console was asked to run");
            Assert.That(TextOf(tools, Transcript), Is.EqualTo("> " + line + "\n" + shown));
        });
    }

    [Test]
    public void ATunableSetFromThePanel_ShowsItsNewValueInThePanelAfterTheTickThatAppliedIt()
    {
        using var tools = ToolsOverTheControlApi.Open();
        var asked = ListedTunables.Highest;
        Drove(tools, "ui:click", Pause);

        // A step is refused until the run has answered the pause, and on this clock no tick would then ever run.
        tools.DrawFramesUntilTheRunHasAnswered();

        Drove(tools, "ui:type", TunableName, TheField(TunableName, ListedTunables.Tunable));
        Drove(tools, "ui:type", TunableValue, TheField(TunableValue, asked.ToString(CultureInfo.InvariantCulture)));
        Drove(tools, "ui:click", Set);
        var atTheClick = TextOf(tools, Listing);
        Drove(tools, "ui:click", Step);
        tools.DrawFramesPastTick(0);

        Assert.Multiple(() =>
        {
            Assert.That(
                TextOf(tools, Answer),
                Is.EqualTo(ListedTunables.TakenAtTheNextTick),
                "what the panel answered the change with");
            Assert.That(atTheClick, Does.EndWith("= 5"), "the value the panel listed at the click itself");
            Assert.That(tools.Tunables.Value, Is.EqualTo(asked), "the value the run holds");
            Assert.That(
                TextOf(tools, Listing),
                Does.EndWith("= " + asked.ToString(CultureInfo.InvariantCulture)),
                "the value the panel lists after the tick that applied it");
        });
    }

    [Test]
    public void ATunableValueOutsideItsRange_ShowsTheReasonItWasRefusedInThePanel()
    {
        using var tools = ToolsOverTheControlApi.Open();
        var past = ListedTunables.Highest + 1;

        Drove(tools, "ui:type", TunableName, TheField(TunableName, ListedTunables.Tunable));
        Drove(tools, "ui:type", TunableValue, TheField(TunableValue, past.ToString(CultureInfo.InvariantCulture)));
        Drove(tools, "ui:click", Set);

        Assert.Multiple(() =>
        {
            Assert.That(
                TextOf(tools, Answer),
                Is.EqualTo(FormattableString.Invariant(
                    $"{ListedTunables.Tunable} takes {ListedTunables.Lowest} to {ListedTunables.Highest}, and {past} is outside that.")),
                "the reason the panel shows");
            Assert.That(tools.Tunables.Value, Is.EqualTo(5), "the value the run still holds");
        });
    }

    [Test]
    public void ThePauseStepAndSpeedButtons_ShowTheRunHeldOneTickOnAndAtTheNewSpeed()
    {
        using var tools = ToolsOverTheControlApi.Open();

        Drove(tools, "ui:click", Pause);
        tools.DrawFramesUntilTheRunHasAnswered();
        var held = TextOf(tools, TimeState);
        Drove(tools, "ui:click", Step);
        tools.DrawFramesUntilTheRunHasAnswered();
        var stepped = TextOf(tools, TimeState);
        Drove(tools, "ui:click", Speed);

        Assert.Multiple(() =>
        {
            Assert.That(held, Is.EqualTo("Tick 0, held at speed 3 (20 ticks a second)"));
            Assert.That(stepped, Is.EqualTo("Tick 1, held at speed 3 (20 ticks a second)"));
            Assert.That(
                TextOf(tools, TimeState),
                Is.EqualTo("Tick 1, held at speed 4 (40 ticks a second)"),
                "the speed the button named, which a held run takes without being let go");
        });
    }

    // One input by widget ID, which must reach the widget: every step of these tests is one of these, so a
    // refusal shows as the step that was refused rather than as an answer that did not move.
    private static void Drove(
        ToolsOverTheControlApi tools, string method, string widget, string? arguments = null)
    {
        using var answer = JsonDocument.Parse(
            tools.Ask(method, arguments ?? TheWidget(widget)));
        Assert.That(answer.RootElement.GetProperty("widget").GetString(), Is.EqualTo(widget), method);
        Assert.That(answer.RootElement.GetProperty("refusal").GetString(), Is.EqualTo("none"), method + ' ' + widget);
    }

    private static string TheWidget(string widget) => $$"""{"widget":"{{widget}}"}""";

    private static string TheField(string widget, string text) =>
        $$"""{"widget":"{{widget}}","text":"{{text}}"}""";

    // What one of the tools' widgets says, read out of a fresh tree as an agent reads it.
    private static string TextOf(ToolsOverTheControlApi tools, string widget)
    {
        using var tree = JsonDocument.Parse(tools.Ask("ui:tree"));
        return tree.RootElement.GetProperty("widgets").EnumerateArray()
            .Single(found => string.Equals(found.GetProperty("id").GetString(), widget, StringComparison.Ordinal))
            .GetProperty("text")
            .GetString()!;
    }
}
