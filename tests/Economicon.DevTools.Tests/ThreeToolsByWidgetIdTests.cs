// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.DevTools.Tests;

/// <summary>
/// The inspector, the plots and the profiler driven the way an agent drives them over a running game: typed
/// text, clicks and reads asked for by widget ID over the UI control methods, with no window, no graphics
/// card and no human. One test for all three, because what the goal asks is that every one of these tools is
/// reachable that way in one run (work/m5-inspector-profiler/goal.md, <i>All tools are driven by widget ID</i>).
/// </summary>
/// <remarks>One game host at a time in a process, as every other fixture that opens one here.</remarks>
[NonParallelizable]
public class ThreeToolsByWidgetIdTests
{
    private const string InspectorQuery = "economicon.devtools:inspector-query";
    private const string InspectorOpen = "economicon.devtools:inspector-open";
    private const string InspectorState = "economicon.devtools:inspector-state";
    private const string InspectorRows = "economicon.devtools:inspector-rows";
    private const string PlotSeries = "economicon.devtools:plot-series";
    private const string PlotAdd = "economicon.devtools:plot-add";
    private const string Plotted = "economicon.devtools:plots-plotted";
    private const string FirstPlot = "economicon.devtools:plot-1";
    private const string ProfileSystems = "economicon.devtools:profiler-systems-button";
    private const string ProfilerSystems = "economicon.devtools:profiler-systems";
    private const string FramePasses = "economicon.devtools:profiler-frame-passes";

    /// <summary>How many ticks the run takes with a plot open, so the plot holds points to read off it.</summary>
    private const int TicksWithThePlotOpen = 3;

    [Test]
    public void TheThreeTools_DrivenByWidgetIdWithNoGraphics_ShowAStoresPageAPlotsPointsAndTheSystems()
    {
        using var game = WorldUnderTheTools.StartedPlotting();

        Drove(game, "ui:type", InspectorQuery, TheField(InspectorQuery, WorldUnderTheTools.Ledger));
        Drove(game, "ui:click", InspectorOpen);
        game.FramesUntilTheRunHasAnswered();
        Drove(game, "ui:click", ProfileSystems);
        game.FramesUntilTheRunHasAnswered();

        // The plots last: a plot asks the run for its series on every frame, so once one is open the run is
        // never between questions and the two asks above would wait for an idle that never comes.
        Drove(game, "ui:type", PlotSeries, TheField(PlotSeries, TestMod.StockroomModule.CratesDelivered));
        Drove(game, "ui:click", PlotAdd);
        game.RunTicks(TicksWithThePlotOpen);

        using var tree = JsonDocument.Parse(game.AskByWidgetId("ui:tree"));
        var widgets = tree.RootElement.GetProperty("widgets").EnumerateArray().ToArray();
        var plot = Single(widgets, FirstPlot);
        Assert.Multiple(() =>
        {
            Assert.That(
                widgets.Select(widget => widget.GetProperty("id").GetString()),
                Is.SupersetOf(
                    new[]
                    {
                        InspectorQuery, InspectorOpen, InspectorState, InspectorRows,
                        PlotSeries, PlotAdd, Plotted, FirstPlot,
                        ProfileSystems, ProfilerSystems, FramePasses,
                    }),
                "every widget of the three tools, each under the ID its own layout file gave it");
            Assert.That(
                Single(widgets, InspectorRows).GetProperty("text").GetString(),
                Does.Contain(WorldUnderTheTools.WhatTheFirstRowHolds.ToString(null as IFormatProvider)),
                "the inspector's page of the store");
            Assert.That(plot.GetProperty("kind").GetString(), Is.EqualTo("engine:line-chart"));
            Assert.That(
                plot.GetProperty("state").GetProperty("points").GetInt32(),
                Is.GreaterThan(0),
                "the plot's own points, read off the tree rather than drawn");
            Assert.That(
                Single(widgets, Plotted).GetProperty("text").GetString(),
                Does.Contain(TestMod.StockroomModule.CratesDelivered),
                "and the series it draws");
            Assert.That(
                Single(widgets, ProfilerSystems).GetProperty("text").GetString(),
                Does.Contain(TestMod.StockroomModule.System.ToString()),
                "the profiler's systems");
            Assert.That(
                Single(widgets, FramePasses).GetProperty("text").GetString(),
                Is.Not.Empty,
                "and the passes of the frame it drew");
        });
    }

    // One input by widget ID, which must reach the widget: every step of this test is one of these, so a
    // refusal shows as the step that was refused rather than as an answer that did not move.
    private static void Drove(
        WorldUnderTheTools game, string method, string widget, string? arguments = null)
    {
        using var answer = JsonDocument.Parse(game.AskByWidgetId(method, arguments ?? TheWidget(widget)));
        Assert.Multiple(() =>
        {
            Assert.That(answer.RootElement.GetProperty("widget").GetString(), Is.EqualTo(widget), method);
            Assert.That(
                answer.RootElement.GetProperty("refusal").GetString(),
                Is.EqualTo("none"),
                method + ' ' + widget);
        });
    }

    private static string TheWidget(string widget) => $$"""{"widget":"{{widget}}"}""";

    private static string TheField(string widget, string text) =>
        $$"""{"widget":"{{widget}}","text":"{{text}}"}""";

    private static JsonElement Single(JsonElement[] widgets, string id) =>
        widgets.Single(widget => string.Equals(
            widget.GetProperty("id").GetString(), id, StringComparison.Ordinal));
}
