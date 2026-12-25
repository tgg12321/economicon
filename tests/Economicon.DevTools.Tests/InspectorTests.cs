// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.DevTools.Tests;

/// <summary>
/// The tools' inspector over a running game: what the world holds, a page of a million-row store, one entity
/// in every component it is in, and one def's fields with the pack each value came from. Every one of them
/// is driven by widget ID with no graphics, and every value shown came out of an answer the run wrote at a
/// tick boundary (work/m5-inspector-profiler/goal.md, <i>World inspector</i>, <i>Never from live state</i>).
/// </summary>
/// <remarks>One game host at a time in a process, as every other fixture that opens one here.</remarks>
[NonParallelizable]
public class InspectorTests
{
    private const string Open = "economicon.devtools:inspector-open";
    private const string WhatItHolds = "economicon.devtools:inspector-what-it-holds";
    private const string Forward = "economicon.devtools:inspector-forward";
    private const string Back = "economicon.devtools:inspector-back";
    private const string State = "economicon.devtools:inspector-state";
    private const string Page = "economicon.devtools:inspector-page";
    private const string Stores = "economicon.devtools:inspector-stores";
    private const string Rows = "economicon.devtools:inspector-rows";
    private const string Entity = "economicon.devtools:inspector-entity";
    private const string Def = "economicon.devtools:inspector-def";

    // The widgets the inspector shows its answers in: the tick it is of, which part of the answer it is, and
    // the four listings. A frame of a page lays out these and never a widget per row.
    private const int TheInspectorsOwnWidgets = 6;

    // The widget def a mod patches the text of in the restyle pack beside the tools' own, which is the def
    // this test opens to see a value a mod set.
    private const string ThePatchedDef = "def/economicon.devtools:console-heading";

    [Test]
    public void Inspector_BeforeAnythingIsAsked_SaysSoRatherThanShowingStateOfNoTick()
    {
        using var game = WorldUnderTheTools.Started();

        Assert.Multiple(() =>
        {
            Assert.That(game.WhatItShows(State), Is.EqualTo("Nothing asked yet."));
            Assert.That(game.WhatItShows(Rows), Does.Contain("Nothing"));
        });
    }

    [Test]
    public void Inspector_AskedWhatTheWorldHolds_NamesEveryStoreAndDefByPackName()
    {
        using var game = WorldUnderTheTools.Started();

        game.ClickAndWaitForTheAnswer(WhatItHolds);

        Assert.Multiple(() =>
        {
            Assert.That(game.WhatItShows(Stores), Does.Contain(WorldUnderTheTools.Ledger));
            Assert.That(
                game.WhatItShows(State),
                Does.Contain("tick 1"),
                "the state on show is of the boundary the run answered at");
        });
    }

    [Test]
    public void Inspector_AskedForAStore_ShowsThePagesRowsBehindTheirRowNumbersWithTheTotalAndTheNextPage()
    {
        using var game = WorldUnderTheTools.Started();

        game.TypeTheQuery(WorldUnderTheTools.Ledger);
        game.ClickAndWaitForTheAnswer(Open);

        Assert.Multiple(() =>
        {
            Assert.That(
                game.WhatItShows(Rows).Split('\n', StringSplitOptions.RemoveEmptyEntries),
                Has.Length.EqualTo(StateQueries.RowsAPage + 1),
                "a page of rows behind the line naming the columns");
            Assert.That(
                game.WhatItShows(Rows),
                Does.Contain($"0 {WorldUnderTheTools.WhatTheFirstRowHolds} 0"),
                "the first row behind its own row number, as the world holds it");
            Assert.That(
                game.WhatItShows(Page),
                Does.Contain("0 to 15").And.Contain(WorldUnderTheTools.RowsOfTheLedger.ToString(
                    System.Globalization.CultureInfo.InvariantCulture)).And.Contain("next 16"),
                "where the page starts, how many rows there are in all, and where the next page starts");
        });
    }

    // The bug this catches is an inspector that reads a store by holding its rows: a million-row store would
    // lay out and draw a million lines, and the frame it is opened on would hitch.
    [Test]
    public void Inspector_PagingAMillionRowStore_LaysOutAndDrawsNoRowOutsideThePage()
    {
        using var game = WorldUnderTheTools.Started();
        game.TypeTheQuery(WorldUnderTheTools.Ledger);

        game.ClickAndWaitForTheAnswer(Open);
        var first = game.WhatItLaidOut(Rows);
        var firstFrame = game.TheFrameTheAnswerArrivedOn;
        game.ClickAndWaitForTheAnswer(Forward);
        var second = game.WhatItLaidOut(Rows);
        var secondFrame = game.TheFrameTheAnswerArrivedOn;
        var secondPage = game.WhatItShows(Page);
        game.ClickAndWaitForTheAnswer(Back);
        var backAgain = game.WhatItShows(Page);

        Assert.Multiple(() =>
        {
            Assert.That(
                first.Lines,
                Is.EqualTo(StateQueries.RowsAPage + 1),
                "the page's rows and the line of column types, and nothing of the other 999,984 rows");
            Assert.That(
                second.Lines,
                Is.EqualTo(first.Lines),
                "and the page after it costs the same layout, however far into the store it is");
            Assert.That(
                second.GlyphCount,
                Is.LessThan(StateQueries.RowsAPage * ToolsScreen.MostCharactersALineHolds),
                "the glyphs drawn are the page's own, not a store's");
            Assert.That(
                secondFrame.WidgetsLaidOut,
                Is.LessThanOrEqualTo(firstFrame.WidgetsLaidOut).And.LessThan(TheInspectorsOwnWidgets),
                "the frame a page deep in the store arrived on laid out the inspector's own widgets, no more");
            Assert.That(
                secondFrame.GlyphRunsRebuilt,
                Is.LessThan(TheInspectorsOwnWidgets),
                "and built that many glyph runs again, not one per row of the store");
            Assert.That(secondPage, Does.Contain("16 to 31").And.Contain("next 32"));
            Assert.That(backAgain, Does.Contain("0 to 15"), "and back again is the page before it");
        });
    }

    [Test]
    public void Inspector_AskedForAnEntity_ShowsEveryComponentItIsInWithTheirValues()
    {
        using var game = WorldUnderTheTools.Started();

        game.TypeTheQuery(WorldUnderTheTools.TheEntity);
        game.ClickAndWaitForTheAnswer(Open);

        Assert.Multiple(() =>
        {
            Assert.That(game.WhatItShows(Entity), Does.Contain(WorldUnderTheTools.Coin));
            Assert.That(
                game.WhatItShows(Entity),
                Does.Contain(WorldUnderTheTools.WhatTheEntityHolds.ToString(
                    System.Globalization.CultureInfo.InvariantCulture)),
                "with what the entity holds in that component");
        });
    }

    [Test]
    public void Inspector_AskedForADefAModPatched_ShowsEachFieldWithThePackItsValueCameFrom()
    {
        using var game = WorldUnderTheTools.StartedWith(TestPackFolder.RestyleMod);

        game.TypeTheQuery(ThePatchedDef);
        game.ClickAndWaitForTheAnswer(Open);

        var shown = game.WhatItShows(Def);
        Assert.Multiple(() =>
        {
            Assert.That(shown, Does.Contain("[economicon.devtools]"), "a field the tools' own pack wrote");
            Assert.That(
                shown,
                Does.Contain("[testpack.devtools-restyle]"),
                "and the field the mod patched, named by the mod's own pack");
        });
    }

    // The inspector has one way into a world: the query the host answers between two ticks. A game that
    // bound no writer leaves it showing nothing, which is what says nothing here reads a store itself.
    [Test]
    public void Inspector_OverAGameThatAnswersNoQuery_ShowsNothingAndSaysWhy()
    {
        using var game = WorldUnderTheTools.StartedAnsweringNoQuery();

        game.ClickAndWaitForTheAnswer(WhatItHolds);

        Assert.Multiple(() =>
        {
            Assert.That(game.WhatItShows(Stores), Does.Contain("Nothing"));
            Assert.That(game.WhatItShows(Page), Does.Contain("state"));
            Assert.That(game.WhatItShows(State), Is.EqualTo("Nothing asked yet."));
        });
    }

    [Test]
    public void Inspector_AskedForAStoreTheWorldDoesNotHold_SaysWhatItHoldsAndGoesOnAnswering()
    {
        using var game = WorldUnderTheTools.Started();
        game.TypeTheQuery("testinspect:nothing");

        game.ClickAndWaitForTheAnswer(Open);
        var refused = game.WhatItShows(Page);
        game.TypeTheQuery(WorldUnderTheTools.Ledger);
        game.ClickAndWaitForTheAnswer(Open);

        Assert.Multiple(() =>
        {
            Assert.That(refused, Does.Contain("testinspect:nothing").And.Contain(WorldUnderTheTools.Ledger));
            Assert.That(game.WhatItShows(Page), Does.Contain("0 to 15"), "and the next query is answered");
        });
    }

    [Test]
    public void Inspector_AskedForATextThatNamesNoState_SaysWhyWithoutAskingTheRun()
    {
        using var game = WorldUnderTheTools.Started();
        game.TypeTheQuery("ledger");

        Assert.That(
            game.Screen.ClickAndGiveWhatIsBound(Open, atMilliseconds: 0),
            Is.EqualTo(UI.InputRefusal.None));
        game.Frame();

        Assert.Multiple(() =>
        {
            Assert.That(game.Queries.Waiting, Is.False, "nothing was queued for the run");
            Assert.That(game.WhatItShows(Page), Does.Contain("ledger"));
        });
    }

    [Test]
    public void Inspector_WhileTheQueryFieldIsEmpty_AsksNothingAndLeavesWhatItShows()
    {
        using var game = WorldUnderTheTools.Started();
        game.ClickAndWaitForTheAnswer(WhatItHolds);
        var held = game.WhatItShows(Stores);

        Assert.That(
            game.Screen.ClickAndGiveWhatIsBound(Open, atMilliseconds: 0),
            Is.EqualTo(UI.InputRefusal.None));
        game.Frame();

        Assert.Multiple(() =>
        {
            Assert.That(game.Queries.Waiting, Is.False);
            Assert.That(game.WhatItShows(Stores), Is.EqualTo(held));
        });
    }
}
