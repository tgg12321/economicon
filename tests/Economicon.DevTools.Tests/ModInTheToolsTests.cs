// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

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
}
