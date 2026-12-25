// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// The one text form that names state: a store's rows, one row of it, one field of that row, an entity, one
/// field of an entity's component, or a metric series. Scenario files, <c>econ inspect</c> and watches all
/// read this form, so what it parses and what it refuses is the whole contract, and the text a parsed query
/// prints is the text it was written in (work/m2-queries-watches, T1).
/// </summary>
public class StateQueryTests
{
    // The three cultures goal.md names; a query is parsed and printed the same in all of them, since its
    // numbers are plain digits either way (EntityIdTests says the same of an entity ID).
    private const string Invariant = WhileTheCultureIs.Invariant;
    private const string English = "en-US";
    private const string Turkish = "tr-TR";

    private static readonly string[] EveryForm =
    [
        "pack:name",
        "pack:name/row",
        "pack:name/row/field",
        "slot#reuse",
        "pack:name/slot#reuse",
        "pack:name/slot#reuse/field",
        "metric/pack:name",
        "def/pack:name",
        "ids",
        "metrics",
        "views",
        "view/pack:name",
        "systems",
    ];

    // One text of each shape the form has, as a scenario file or a command line writes it.
    private const string EveryRowOfAStore = "testmod:stock";
    private const string OneRow = "testmod:stock/3";
    private const string OneFieldOfARow = "testmod:stock/3/1";
    private const string OneEntity = "7#1";
    private const string OneEntitysComponent = "testmod:order/7#1";
    private const string OneFieldOfAnEntity = "testmod:order/7#1/1";
    private const string OneMetricSeries = "metric/engine:tick-count";
    private const string OneDef = "def/testmod:iron";
    private const string TheIdTable = "ids";
    private const string EveryMetricSeries = "metrics";
    private const string EveryInspectorView = "views";
    private const string OneInspectorView = "view/testmod:catalogue";
    private const string EverySystem = "systems";

    [TestCase(EveryRowOfAStore, StateQueryShape.Store)]
    [TestCase(OneRow, StateQueryShape.Row)]
    [TestCase(OneFieldOfARow, StateQueryShape.Field)]
    [TestCase(OneEntity, StateQueryShape.Entity)]
    [TestCase(OneEntitysComponent, StateQueryShape.Row)]
    [TestCase(OneFieldOfAnEntity, StateQueryShape.Field)]
    [TestCase(OneMetricSeries, StateQueryShape.Series)]
    [TestCase(OneDef, StateQueryShape.Def)]
    [TestCase(TheIdTable, StateQueryShape.Ids)]
    [TestCase(EveryMetricSeries, StateQueryShape.Metrics)]
    [TestCase(EveryInspectorView, StateQueryShape.Views)]
    [TestCase(OneInspectorView, StateQueryShape.View)]
    [TestCase(EverySystem, StateQueryShape.Systems)]
    public void ReasonItIsNotAQuery_OfAShapeOfTheForm_IsNoReason_AndTheQueryIsOfThatShape(
        string text, StateQueryShape shape)
    {
        var reason = StateQuery.ReasonItIsNotAQuery(text, out var query);

        Assert.Multiple(() =>
        {
            Assert.That(reason, Is.Null);
            Assert.That(query.Shape, Is.EqualTo(shape));
        });
    }

    // The text a query prints is the text it was read from, in every culture: it goes into report.json, into
    // a watch's answer and into a message, and is read back from all three.
    [TestCase(EveryRowOfAStore)]
    [TestCase(OneRow)]
    [TestCase(OneFieldOfARow)]
    [TestCase(OneEntity)]
    [TestCase(OneEntitysComponent)]
    [TestCase(OneFieldOfAnEntity)]
    [TestCase(OneMetricSeries)]
    [TestCase(OneDef)]
    [TestCase(TheIdTable)]
    [TestCase(EveryMetricSeries)]
    [TestCase(EveryInspectorView)]
    [TestCase(OneInspectorView)]
    [TestCase(EverySystem)]
    public void ToString_OfEveryShapeOfTheForm_IsTheTextItWasWrittenIn(string text)
    {
        StateQuery.ReasonItIsNotAQuery(text, out var query);

        Assert.That(query.ToString(), Is.EqualTo(text));
    }

    [TestCase(Invariant)]
    [TestCase(English)]
    [TestCase(Turkish)]
    public void ToString_WhateverTheCulture_WritesItsRowAndFieldInPlainDigits(string culture)
    {
        StateQuery.ReasonItIsNotAQuery(OneFieldOfARow, out var query);

        using var _ = new WhileTheCultureIs(culture);

        Assert.That(query.ToString(), Is.EqualTo(OneFieldOfARow));
    }

    // What each shape names, read off the query: the store or series it is about, which row, which entity
    // and which field, so whoever answers it does not parse the text again.
    [Test]
    public void ReasonItIsNotAQuery_OfOneFieldOfARow_NamesTheStoreTheRowAndTheField()
    {
        StateQuery.ReasonItIsNotAQuery(OneFieldOfARow, out var query);

        Assert.Multiple(() =>
        {
            Assert.That(query.Id.ToString(), Is.EqualTo("testmod:stock"));
            Assert.That(query.Row, Is.EqualTo(3));
            Assert.That(query.Field, Is.EqualTo(1));
            Assert.That(query.NamesAnEntity, Is.False);
        });
    }

    [Test]
    public void ReasonItIsNotAQuery_OfOneFieldOfAnEntity_NamesTheComponentTheEntityAndTheField()
    {
        StateQuery.ReasonItIsNotAQuery(OneFieldOfAnEntity, out var query);

        Assert.Multiple(() =>
        {
            Assert.That(query.Id.ToString(), Is.EqualTo("testmod:order"));
            Assert.That(query.Entity, Is.EqualTo(EntityId.Parse("7#1")));
            Assert.That(query.Field, Is.EqualTo(1));
            Assert.That(query.NamesAnEntity, Is.True);
        });
    }

    [Test]
    public void ReasonItIsNotAQuery_OfAnEntityOnItsOwn_NamesTheEntityAndNoStore()
    {
        StateQuery.ReasonItIsNotAQuery(OneEntity, out var query);

        Assert.Multiple(() =>
        {
            Assert.That(query.Entity, Is.EqualTo(EntityId.Parse("7#1")));
            Assert.That(query.Id.ToString(), Is.Empty);
        });
    }

    [Test]
    public void ReasonItIsNotAQuery_OfAMetricSeries_NamesTheSeries()
    {
        StateQuery.ReasonItIsNotAQuery(OneMetricSeries, out var query);

        Assert.That(query.Id.ToString(), Is.EqualTo("engine:tick-count"));
    }

    [Test]
    public void ReasonItIsNotAQuery_OfOneDef_NamesTheDef()
    {
        StateQuery.ReasonItIsNotAQuery(OneDef, out var query);

        Assert.That(query.Id.ToString(), Is.EqualTo("testmod:iron"));
    }

    // The ID table is the whole table of the world it is asked of, so the query names nothing beside itself.
    [Test]
    public void ReasonItIsNotAQuery_OfTheIdTable_NamesNoStoreRowOrField()
    {
        StateQuery.ReasonItIsNotAQuery(TheIdTable, out var query);

        Assert.Multiple(() =>
        {
            Assert.That(query.Id.ToString(), Is.Empty);
            Assert.That(query.Row, Is.Zero);
            Assert.That(query.Field, Is.Zero);
            Assert.That(query.NamesAnEntity, Is.False);
        });
    }

    // Every kind of mistake the text alone can be wrong about, with one case for each: the message names the
    // part that is wrong and the form that was expected, so a reader is told what to type.
    [TestCase("", "empty", TestName = "ReasonItIsNotAQuery_OfAnEmptyQuery_SaysSo")]
    [TestCase("  ", "empty", TestName = "ReasonItIsNotAQuery_OfBlankSpace_SaysItIsEmpty")]
    [TestCase("stock", "'pack:name'", TestName = "ReasonItIsNotAQuery_OfAStoreThatIsNoId_NamesTheForm")]
    [TestCase("TESTMOD:stock/0", "'pack:name'", TestName = "ReasonItIsNotAQuery_OfAStoreIdNoPackCanHave_NamesTheForm")]
    [TestCase("testmod:stock/-1", "whole number from 0", TestName = "ReasonItIsNotAQuery_OfARowBelowZero_NamesTheRow")]
    [TestCase("testmod:stock/one", "whole number from 0", TestName = "ReasonItIsNotAQuery_OfARowThatIsNoNumber_NamesTheRow")]
    [TestCase("testmod:stock/0/-1", "field", "whole number from 0", TestName = "ReasonItIsNotAQuery_OfAFieldBelowZero_NamesTheField")]
    [TestCase("testmod:stock/0/one", "field", "whole number from 0", TestName = "ReasonItIsNotAQuery_OfAFieldThatIsNoNumber_NamesTheField")]
    [TestCase("testmod:order/0#0/0", "entity", "odd", TestName = "ReasonItIsNotAQuery_OfAnEntityThatCanNeverBeAlive_SaysWhy")]
    [TestCase("0#0", "entity", "odd", TestName = "ReasonItIsNotAQuery_OfALoneEntityThatCanNeverBeAlive_SaysWhy")]
    [TestCase("testmod:stock/", "empty", TestName = "ReasonItIsNotAQuery_OfATrailingPart_SaysThePartIsEmpty")]
    [TestCase("testmod:stock//0", "empty", TestName = "ReasonItIsNotAQuery_OfAnEmptyPart_SaysSo")]
    [TestCase("/testmod:stock", "empty", TestName = "ReasonItIsNotAQuery_OfALeadingSeparator_SaysThePartIsEmpty")]
    [TestCase("testmod:stock/0/0/0", "parts", TestName = "ReasonItIsNotAQuery_OfMorePartsThanAnyShapeHas_SaysHowManyItIsIn")]
    [TestCase("7#1/0", "entity", TestName = "ReasonItIsNotAQuery_OfAFieldOnALoneEntity_NamesTheEntityForms")]
    [TestCase("metric/stock", "metric", "'pack:name'", TestName = "ReasonItIsNotAQuery_OfAMetricSeriesThatIsNoId_NamesTheForm")]
    [TestCase("metric", "metric", TestName = "ReasonItIsNotAQuery_OfTheWordMetricOnItsOwn_NamesTheSeriesForm")]
    [TestCase("metric/engine:tick-count/0", "metric", TestName = "ReasonItIsNotAQuery_OfAMetricSeriesWithAnExtraPart_NamesTheSeriesForm")]
    [TestCase("def/iron", "def", "'pack:name'", TestName = "ReasonItIsNotAQuery_OfADefThatIsNoId_NamesTheForm")]
    [TestCase("def", "def", TestName = "ReasonItIsNotAQuery_OfTheWordDefOnItsOwn_NamesTheDefForm")]
    [TestCase("def/testmod:iron/0", "def", TestName = "ReasonItIsNotAQuery_OfADefWithAnExtraPart_NamesTheDefForm")]
    [TestCase("ids/engine:content", "ids", TestName = "ReasonItIsNotAQuery_OfTheIdTableWithAnExtraPart_NamesTheIdsForm")]
    [TestCase("metrics/engine:ticks", "metrics", TestName = "ReasonItIsNotAQuery_OfTheMetricListWithAnExtraPart_NamesTheMetricsForm")]
    [TestCase("views/testmod:catalogue", "views", TestName = "ReasonItIsNotAQuery_OfTheViewListWithAnExtraPart_NamesTheViewsForm")]
    [TestCase("view", "view", TestName = "ReasonItIsNotAQuery_OfTheWordViewOnItsOwn_NamesTheViewForm")]
    [TestCase("view/catalogue", "view", "'pack:name'", TestName = "ReasonItIsNotAQuery_OfAnInspectorViewThatIsNoId_NamesTheForm")]
    [TestCase("view/testmod:catalogue/0", "view", TestName = "ReasonItIsNotAQuery_OfAnInspectorViewWithAnExtraPart_NamesTheViewForm")]
    [TestCase("systems/testmod:cataloguing", "systems", TestName = "ReasonItIsNotAQuery_OfTheSystemListWithAnExtraPart_NamesTheSystemsForm")]
    public void ReasonItIsNotAQuery_OfTextOfNoShapeOfTheForm_IsARefusalNamingThePart(
        string text, params string[] whatItMustSay)
    {
        var reason = StateQuery.ReasonItIsNotAQuery(text, out _);

        Assert.That(reason, Is.Not.Null);
        foreach (var said in whatItMustSay)
        {
            Assert.That(reason, Does.Contain(said));
        }
    }

    // A refused query leaves nothing behind that a caller could mistake for an answer.
    [Test]
    public void ReasonItIsNotAQuery_OfTextOfNoShapeOfTheForm_LeavesTheQueryAsItsDefault()
    {
        StateQuery.ReasonItIsNotAQuery("testmod:stock/0/0/0", out var query);

        Assert.That(query, Is.EqualTo(default(StateQuery)));
    }

    // Help and the format document list these, so a reader types one of them: each is a template of the form
    // and none is left out of the listing.
    [Test]
    public void Forms_AreTheShapesTheFormHas() => Assert.That(StateQuery.Forms, Is.EqualTo(EveryForm));
}
