// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;
using SampleBasePack;
using SampleThing = SampleBasePack.ThingDef;

namespace Economicon.Content.Tests;

/// <summary>
/// What a later pack does to the defs of every pack before it: a def with a new ID is added, one with an ID
/// an earlier pack declared replaces it whole, a patch writes only the fields it names, and a remove takes
/// the def out. Everything here goes through <see cref="DefSet.Of(ContentLookup, DefTypeRegistry)"/>, the one
/// call a game and a mod both make, with packs of no game meaning.
/// </summary>
public class DefOperationTests
{
    private const string Defs = "defs/things.json";

    [Test]
    public void Of_APatch_WritesOnlyTheFieldsItNames()
    {
        using var folder = TestFolder.Create();
        var basePack = TestPacks.PackAt(folder, "base", null, (Defs, File(Whole("sample:thing-001"))));
        var mod = TestPacks.PackAt(
            folder, "mod", "base", (Defs, File(Patch("sample:thing-001", "\"count\": 42"))));
        using var packs = PackSet.Open([basePack, mod]);

        var defs = DefSet.Of(packs.Lookup, BothSampleTypes());

        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        var thing = (SampleThing)Named(defs, "sample:thing-001").Value;
        Assert.Multiple(() =>
        {
            Assert.That(thing.Count, Is.EqualTo(42), "the patch's");
            Assert.That(thing.Label, Is.EqualTo("sample:thing-001"), "the base pack's, which the patch left alone");
            Assert.That(thing.Note, Is.EqualTo("written whole"));
        });
    }

    /// <summary>A def file holding the entries handed in, one after another.</summary>
    private static string File(params string[] entries) => $"[\n{string.Join(",\n", entries)}\n]";

    /// <summary>A def that leaves nothing out.</summary>
    private static string Whole(string id) => $$"""
          {
            "type": "sample:thing",
            "id": "{{id}}",
            "count": 7,
            "rate": 0.1,
            "enabled": true,
            "label": "{{id}}",
            "needs": "sample:thing-002",
            "steps": [1, 2, 3],
            "measure": { "weight": 2.5, "limit": 9 },
            "note": "written whole"
          }
        """;

    /// <summary>An entry that writes the fields handed in over the def it names.</summary>
    private static string Patch(string id, string fields) => $$"""
          {
            "type": "sample:thing",
            "id": "{{id}}",
            "patch": { {{fields}} }
          }
        """;

    /// <summary>A registry of both sample def types, registered the way a game or a mod registers one.</summary>
    private static DefTypeRegistry BothSampleTypes()
    {
        var registry = new DefTypeRegistry();
        BasePack.Register(registry);
        return registry;
    }

    private static BoundDef Named(DefSet defs, string id)
    {
        var found = defs.Defs.SingleOrDefault(
            def => string.Equals(def.Id.ToString(), id, StringComparison.Ordinal));
        Assert.That(found, Is.Not.Null, $"no def called '{id}' was bound");
        return found!;
    }

    private static string Faults(DefSet defs) =>
        string.Join("; ", defs.Errors.Select(fault => fault.ToString()));
}
