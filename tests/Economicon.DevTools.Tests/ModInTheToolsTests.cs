// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;
using TestMod.Presentation;

namespace Economicon.DevTools.Tests;

/// <summary>
/// What the stand-in mod reaches of the tools. Its simulation side registers a store, a metric series, a
/// system and an inspector view through the module API, and all four show up in the tools beside the
/// engine's own; its presentation side adds a panel of its own to the tools' screen through the engine's
/// public API alone. No file the engine ships names either of them
/// (work/m5-inspector-profiler/goal.md, <i>Mods</i>).
/// </summary>
/// <remarks>One game host at a time in a process, as every other fixture that opens one here.</remarks>
[NonParallelizable]
public class ModInTheToolsTests
{
    private const string WhatItHolds = "economicon.devtools:inspector-what-it-holds";
    private const string WhichMetrics = "economicon.devtools:inspector-which-metrics";
    private const string WhichViews = "economicon.devtools:inspector-which-views";
    private const string Stores = "economicon.devtools:inspector-stores";
    private const string Metrics = "economicon.devtools:inspector-metrics";
    private const string Views = "economicon.devtools:inspector-views";
    private const string ProfileSystems = "economicon.devtools:profiler-systems-button";
    private const string SystemsListing = "economicon.devtools:profiler-systems";
    private const string ThePanel = "testmod.devtools:panel";
    private const string TheHeading = "testmod.devtools:heading";
    private const string TheModsBar = "testmod.devtools:warmth";

    /// <summary>The warmth the mod's own pack says its bar is full at, which its own def type carries.</summary>
    private const long TheWarmthItIsFullAt = 20;

    /// <summary>
    /// Everything the mod's simulation side brings, in one run of the tools: its own store in the
    /// inspector's listing of what the world holds, its metric series in the inspector's series listing, its
    /// inspector view among the views, and its system under its own module in the profiler. Each of these is
    /// proved on its own elsewhere; what this proves is that one world's tools show all four at once, which
    /// is what a modder opening the tools over a game of his own gets.
    /// </summary>
    [Test]
    public void TheTools_OverAWorldTheModRegisteredInto_ShowItsStoreMetricViewAndSystemInOneRun()
    {
        using var game = WorldUnderTheTools.StartedPlotting();

        game.ClickAndWaitForTheAnswer(WhatItHolds);
        var stores = game.WhatItShows(Stores);
        game.ClickAndWaitForTheAnswer(WhichMetrics);
        var metrics = game.WhatItShows(Metrics);
        game.ClickAndWaitForTheAnswer(WhichViews);
        var views = game.WhatItShows(Views);
        game.ClickAndWaitForTheAnswer(ProfileSystems);
        var systems = game.WhatItShows(SystemsListing);

        Assert.Multiple(() =>
        {
            Assert.That(stores, Does.Contain(TestMod.StockroomModule.Stock.ToString()), "the mod's own store");
            Assert.That(metrics, Does.Contain(TestMod.StockroomModule.CratesDelivered), "its metric series");
            Assert.That(
                views,
                Does.Contain(TestMod.CatalogueModule.View).And.Contain(TestMod.CatalogueModule.ViewTitle),
                "its inspector view");
            Assert.That(
                systems,
                Does.Contain(TestMod.StockroomModule.System.ToString())
                    .And.Contain(TestMod.StockroomModule.Named),
                "and its system under the module that brought it");
        });
    }

    /// <summary>
    /// The mod's own panel in the tools' screen: a column, a heading and a widget of a kind the mod
    /// registered itself, every one of them declared in the mod's own pack and read off the tree an agent
    /// reads. Nothing in the engine names the panel, the kind or the pack.
    /// </summary>
    [Test]
    public void TheTools_WithTheModsOwnPackLoaded_HoldItsPanelBesideTheirOwnToolsWithItsOwnWidgetKind()
    {
        using var tools = TheToolsWithTheModsPanel();

        using var tree = JsonDocument.Parse(tools.Ask("ui:tree"));
        var widgets = tree.RootElement.GetProperty("widgets").EnumerateArray().ToArray();
        var bar = Single(widgets, TheModsBar);
        TestContext.Out.WriteLine(Single(widgets, ThePanel).ToString());
        TestContext.Out.WriteLine(Single(widgets, TheHeading).ToString());
        TestContext.Out.WriteLine(bar.ToString());
        Assert.Multiple(() =>
        {
            Assert.That(
                widgets.Select(widget => widget.GetProperty("id").GetString()),
                Is.SupersetOf(new[] { ThePanel, TheHeading, TheModsBar, "economicon.devtools:profiler" }),
                "the mod's panel under its own IDs, beside the tools the engine's own pack declared");
            Assert.That(
                bar.GetProperty("kind").GetString(),
                Is.EqualTo(WarmthBarType.Kind.ToString()),
                "the widget kind the mod registered of its own");
            Assert.That(
                bar.GetProperty("state").GetProperty("warmest").GetInt64(),
                Is.EqualTo(TheWarmthItIsFullAt),
                "full at the warmth the mod's own pack wrote, read through the def type it declares");
            Assert.That(
                Single(widgets, ThePanel).GetProperty("bounds").GetProperty("width").GetInt32(),
                Is.GreaterThan(0),
                "and laid out in the strip the engine's tools sit in");
        });
    }

    /// <summary>
    /// A click on the mod's own widget by ID, which its own kind answers: the panel is as reachable to an
    /// agent as any of the engine's own tools (.claude/rules/visibility.md).
    /// </summary>
    [Test]
    public void TheModsOwnWidget_ClickedByWidgetId_AnswersTheClickAndShowsTheWarmthItTookFromIt()
    {
        using var tools = TheToolsWithTheModsPanel();

        using var clicked = JsonDocument.Parse(
            tools.Ask("ui:click", $$"""{"widget":"{{TheModsBar}}"}"""));

        using var tree = JsonDocument.Parse(tools.Ask("ui:tree"));
        Assert.Multiple(() =>
        {
            Assert.That(clicked.RootElement.GetProperty("refusal").GetString(), Is.EqualTo("none"));
            Assert.That(
                Single(tree.RootElement.GetProperty("widgets").EnumerateArray().ToArray(), TheModsBar)
                    .GetProperty("state").GetProperty("warmth").GetInt64(),
                Is.GreaterThan(0),
                "the warmth the click left the bar at, read off the tree with no picture of it");
        });
    }

    // The tools with the mod's pack in the load order after their own, its widget kinds registered beside the
    // engine's and its def types brought by its own module: every one of these is the public call a game's
    // program makes for any mod, and the mod itself is what names them.
    private static ToolsOverTheControlApi TheToolsWithTheModsPanel() =>
        ToolsOverTheControlApi.OpenWith(
            WarmthBarType.RegisteredBesideTheEngineKinds(),
            new ScreenModule(),
            TestPackFolder.ModPanel);

    private static JsonElement Single(JsonElement[] widgets, string id) =>
        widgets.Single(widget => string.Equals(
            widget.GetProperty("id").GetString(), id, StringComparison.Ordinal));
}
