// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// Reading a loaded def's fields out of the database itself, which is what a state query over a running
/// world answers from: the world holds the database and no bound def, so the fields come from the record
/// under the slot, with every reference named by the <c>pack:name</c> of the def it points at
/// (work/m3-world-content/goal.md, "Defs and the ID table through state queries").
/// </summary>
public class DefDatabaseFieldsTests
{
    private const string OneFile = "defs/one.json";

    private static readonly (string Path, string Kind, string Value)[] EveryFieldOfTheFirstDef =
    [
        ("count", "whole", "1"),
        ("rate", "step", "0.5000000000"),
        ("enabled", "truth", "true"),
        ("label", "text", "base:thing-b"),
        ("needs", "reference", "base:thing-c"),
        ("steps", "list", "2"),
        ("steps[0]", "whole", "1"),
        ("steps[1]", "whole", "2"),
        ("part", "record", ""),
        ("part.weight", "step", "0.2500000000"),
        ("part.limit", "whole", "4"),
    ];

    private static readonly string[] EverySlotsName = ["base:thing-b", "base:thing-c"];

    [Test]
    public void FieldsOf_ADefOfTheDatabase_GivesEveryFieldItsPathKindAndValue()
    {
        using var folder = TestFolder.Create();
        var database = Loaded(folder);

        var fields = database.FieldsOf(SlotOf(database, "base:thing-b"));

        Assert.That(
            fields.Select(field => (field.Path, field.Kind, field.Value)).ToArray(),
            Is.EqualTo(EveryFieldOfTheFirstDef));
    }

    // A dense ID means nothing outside the run that assigned it (.claude/rules/moddability.md), so a
    // reference is read out as the pack:name of the def it points at and never as the slot it holds.
    [Test]
    public void FieldsOf_AReferenceField_NamesItsTargetByPackNameAndCarriesItsSlot()
    {
        using var folder = TestFolder.Create();
        var database = Loaded(folder);

        var reference = database.FieldsOf(SlotOf(database, "base:thing-b"))
            .Single(field => string.Equals(field.Path, "needs", StringComparison.Ordinal));

        Assert.Multiple(() =>
        {
            Assert.That(reference.Value, Is.EqualTo("base:thing-c"));
            Assert.That(reference.Reference.DenseId, Is.EqualTo(SlotOf(database, "base:thing-c")));
        });
    }

    [Test]
    public void FieldsOf_ASlotNoDefHas_ThrowsNamingTheSlot()
    {
        using var folder = TestFolder.Create();
        var database = Loaded(folder);

        Assert.That(() => database.FieldsOf(database.Count),
            Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void IdAt_EverySlot_IsThePackNameOfTheDefThere()
    {
        using var folder = TestFolder.Create();
        var database = Loaded(folder);

        var names = Enumerable.Range(0, database.Count).Select(slot => database.IdAt(slot).ToString());

        Assert.That(names.ToArray(), Is.EqualTo(EverySlotsName));
    }

    [Test]
    public void FieldsOf_ADefOfTheDatabase_ReadsEveryValueTheSameWayWhateverTheCultureIs()
    {
        using var folder = TestFolder.Create();
        var database = Loaded(folder);
        var invariant = database.FieldsOf(SlotOf(database, "base:thing-b"));

        using var culture = new WhileTheCultureIs(WhileTheCultureIs.WhereNumbersReadDifferently());

        Assert.That(database.FieldsOf(SlotOf(database, "base:thing-b")), Is.EqualTo(invariant));
    }

    private static int SlotOf(DefDatabase database, string id)
    {
        Assert.That(database.TryGetSlot(new NamespacedId(id), out var slot), Is.True, id);
        return slot;
    }

    private static DefDatabase Loaded(TestFolder folder)
    {
        folder.Write($"base/{PackManifest.FileName}", """
            {
              "id": "base",
              "version": "1.0.0",
              "gameVersions": "(,)",
              "dependencies": []
            }
            """);
        folder.Write($"base/{OneFile}",
            $"[{ADef("base:thing-b", "1", "base:thing-c")},{ADef("base:thing-c", "2", "base:thing-b")}]");
        using var packs = PackSet.Open([folder.PathOf("base")]);
        return ContentLoad.Of(packs, Things.Registered(), new RuleValueCatalogue([])).Database!;
    }

    private static string ADef(string id, string count, string needs) => $$"""
        {
          "type": "sample:thing",
          "id": "{{id}}",
          "count": {{count}},
          "rate": 0.5,
          "enabled": true,
          "label": "{{id}}",
          "needs": "{{needs}}",
          "steps": [1, 2],
          "part": { "weight": 0.25, "limit": 4 }
        }
        """;
}
