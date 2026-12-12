// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;
using SampleBasePack;
using SampleThing = SampleBasePack.ThingDef;

namespace Economicon.Content.Tests;

/// <summary>
/// Where every value of a resolved def came from: the pack, the file and the line it was written at,
/// whether that is the def's own file, an ancestor it inherits from, the patch that set it last or the pack
/// that replaced it whole (goal.md, "Where each value came from"). One pack set holds all of it, and every
/// assertion reads it back through <see cref="BoundDef.WhereOf"/>, the one call a tool, a print and a
/// modder's own question all go through.
/// </summary>
public class DefProvenanceTests
{
    [Test]
    public void Of_AFieldTheDefSetsItself_NamesTheDefsOwnPlace()
    {
        var defs = TheBasePackAndTheMod();

        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        Assert.That(Where(defs, "sample:leaf", "rate"), Is.EqualTo("base/defs/things.json:24"));
    }

    // Two levels up: the leaf's parent leaves the field out as well, so the value comes from the def above
    // that one and names its line.
    [Test]
    public void Of_AFieldInheritedFromAGrandparent_NamesTheGrandparentsPlace()
    {
        var defs = TheBasePackAndTheMod();

        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        Assert.Multiple(() =>
        {
            Assert.That(Where(defs, "sample:leaf", "note"), Is.EqualTo("base/defs/things.json:12"));
            Assert.That(Where(defs, "sample:leaf", "label"), Is.EqualTo("base/defs/things.json:8"));
            Assert.That(Where(defs, "sample:leaf", "count"), Is.EqualTo("base/defs/things.json:18"),
                "the nearest ancestor that sets it, which is the leaf's own parent");
        });
    }

    [Test]
    public void Of_AFieldAPatchSet_NamesThePatchsPlaceAndNotTheDefsOwn()
    {
        var defs = TheBasePackAndTheMod();

        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        Assert.Multiple(() =>
        {
            Assert.That(((SampleThing)Named(defs, "sample:patched").Value).Count, Is.EqualTo(42));
            Assert.That(Where(defs, "sample:patched", "count"), Is.EqualTo("mod/defs/mod.json:6"));
            Assert.That(Where(defs, "sample:patched", "note"), Is.EqualTo("base/defs/things.json:36"),
                "a field the patch left alone still names the pack that wrote it");
        });
    }

    // The patch reaches the def through its parent, so the value a child never wrote itself names the mod's
    // file rather than the file of the parent it inherits from.
    [Test]
    public void Of_AFieldInheritedFromAPatchedParent_NamesThePatchsPlaceAndNotTheParentsFile()
    {
        var defs = TheBasePackAndTheMod();

        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        Assert.Multiple(() =>
        {
            Assert.That(((SampleThing)Named(defs, "sample:heir").Value).Count, Is.EqualTo(42));
            Assert.That(Where(defs, "sample:heir", "count"), Is.EqualTo("mod/defs/mod.json:6"));
        });
    }

    [Test]
    public void Of_AFieldOfANestedRecordAPatchSet_NamesThePatchWhileItsSiblingKeepsTheBasePlace()
    {
        var defs = TheBasePackAndTheMod();

        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        Assert.Multiple(() =>
        {
            Assert.That(Where(defs, "sample:patched", "measure.weight"), Is.EqualTo("mod/defs/mod.json:7"));
            Assert.That(Where(defs, "sample:patched", "measure.limit"),
                Is.EqualTo("base/defs/things.json:35"));
        });
    }

    [Test]
    public void Of_AFieldOfAReplacedDef_NamesTheReplacingPacksFile()
    {
        var defs = TheBasePackAndTheMod();

        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        Assert.Multiple(() =>
        {
            Assert.That(((SampleThing)Named(defs, "sample:replaced").Value).Count, Is.EqualTo(6));
            Assert.That(Where(defs, "sample:replaced", "count"), Is.EqualTo("mod/defs/mod.json:14"));
            Assert.That(Named(defs, "sample:replaced").WhereOf("note"), Is.Null,
                "a replace brings the def whole, so a field it leaves out is gone rather than kept with "
                + "the place the replaced pack wrote it");
        });
    }

    // A fault about a field of a def a mod changed is told where that value was written, so a modder reads
    // the file he has to change rather than the file of the pack he changed it in.
    [Test]
    public void Of_AFaultInAValueAPatchWrote_NamesThePatchsPlaceAndNotTheDefsOwn()
    {
        var defs = Loaded("""
            [
              {
                "type": "sample:thing",
                "id": "sample:patched",
                "patch": { "count": "forty-two" }
              }
            ]
            """);

        Assert.That(defs.Errors, Has.Length.EqualTo(1), Faults(defs));
        var fault = defs.Errors[0];
        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.WrongFieldType));
            Assert.That(fault.Stage, Is.EqualTo(ContentStage.Binding),
                "a patch body's own fields are judged where the patch wrote them");
            Assert.That(fault.Ids[^1], Is.EqualTo("count"));
            Assert.That($"{fault.Where.Pack}/{fault.Where.Path}:{fault.Where.Line}",
                Is.EqualTo("mod/defs/mod.json:5"));
        });
    }

    private const string ModPath = "defs/mod.json";

    /// <summary>
    /// The base pack, whose lines every assertion above names: a whole def with two defs inheriting from it
    /// one below the other, a def a mod patches with a def inheriting from that one, and a def a mod
    /// replaces whole.
    /// </summary>
    private const string TheBasePack = """
        [
          {
            "type": "sample:thing",
            "id": "sample:root",
            "count": 1,
            "rate": 0.5,
            "enabled": true,
            "label": "the root",
            "needs": "sample:root",
            "steps": [1, 2, 3],
            "measure": { "weight": 0.25, "limit": 4 },
            "note": "the root's note"
          },
          {
            "type": "sample:thing",
            "id": "sample:middle",
            "parent": "sample:root",
            "count": 2
          },
          {
            "type": "sample:thing",
            "id": "sample:leaf",
            "parent": "sample:middle",
            "rate": 1.5
          },
          {
            "type": "sample:thing",
            "id": "sample:patched",
            "count": 3,
            "rate": 0.75,
            "enabled": false,
            "label": "the patched def",
            "needs": "sample:root",
            "steps": [4],
            "measure": { "weight": 1.5, "limit": 8 },
            "note": "the patched def's note"
          },
          {
            "type": "sample:thing",
            "id": "sample:heir",
            "parent": "sample:patched"
          },
          {
            "type": "sample:thing",
            "id": "sample:replaced",
            "count": 5,
            "rate": 0.25,
            "enabled": true,
            "label": "the base pack's version",
            "needs": "sample:root",
            "steps": [5],
            "measure": { "weight": 2.5, "limit": 1 },
            "note": "the base pack's note"
          }
        ]
        """;

    /// <summary>A mod that patches one def, one field of its nested record, and replaces another whole.</summary>
    private const string TheMod = """
        [
          {
            "type": "sample:thing",
            "id": "sample:patched",
            "patch": {
              "count": 42,
              "measure": { "weight": 0.5 }
            }
          },
          {
            "type": "sample:thing",
            "id": "sample:replaced",
            "replace": {
              "count": 6,
              "rate": 1.25,
              "enabled": false,
              "label": "the mod's version",
              "needs": "sample:root",
              "steps": [6],
              "measure": { "weight": 3.5, "limit": 2 }
            }
          }
        ]
        """;

    private static DefSet TheBasePackAndTheMod() => Loaded(TheMod);

    /// <summary>The base pack with the mod handed in loaded over it, as a game loads a mod over its own pack.</summary>
    private static DefSet Loaded(string mod)
    {
        using var folder = TestFolder.Create();
        var basePack = TestPacks.PackAt(folder, "base", null, ("defs/things.json", TheBasePack));
        var modPack = TestPacks.PackAt(folder, "mod", "base", (ModPath, mod));
        using var packs = PackSet.Open([basePack, modPack]);
        return DefSet.Of(packs.Lookup, BothSampleTypes());
    }

    /// <summary>Where one field of one resolved def got its value, as a modder would read it.</summary>
    private static string Where(DefSet defs, string id, string fieldPath)
    {
        var where = Named(defs, id).WhereOf(fieldPath);
        Assert.That(where, Is.Not.Null, $"'{id}' has no field '{fieldPath}'");
        return $"{where!.Value.Pack}/{where.Value.Path}:{where.Value.Line}";
    }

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
