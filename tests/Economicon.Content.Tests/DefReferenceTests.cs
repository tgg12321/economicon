// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// The stage that checks every reference a bound def holds against the defs the load really has: at the top
/// level of a def, inside a list, inside a nested record and inside a nested record of a list. It runs once
/// over the whole load, so a reference resolves to a def of any pack whichever of the two loads first
/// (work/m3-defs-database/questions.md, A7), and a reference naming no loaded def is a fault with the pack,
/// the file and the line of the reference itself (design section 7).
/// </summary>
public class DefReferenceTests
{
    private const string OneFile = "defs/one.json";
    private const string AnotherFile = "defs/two.json";

    private const string Missing = "base:nobody";

    /// <summary>A def of the base pack that a later pack removes, which another def refers to.</summary>
    private const string Gone = "base:thing-b";

    private static readonly RuleValueCatalogue NoValues = new([]);

    private static readonly string[] TheReferringDefAndWhatItNames =
        ["sample:thing", "base:thing-a", "needs", Missing];

    private static readonly string[] BothPacksInLoadOrder = ["base", "amod"];

    private static readonly string[] TheReferringDefAndTheDefThatIsGone =
        ["sample:thing", "base:thing-a", "needs", Gone];

    [Test]
    public void Load_ADefWhoseReferenceNamesNoLoadedDef_ReportsItOnceAtTheLineOfTheReference()
    {
        using var folder = TestFolder.Create();
        using var packs = OnePackOf(folder, ADef("base:thing-a", Missing));

        var load = ContentLoad.Of(packs, Things.Registered(), NoValues);

        var only = load.Errors.Single();
        Assert.Multiple(() =>
        {
            Assert.That(ContentError.NameOf(only.Kind), Is.EqualTo("missing-reference"));
            Assert.That(ContentError.NameOf(only.Stage), Is.EqualTo("references"));
            Assert.That(only.Where.Pack, Is.EqualTo("base"));
            Assert.That(only.Where.Path, Is.EqualTo(OneFile));
            Assert.That(only.Where.Line, Is.EqualTo(9), "the line the reference itself is written on");
            Assert.That(only.Ids, Is.EqualTo(TheReferringDefAndWhatItNames));
            Assert.That(only.Also, Is.Null, "a broken reference has one place to look at");
            Assert.That(only.Message, Does.Contain(Missing));
        });
    }

    [Test]
    public void Load_ADefWhoseReferenceNamesNoLoadedDef_IsNoDatabaseAtAll()
    {
        using var folder = TestFolder.Create();
        using var packs = OnePackOf(folder, ADef("base:thing-a", Missing));

        var load = ContentLoad.Of(packs, Things.Registered(), NoValues);

        Assert.Multiple(() =>
        {
            Assert.That(load.Ok, Is.False);
            Assert.That(load.Database, Is.Null, "nothing loads from content a stage refused");
            Assert.That(load.Defs, Is.Empty);
        });
    }

    [Test]
    public void Load_EveryReferenceNamingALoadedDef_LoadsWithNoFaultAndBuildsTheDatabase()
    {
        using var folder = TestFolder.Create();
        using var packs = OnePackOf(folder, ADef("base:thing-a", "base:thing-a"));

        var load = ContentLoad.Of(packs, Things.Registered(), NoValues);

        Assert.Multiple(() =>
        {
            Assert.That(load.Errors, Is.Empty, Reported(load));
            Assert.That(load.Database, Is.Not.Null);
        });
    }

    // Every position a reference can be written in, each on the line of its own value: the stage walks a def
    // as deep as the binder bound it, so a reference inside a record of a list is checked like a top-level
    // one (goal.md, "Broken references").
    [TestCase("at the top level", "needs", 9)]
    [TestCase("inside a list", "uses[1]", 13)]
    [TestCase("inside a nested record", "source.from", 14)]
    [TestCase("inside a nested record of a list", "sources[0].from", 16)]
    public void Load_AReferenceNamingNoLoadedDef_IsReportedWhereverInTheDefItIsWritten(
        string position, string path, int line)
    {
        using var folder = TestFolder.Create();
        using var packs = OnePackOf(folder, ADefReferringFrom(position));

        var only = ContentLoad.Of(packs, Things.Registered(), NoValues).Errors.Single();

        Assert.Multiple(() =>
        {
            Assert.That(ContentError.NameOf(only.Kind), Is.EqualTo("missing-reference"));
            Assert.That(only.Ids, Is.EqualTo(new[] { "sample:thing", "base:thing-a", path, Missing }));
            Assert.That(only.Where.Line, Is.EqualTo(line));
        });
    }

    // One check over every def of every pack, so which pack loads first cannot decide whether a reference
    // resolves: the epic's Mods proof has a base def refer to a mod's (A7).
    [Test]
    public void Load_ADefReferringToADefOfAPackThatLoadsAfterIt_Resolves()
    {
        using var folder = TestFolder.Create();
        using var packs = TwoPacks(
            folder, ADef("base:thing-a", "amod:thing-m"), ADef("amod:thing-m", "base:thing-a"));

        var load = ContentLoad.Of(packs, Things.Registered(), NoValues);

        Assert.Multiple(() =>
        {
            Assert.That(load.Errors, Is.Empty, Reported(load));
            Assert.That(load.Database!.Count, Is.EqualTo(2));
        });
    }

    // A reference is checked once binding found nothing, so a def that did not bind is never also reported as
    // a reference nobody can resolve (design section 7).
    [Test]
    public void Load_ABindingFaultAndABrokenReference_ReportsOnlyTheBindingFault()
    {
        using var folder = TestFolder.Create();
        using var packs = TwoPacks(
            folder,
            ADef("base:thing-a", Missing),
            ADef("amod:thing-m", "base:thing-a").Replace("\"count\": 1", "\"count\": 1.5", StringComparison.Ordinal));

        var load = ContentLoad.Of(packs, Things.Registered(), NoValues);

        var only = load.Errors.Single();
        Assert.Multiple(() =>
        {
            Assert.That(ContentError.NameOf(only.Stage), Is.EqualTo("binding"));
            Assert.That(ContentError.NameOf(only.Kind), Is.EqualTo("malformed-number"));
        });
    }

    // The order every stage reports in: pack by pack in load order, then file by file, then def by def, and
    // one def's own faults by the line each is written on.
    [Test]
    public void Load_BrokenReferencesInSeveralFilesOfTwoPacks_ReportsThemAllInOneRunInLoadOrder()
    {
        using var folder = TestFolder.Create();
        var basePack = PackAt(folder, "base", null,
            (OneFile, $"[\n{ADef("base:thing-a", Missing)}\n]"),
            (AnotherFile, $"[\n{ADef("base:thing-b", Missing)}\n]"));
        var mod = PackAt(folder, "amod", "base", (OneFile, $"[\n{ADef("amod:thing-m", Missing)}\n]"));
        using var packs = PackSet.Open([mod, basePack]);

        var faults = ContentLoad.Of(packs, Things.Registered(), NoValues).Errors;

        Assert.Multiple(() =>
        {
            Assert.That(faults, Has.Length.EqualTo(3));
            Assert.That(faults.Select(fault => fault.Where.Pack).Distinct(StringComparer.Ordinal), Is.EqualTo(BothPacksInLoadOrder));
            Assert.That(faults[0].Where.Path, Is.EqualTo(OneFile));
            Assert.That(faults[1].Where.Path, Is.EqualTo(AnotherFile));
            Assert.That(faults[2].Where.Pack, Is.EqualTo("amod"));
        });
    }

    // One def with a broken reference in two places, reported by the line each is written on and not in the
    // order its def type happens to declare its fields in - as a def's bound fields and its rules are. A
    // file may write its fields in any order, so the two cases are the same def written both ways round.
    [TestCase(false, "needs", "source.from", 9, 12)]
    [TestCase(true, "source.from", "needs", 5, 9)]
    public void Load_ADefWithTwoBrokenReferences_ReportsBothByTheLineEachIsWrittenOn(
        bool nestedFirst, string first, string second, int firstLine, int secondLine)
    {
        using var folder = TestFolder.Create();
        using var packs = OnePackOf(folder, ADefBrokenTwice(nestedFirst));

        var faults = ContentLoad.Of(packs, Things.Registered(), NoValues).Errors;

        Assert.Multiple(() =>
        {
            Assert.That(faults.Select(fault => fault.Ids[2]), Is.EqualTo(new[] { first, second }));
            Assert.That(faults.Select(fault => fault.Where.Line), Is.EqualTo(new[] { firstLine, secondLine }));
        });
    }

    // A def a pack took away is a different story from one nobody ever wrote: a modder who removed a def
    // another def refers to is told which pack his remove was in and where (goal.md, "Broken references").
    [Test]
    public void Load_AReferenceToADefALaterPackRemoved_NamesThatPackAndTheLineOfItsRemove()
    {
        using var folder = TestFolder.Create();
        using var packs = TwoPacks(
            folder, Both(ADef("base:thing-a", Gone), ADef(Gone, Gone)), ARemoveOf(Gone));

        var load = ContentLoad.Of(packs, Things.Registered(), NoValues);

        var only = load.Errors.Single();
        Assert.Multiple(() =>
        {
            Assert.That(ContentError.NameOf(only.Kind), Is.EqualTo("missing-reference"));
            Assert.That(ContentError.NameOf(only.Stage), Is.EqualTo("references"));
            Assert.That(only.Where.Pack, Is.EqualTo("base"));
            Assert.That(only.Where.Line, Is.EqualTo(9), "the line the reference itself is written on");
            Assert.That(only.Ids, Is.EqualTo(TheReferringDefAndTheDefThatIsGone));
            Assert.That(only.Message, Does.Contain("amod"), "the pack that removed it");
            Assert.That(only.Also?.Pack, Is.EqualTo("amod"));
            Assert.That(only.Also?.Line, Is.EqualTo(2), "the line of the remove");
        });
    }

    // Removing a def nothing refers to is what a mod does to cut content out, so it is no fault at all: the
    // stage reports the references that are left broken and not every remove the pack set holds.
    [Test]
    public void Load_APackRemovingADefNoLoadedDefRefersTo_LoadsWithNoFault()
    {
        using var folder = TestFolder.Create();
        using var packs = TwoPacks(
            folder, Both(ADef("base:thing-a", "base:thing-a"), ADef(Gone, Gone)), ARemoveOf(Gone));

        var load = ContentLoad.Of(packs, Things.Registered(), NoValues);

        Assert.Multiple(() =>
        {
            Assert.That(load.Errors, Is.Empty, Reported(load));
            Assert.That(load.Database!.Count, Is.EqualTo(1));
        });
    }

    // A def whose ID a later pack declares again is replaced by that pack's (A8), and a reference to that ID
    // resolves to the one def it now names rather than being reported as a name nobody declared.
    [Test]
    public void Load_AReferenceToADefIdTwoPacksDeclare_Resolves()
    {
        using var folder = TestFolder.Create();
        using var packs = TwoPacks(
            folder, ADef("base:thing-a", "base:thing-a"), ADef("base:thing-a", "base:thing-a"));

        var load = ContentLoad.Of(packs, Things.Registered(), NoValues);

        Assert.Multiple(() =>
        {
            Assert.That(load.Errors, Is.Empty, Reported(load));
            Assert.That(load.Database!.Count, Is.EqualTo(1));
        });
    }

    // How many references a load resolved, which is what the content-load scenario reports a pass did
    // (work/m3-defs-database/plan.json, T5): every reference of every def, wherever in the def it is written,
    // and not the fields that hold them.
    [Test]
    public void Load_EveryReferenceNamingALoadedDef_CountsEveryReferenceItResolved()
    {
        using var folder = TestFolder.Create();
        using var packs = OnePackOf(folder, ADefReferringFrom("nothing is broken"));

        var load = ContentLoad.Of(packs, Things.Registered(), NoValues);

        Assert.Multiple(() =>
        {
            Assert.That(load.Errors, Is.Empty, Reported(load));
            Assert.That(
                load.ReferencesResolved,
                Is.EqualTo(5),
                "needs, both items of uses, source.from and sources[0].from");
        });
    }

    // A load that found a fault resolved nothing a caller may count on: it has no database and no defs
    // either, so the count says none rather than however many the stage reached before the fault.
    [Test]
    public void Load_ADefWhoseReferenceNamesNoLoadedDef_CountsNoReferenceResolved()
    {
        using var folder = TestFolder.Create();
        using var packs = OnePackOf(folder, ADef("base:thing-a", Missing));

        var load = ContentLoad.Of(packs, Things.Registered(), NoValues);

        Assert.That(load.ReferencesResolved, Is.Zero);
    }

    // The stages a caller attaches run after the references are checked, so a stage across defs never has to
    // ask whether the references it reads resolve.
    [Test]
    public void Load_ABrokenReference_RunsNoStageTheCallerAttached()
    {
        using var folder = TestFolder.Create();
        using var packs = OnePackOf(folder, ADef("base:thing-a", Missing));
        var ran = false;

        var load = ContentLoad.Of(packs, Things.Registered(), NoValues, (_, _) => ran = true);

        Assert.Multiple(() =>
        {
            Assert.That(ran, Is.False);
            Assert.That(ContentError.NameOf(load.Errors.Single().Stage), Is.EqualTo("references"));
        });
    }

    private static string Reported(ContentLoad load) =>
        string.Join("; ", load.Errors.Select(fault => fault.ToString()));

    private static PackSet OnePackOf(TestFolder folder, string def) =>
        PackSet.Open([PackAt(folder, "base", null, (OneFile, $"[\n{def}\n]"))]);

    /// <summary>A base pack and a mod that loads after it, one def in each.</summary>
    private static PackSet TwoPacks(TestFolder folder, string inTheBasePack, string inTheMod)
    {
        var basePack = PackAt(folder, "base", null, (OneFile, $"[\n{inTheBasePack}\n]"));
        var mod = PackAt(folder, "amod", "base", (OneFile, $"[\n{inTheMod}\n]"));
        return PackSet.Open([mod, basePack]);
    }

    private static string PackAt(
        TestFolder folder, string name, string? dependency, params (string Path, string Text)[] files)
    {
        folder.Write($"{name}/{PackManifest.FileName}", Manifest(name, dependency));
        foreach (var file in files)
        {
            folder.Write($"{name}/{file.Path}", file.Text);
        }

        return folder.PathOf(name);
    }

    private static string Manifest(string name, string? dependency) => $$"""
        {
          "id": "{{name}}",
          "version": "1.0.0",
          "gameVersions": "(,)",
          "dependencies": [{{(dependency is null ? string.Empty : $"\"{dependency}\"")}}]
        }
        """;

    /// <summary>
    /// One def whose every reference names a loaded def except the one in <paramref name="broken"/>, which
    /// names nothing. Every position is written on a line of its own, so the line a fault is reported at says
    /// which reference it is about.
    /// </summary>
    private static string ADefReferringFrom(string broken)
    {
        const string sound = "base:thing-a";
        return $$"""
            {
              "type": "sample:thing",
              "id": "base:thing-a",
              "count": 1,
              "rate": 0.5,
              "enabled": true,
              "label": "base:thing-a",
              "needs": "{{Named("at the top level", broken, sound)}}",
              "steps": [1, 2],
              "part": { "weight": 0.25, "limit": 4 },
              "uses": [
                "{{sound}}", "{{Named("inside a list", broken, sound)}}"],
              "source": { "from": "{{Named("inside a nested record", broken, sound)}}" },
              "sources": [
                { "from": "{{Named("inside a nested record of a list", broken, sound)}}" }]
            }
            """;
    }

    private static string Named(string here, string broken, string sound) =>
        string.Equals(here, broken, StringComparison.Ordinal) ? Missing : sound;

    /// <summary>
    /// One def whose top-level reference and whose reference inside a nested record both name nothing, with
    /// the nested one written either after the top-level one or before it.
    /// </summary>
    private static string ADefBrokenTwice(bool nestedFirst)
    {
        var nested = $"  \"source\": {{ \"from\": \"{Missing}\" }}";
        return $$"""
            {
              "type": "sample:thing",
              "id": "base:thing-a",
            {{(nestedFirst ? nested + "," : "  \"count\": 1,")}}
              "rate": 0.5,
              "enabled": true,
              "label": "base:thing-a",
              "needs": "{{Missing}}",
              "steps": [1, 2],
              "part": { "weight": 0.25, "limit": 4 },
            {{(nestedFirst ? "  \"count\": 1" : nested)}}
            }
            """;
    }

    /// <summary>Two entries of one def file, the second written under the first.</summary>
    private static string Both(string first, string second) => $"{first},\n{second}";

    /// <summary>A pack's remove of a def an earlier pack declared, written on one line.</summary>
    private static string ARemoveOf(string id) =>
        $"{{ \"type\": \"sample:thing\", \"id\": \"{id}\", \"remove\": {{ }} }}";

    /// <summary>One def of the test def type, with one reference at the top level and no other.</summary>
    private static string ADef(string id, string needs) => $$"""
        {
          "type": "sample:thing",
          "id": "{{id}}",
          "count": 1,
          "rate": 0.5,
          "enabled": true,
          "label": "{{id}}",
          "needs": "{{needs}}",
          "steps": [1, 2],
          "part": { "weight": 0.25, "limit": 4 }
        }
        """;
}
