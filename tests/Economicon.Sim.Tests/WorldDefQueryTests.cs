// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Sim.Tests;

// A world built from packs holds its content as dense IDs, which mean nothing outside the run that assigned
// them (.claude/rules/moddability.md). These are the two queries that read the content back out: one def by
// its pack:name, and the table that maps every dense ID of the run to the pack:name it stands for.
public class WorldDefQueryTests
{
    private const string Store = "test:ledger";

    private const string Thing = "sample:thing-002";

    private static readonly StateLimits Limits = StateLimits.Of(16, 64);

    [Test]
    public void Write_OfADefOfTheWorldsContent_PrintsItsSlotAndEveryFieldInDeclarationOrder()
    {
        using var host = new WorldHost { Defs = SampleContent.Loaded() };
        var world = AWorldOf(host);
        var slot = SampleContent.SlotOf(host.Defs, new NamespacedId(Thing));

        Assert.That(
            JsonOf(world, "def/" + Thing, Limits.FirstPage),
            Is.EqualTo(
                $$"""
                {"query":"def/{{Thing}}","shape":"def","def":"{{Thing}}","slot":{{slot}},"total":9,"from":0,"fields":[{"path":"count","kind":"whole","value":"2","pack":"sample"},{"path":"rate","kind":"step","value":"1.5000000000","pack":"sample"},{"path":"enabled","kind":"truth","value":"false","pack":"sample"},{"path":"label","kind":"text","value":"thing two","pack":"sample"},{"path":"needs","kind":"reference","value":"sample:thing-001","pack":"sample"},{"path":"steps","kind":"list","value":"0","pack":"sample"},{"path":"measure","kind":"record","value":"","pack":"sample"},{"path":"measure.weight","kind":"step","value":"0.7500000000","pack":"sample"},{"path":"measure.limit","kind":"whole","value":"8","pack":"sample"}],"next":null}
                """));
    }

    // The pack each value came from is what tells a reader whether a mod set it: the inspector shows it and
    // `econ inspect` prints it, so both read one answer (work/m5-inspector-profiler/questions.md, A3).
    [Test]
    public void Write_OfADefAModPatched_SaysThePackEachFieldsValueCameFrom()
    {
        using var patch = ThingCountPack.Writing(count: 41);
        using var host = new WorldHost { Defs = SampleContent.Of(BasePack.Folder, patch.Folder) };
        var world = AWorldOf(host);

        using var answer = JsonDocument.Parse(
            JsonOf(world, "def/" + BasePack.FirstThing, StatePage.Of(Limits, from: 0, limit: 64)));
        var fields = answer.RootElement.GetProperty("fields");

        Assert.Multiple(() =>
        {
            Assert.That(
                PackOf(fields, "count"),
                Is.EqualTo("count"),
                "the field the mod patched came from the mod's own pack");
            Assert.That(
                PackOf(fields, "label"),
                Is.EqualTo("sample"),
                "and a field the mod left alone still comes from the pack that declared it");
        });
    }

    // A def is read a page of fields at a time, like every other listing: a def type a mod writes may hold
    // more fields than a reader wants at once.
    [Test]
    public void Write_OfADefFromTheFieldAnAnswerNamesNext_ReadsTheRestOfItsFields()
    {
        using var host = new WorldHost { Defs = SampleContent.Loaded() };
        var world = AWorldOf(host);

        using var first = JsonDocument.Parse(
            JsonOf(world, "def/" + Thing, StatePage.Of(Limits, from: 0, limit: 4)));
        using var rest = JsonDocument.Parse(
            JsonOf(world, "def/" + Thing, StatePage.Of(Limits, from: first.RootElement.GetProperty("next").GetInt32(), limit: null)));

        Assert.Multiple(() =>
        {
            Assert.That(first.RootElement.GetProperty("fields").GetArrayLength(), Is.EqualTo(4));
            Assert.That(first.RootElement.GetProperty("next").GetInt32(), Is.EqualTo(4));
            Assert.That(rest.RootElement.GetProperty("fields").GetArrayLength(), Is.EqualTo(5));
            Assert.That(rest.RootElement.GetProperty("fields")[0].GetProperty("path").GetString(), Is.EqualTo("needs"));
            Assert.That(rest.RootElement.GetProperty("next").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    [Test]
    public void Write_OfADefTheWorldsContentDoesNotHold_IsRefusedNamingWhatItHolds()
    {
        using var host = new WorldHost { Defs = SampleContent.Loaded() };
        var world = AWorldOf(host);

        var refusal = Assert.Throws<ArgumentException>(
            () => JsonOf(world, "def/sample:nothing", Limits.FirstPage));

        Assert.That(refusal!.Message, Does.Contain("no def 'sample:nothing'").And.Contain("sample:thing-001"));
    }

    [Test]
    public void Write_OfADefOfAWorldWithNoContent_IsRefusedSayingItRunsOnNoDefs()
    {
        using var host = new WorldHost();
        var world = AWorldOf(host);

        var refusal = Assert.Throws<ArgumentException>(
            () => JsonOf(world, "def/sample:thing-001", Limits.FirstPage));

        Assert.That(refusal!.Message, Does.Contain("is running on no content"));
    }

    [Test]
    public void Write_OfTheIdTable_NamesEveryStoreAndThenEveryDefByPackName()
    {
        using var host = new WorldHost { Defs = SampleContent.Loaded() };
        var world = AWorldOf(host);

        using var answer = JsonDocument.Parse(JsonOf(world, "ids", StatePage.Of(Limits, from: 0, limit: 64)));
        var entries = answer.RootElement.GetProperty("ids");
        var thing = SampleContent.SlotOf(host.Defs, new NamespacedId("sample:thing-001"));
        var ofTheThing = entries[world.StoreCount + thing];

        Assert.Multiple(() =>
        {
            Assert.That(answer.RootElement.GetProperty("total").GetInt32(), Is.EqualTo(world.StoreCount + SampleContent.Defs));
            Assert.That(entries[0].GetProperty("section").GetString(), Is.EqualTo("engine:stores"));
            Assert.That(entries[0].GetProperty("dense").GetInt32(), Is.Zero);
            Assert.That(entries[0].GetProperty("name").GetString(), Is.EqualTo(world.GetStore(0).Id.ToString()));
            Assert.That(ofTheThing.GetProperty("section").GetString(), Is.EqualTo("engine:content"));
            Assert.That(ofTheThing.GetProperty("dense").GetInt32(), Is.EqualTo(thing));
            Assert.That(ofTheThing.GetProperty("name").GetString(), Is.EqualTo("sample:thing-001"));
            Assert.That(answer.RootElement.GetProperty("next").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    [Test]
    public void Write_OfTheIdTableFromTheEntryAnAnswerNamesNext_ReadsEveryEntryExactlyOnce()
    {
        using var host = new WorldHost { Defs = SampleContent.Loaded() };
        var world = AWorldOf(host);
        var walked = new List<string>();

        for (int? from = 0; from is { } at;)
        {
            using var page = JsonDocument.Parse(JsonOf(world, "ids", StatePage.Of(Limits, at, limit: 3)));
            walked.AddRange(page.RootElement.GetProperty("ids").EnumerateArray()
                .Select(entry => entry.GetProperty("name").GetString()!));
            from = page.RootElement.GetProperty("next") is { ValueKind: JsonValueKind.Number } next
                ? next.GetInt32()
                : null;
        }

        Assert.That(walked, Has.Count.EqualTo(world.StoreCount + SampleContent.Defs));
    }

    // A claim and a watch read one store of a world; neither a def nor the ID table is one, so both say so
    // rather than looking for a store of that name.
    [Test]
    public void Watch_OfADefOrTheIdTable_SaysItIsNoStoreOfAWorld()
    {
        using var host = new WorldHost { Defs = SampleContent.Loaded() };
        var world = AWorldOf(host);
        StateQuery.ReasonItIsNotAQuery("def/" + Thing, out var def);
        StateQuery.ReasonItIsNotAQuery("ids", out var ids);

        Assert.Multiple(() =>
        {
            Assert.That(Assert.Throws<ArgumentException>(() => world.Watch(def))!.Message, Does.Contain("no one store of a world"));
            Assert.That(Assert.Throws<ArgumentException>(() => world.Watch(ids))!.Message, Does.Contain("no one store of a world"));
        });
    }

    private static string? PackOf(JsonElement fields, string path)
    {
        foreach (var field in fields.EnumerateArray())
        {
            if (string.Equals(field.GetProperty("path").GetString(), path, StringComparison.Ordinal))
            {
                return field.GetProperty("pack").GetString();
            }
        }

        return null;
    }

    private static World AWorldOf(WorldHost host) =>
        host.Build([new RegisteringModule("test:ledger-module", builder =>
            builder.AddTableStore(new NamespacedId(Store), 1, typeof(long)))]);

    private static string JsonOf(World world, string query, StatePage page)
    {
        Assert.That(StateQuery.ReasonItIsNotAQuery(query, out var parsed), Is.Null, query);
        using var output = new MemoryStream();
        WorldStateJson.Write(world, parsed, page, output);

        return Encoding.UTF8.GetString(output.ToArray());
    }
}
