// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// What a module registers as an inspector view, and what a reader gets back: the one list the tools show
/// and the control API answers, and the rows of the one chosen, written by the module that registered it
/// (work/m5-inspector-profiler/goal.md, <i>World inspector</i>). A view is declared here, with no reference
/// to any interface: an engine view and a mod's arrive the same way and are read the same way.
/// </summary>
public class WorldInspectorViewTests
{
    private static readonly StateLimits Limits = StateLimits.Of(16, 64);

    // The shelf view's rows in the order it writes them, which one page after another must read exactly once.
    private static readonly string[] EveryShelfRow = ["top", "middle", "lower"];

    [Test]
    public void GetInspectorView_OfAWorldsViews_ListsEachWithItsIdAndTitle()
    {
        using var host = new WorldHost();
        var world = host.Build([new InspectorViewModule()]);

        Assert.Multiple(() =>
        {
            Assert.That(world.InspectorViewCount, Is.EqualTo(2));
            Assert.That(world.GetInspectorView(0).Id.ToString(), Is.EqualTo(InspectorViewModule.Crates));
            Assert.That(world.GetInspectorView(0).Title, Is.EqualTo(InspectorViewModule.CratesTitle));
            Assert.That(world.GetInspectorView(1).Id.ToString(), Is.EqualTo(InspectorViewModule.Shelf));
            Assert.That(world.GetInspectorView(1).Title, Is.EqualTo(InspectorViewModule.ShelfTitle));
        });
    }

    /// <summary>
    /// The list is in the views' own ID order, not in the order the modules registered them: the claim
    /// module's own ID sorts after the shelving module's, so it registers second, yet its view's ID sorts
    /// first and comes first in the list.
    /// </summary>
    [Test]
    public void GetInspectorView_OfViewsTwoModulesRegistered_ListsThemInTheirOwnIdOrder()
    {
        using var host = new WorldHost();
        var world = host.Build([new InspectorViewModule(), new InspectorViewClaimModule()]);

        var ids = new string[world.InspectorViewCount];
        for (var i = 0; i < ids.Length; i++)
        {
            ids[i] = world.GetInspectorView(i).Id.ToString();
        }

        Assert.That(
            ids,
            Is.EqualTo(new[] { InspectorViewClaimModule.Claimed, InspectorViewModule.Crates, InspectorViewModule.Shelf }));
    }

    /// <summary>
    /// Two modules claiming one view ID fail the world's load, naming both: a tools panel that showed
    /// whichever of them registered first would show a different view in two hosts that handed the same
    /// modules in in a different order.
    /// </summary>
    [Test]
    public void Build_WithTwoModulesRegisteringOneInspectorViewId_FailsTheLoadNamingBoth()
    {
        using var host = new WorldHost();
        var builder = host.Builder(
            [new InspectorViewModule(), new InspectorViewClaimModule(InspectorViewModule.Shelf)]);

        var error = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(
            error!.Message,
            Does.Contain(InspectorViewModule.Shelf).And.Contain("a:shelving").And.Contain("z:claiming"));
    }

    [Test]
    public void Write_OfEveryInspectorView_ListsEachWithItsTitle()
    {
        using var host = new WorldHost();
        var world = host.Build([new InspectorViewModule()]);

        Assert.That(
            JsonOf(world, "views", Limits.FirstPage),
            Is.EqualTo(
                $$"""
                {"query":"views","shape":"views","total":2,"from":0,"views":[{"view":"{{InspectorViewModule.Crates}}","title":"{{InspectorViewModule.CratesTitle}}"},{"view":"{{InspectorViewModule.Shelf}}","title":"{{InspectorViewModule.ShelfTitle}}"}],"next":null}
                """));
    }

    // The rows are the module's own, read off its own store: the engine names neither the rows nor what they
    // hold (.claude/rules/moddability.md).
    [Test]
    public void Write_OfAnInspectorView_WritesTheRowsItsModuleWrote()
    {
        using var host = new WorldHost();
        var world = host.Build([new InspectorViewModule()]);

        Assert.That(
            JsonOf(world, "view/" + InspectorViewModule.Shelf, Limits.FirstPage),
            Is.EqualTo(
                $$"""
                {"query":"view/{{InspectorViewModule.Shelf}}","shape":"view","view":"{{InspectorViewModule.Shelf}}","title":"{{InspectorViewModule.ShelfTitle}}","total":2,"from":0,"rows":[{"label":"top","value":"0"},{"label":"middle","value":"1"}],"next":null}
                """));
    }

    // A view is paged like every other answer: a view of more rows than a page holds is read a page at a
    // time, and each row is read exactly once.
    [Test]
    public void Write_OfAnInspectorViewFromTheRowAnAnswerNamesNext_ReadsEachRowExactlyOnce()
    {
        using var host = new WorldHost();
        var world = host.Build([new InspectorViewModule(rows: 3)]);
        var walked = new List<string>();

        for (int? from = 0; from is { } at;)
        {
            using var page = JsonDocument.Parse(
                JsonOf(world, "view/" + InspectorViewModule.Shelf, StatePage.Of(Limits, at, limit: 2)));
            walked.AddRange(page.RootElement.GetProperty("rows").EnumerateArray()
                .Select(row => row.GetProperty("label").GetString()!));
            from = page.RootElement.GetProperty("next") is { ValueKind: JsonValueKind.Number } next
                ? next.GetInt32()
                : null;
        }

        Assert.That(walked, Is.EqualTo(EveryShelfRow));
    }

    [Test]
    public void Write_OfAnInspectorViewTheWorldDoesNotHold_IsRefusedNamingWhatItHolds()
    {
        using var host = new WorldHost();
        var world = host.Build([new InspectorViewModule()]);

        var refusal = Assert.Throws<ArgumentException>(
            () => JsonOf(world, "view/b:nothing", Limits.FirstPage));

        Assert.That(
            refusal!.Message,
            Does.Contain("no inspector view 'b:nothing'").And.Contain(InspectorViewModule.Shelf));
    }

    [Test]
    public void Write_OfAnInspectorViewOfAWorldWithNone_IsRefusedSayingNoModuleRegisteredOne()
    {
        using var host = new WorldHost();
        var world = host.Build([new RegisteringModule("b:bare", static _ => { })]);

        var refusal = Assert.Throws<ArgumentException>(
            () => JsonOf(world, "view/b:nothing", Limits.FirstPage));

        Assert.That(refusal!.Message, Does.Contain("no module of this world registered an inspector view"));
    }

    // A mod's view is a mod's code: whatever it throws is the answer's refusal, naming the view and the
    // module, and the run goes on (.claude/rules/moddability.md).
    [Test]
    public void Write_OfAnInspectorViewWhoseModuleThrows_IsRefusedNamingTheViewAndTheModule()
    {
        using var host = new WorldHost();
        var world = host.Build([new InspectorViewModule(throws: true)]);

        var refusal = Assert.Throws<ArgumentException>(
            () => JsonOf(world, "view/" + InspectorViewModule.Shelf, Limits.FirstPage));

        Assert.That(
            refusal!.Message,
            Does.Contain(InspectorViewModule.Shelf)
                .And.Contain("a:shelving")
                .And.Contain(InspectorViewModule.WhatItThrows));
    }

    // A view that writes past the bound is a runaway loop in a mod, not an answer: it is refused naming the
    // bound rather than read until the host runs out of bytes.
    [Test]
    public void Add_PastTheMostRowsAViewMayWrite_IsRefusedNamingTheBound()
    {
        using var host = new WorldHost();
        var world = host.Build([new InspectorViewModule(rows: InspectorRows.MostRowsAViewMayWrite + 1)]);

        var refusal = Assert.Throws<ArgumentException>(
            () => JsonOf(world, "view/" + InspectorViewModule.Shelf, Limits.FirstPage));

        Assert.That(
            refusal!.Message,
            Does.Contain(InspectorRows.MostRowsAViewMayWrite.ToString(System.Globalization.CultureInfo.InvariantCulture)));
    }

    // A claim and a watch read one store of a world, and a view is none: both say so rather than looking for
    // a store of that name.
    [Test]
    public void Watch_OfAnInspectorView_SaysItIsNoStoreOfAWorld()
    {
        using var host = new WorldHost();
        var world = host.Build([new InspectorViewModule()]);
        StateQuery.ReasonItIsNotAQuery("view/" + InspectorViewModule.Shelf, out var view);
        StateQuery.ReasonItIsNotAQuery("views", out var views);

        Assert.Multiple(() =>
        {
            Assert.That(Assert.Throws<ArgumentException>(() => world.Watch(view))!.Message, Does.Contain("no one store of a world"));
            Assert.That(Assert.Throws<ArgumentException>(() => world.Watch(views))!.Message, Does.Contain("no one store of a world"));
        });
    }

    private static string JsonOf(World world, string query, StatePage page)
    {
        Assert.That(StateQuery.ReasonItIsNotAQuery(query, out var parsed), Is.Null, query);
        using var output = new MemoryStream();
        WorldStateJson.Write(world, parsed, page, output);

        return Encoding.UTF8.GetString(output.ToArray());
    }
}
