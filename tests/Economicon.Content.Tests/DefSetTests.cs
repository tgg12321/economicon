// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// The defs of a whole pack set, read and bound: every def file of every pack in load order, each def bound
/// to the record type registered for the type it names, and every fault named with the pack, file and line
/// it is at. A mod's pack goes through this exactly as the base pack does.
/// </summary>
public class DefSetTests
{
    private const string Defs = "defs/things.json";

    private static readonly string[] BothDefs = ["sample:thing-001", "sample:thing-002"];

    private static readonly string[] BaseThenTheMod = ["base", "mod"];

    private static readonly string[] OnlyTheSecondThing = ["sample:thing-002"];

    private static readonly string[] OnlyTheFirstThing = ["sample:thing-001"];

    private static readonly ContentErrorKind[] OnlyFileTooLarge = [ContentErrorKind.FileTooLarge];

    [Test]
    public void Of_APackOfDefs_BindsEachOneUnderTheTypeAndIdItNames()
    {
        using var folder = TestFolder.Create();
        using var packs = Opened(folder, "base", (Defs, $"[\n{OneDef("sample:thing-001")},\n{OneDef("sample:thing-002")}\n]"));

        var defs = DefSet.Of(packs.Lookup, Things.Registered());

        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        Assert.Multiple(() =>
        {
            Assert.That(defs.Ok, Is.True);
            Assert.That(defs.Defs.Select(def => def.Id.ToString()), Is.EqualTo(BothDefs));
            Assert.That(defs.Defs[0].TypeId, Is.EqualTo(Things.Type));
            Assert.That(defs.Defs[0].Where.Pack, Is.EqualTo("base"));
            Assert.That(defs.Defs[0].Where.Path, Is.EqualTo(Defs));
            Assert.That(((ThingDef)defs.Defs[1].Value).Label, Is.EqualTo("sample:thing-002"));
        });
    }

    [Test]
    public void Of_WithADefFilesBytesHandedIn_BindsWhatWasHandedInAndNeverReadsThePack()
    {
        using var folder = TestFolder.Create();
        using var packs = Opened(folder, "base", (Defs, "whatever is on disk is not what is bound"));
        var handedIn = new PackFileResult(Encoding.UTF8.GetBytes($"[{OneDef("sample:thing-001")}]"), null);

        var defs = DefSet.Of(packs.Lookup, Things.Registered(), _ => handedIn);

        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        Assert.That(defs.Defs.Select(def => def.Id.ToString()), Is.EqualTo(OnlyTheFirstThing));
    }

    [Test]
    public void Of_WithAReadFaultHandedInForADefFile_ReportsItAgainstThatFileAtTheBindingStage()
    {
        using var folder = TestFolder.Create();
        using var packs = Opened(folder, "base", (Defs, $"[{OneDef("sample:thing-001")}]"));
        var refused = ContentPack.Fault("base", Defs, ContentErrorKind.FileTooLarge, "too many bytes arrived");

        var defs = DefSet.Of(packs.Lookup, Things.Registered(), _ => new PackFileResult(default, refused));

        Assert.That(defs.Defs, Is.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(defs.Errors.Select(fault => fault.Kind), Is.EqualTo(OnlyFileTooLarge));
            Assert.That(defs.Errors[0].Stage, Is.EqualTo(ContentStage.Binding));
            Assert.That(defs.Errors[0].Where.Path, Is.EqualTo(Defs));
        });
    }

    [Test]
    public void Of_ADefFileWithCommentsAndATrailingComma_ReadsTheDefsInIt()
    {
        using var folder = TestFolder.Create();
        using var packs = Opened(folder, "base", (Defs, $$"""
            // Modders edit these files by hand (design section 7).
            [
              /* one thing */
              {{OneDef("sample:thing-001")}},
            ]
            """));

        var defs = DefSet.Of(packs.Lookup, Things.Registered());

        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        Assert.That(defs.Defs, Has.Length.EqualTo(1));
    }

    [Test]
    public void Of_TwoPacks_BindsTheDefsOfBothPackByPackInLoadOrder()
    {
        using var folder = TestFolder.Create();
        var basePack = PackAt(folder, "base", null, (Defs, $"[{OneDef("sample:thing-001")}]"));
        var mod = PackAt(folder, "mod", "base", (Defs, $"[{OneDef("mod:thing-001")}]"));
        using var packs = PackSet.Open([mod, basePack]);

        var defs = DefSet.Of(packs.Lookup, Things.Registered());

        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        Assert.That(defs.Defs.Select(def => def.Where.Pack), Is.EqualTo(BaseThenTheMod),
            "a def in a later pack overrides by ID, so both files are read, in load order");
    }

    [Test]
    public void Of_AFileThatIsNotUnderTheDefsFolder_IsNotReadAsDefs()
    {
        using var folder = TestFolder.Create();
        using var packs = Opened(folder, "base", ("text/words.json", "{ \"not\": \"a def file\" }"));

        var defs = DefSet.Of(packs.Lookup, Things.Registered());

        Assert.Multiple(() =>
        {
            Assert.That(defs.Errors, Is.Empty, Faults(defs));
            Assert.That(defs.Defs, Is.Empty);
        });
    }

    [Test]
    public void Of_AFileWithASyntaxError_ReportsOnlyThatAndStillReadsThePacksOtherFiles()
    {
        using var folder = TestFolder.Create();
        using var packs = Opened(
            folder,
            "base",
            ("defs/broken.json", $"[{OneDef("sample:thing-001")}"),
            (Defs, $"[{OneDef("sample:thing-002")}]"));

        var defs = DefSet.Of(packs.Lookup, Things.Registered());

        Assert.Multiple(() =>
        {
            Assert.That(defs.Errors.Select(fault => (fault.Kind, fault.Where.Path)),
                Is.EqualTo(new[] { (ContentErrorKind.UnclosedArray, "defs/broken.json") }));
            Assert.That(defs.Defs.Select(def => def.Id.ToString()), Is.EqualTo(OnlyTheSecondThing));
        });
    }

    [Test]
    public void Of_ADefNamingATypeNobodyRegistered_SaysSoAtTheLineThatTypeIsNamedOn()
    {
        using var folder = TestFolder.Create();
        using var packs = Opened(folder, "base", (Defs, $"[\n{OneDef("sample:thing-001").Replace("sample:thing\"", "sample:other\"", StringComparison.Ordinal)}\n]"));

        var defs = DefSet.Of(packs.Lookup, Things.Registered());

        Assert.Multiple(() =>
        {
            Assert.That(defs.Errors.Select(fault => (fault.Kind, fault.Where.Line)),
                Is.EqualTo(new[] { (ContentErrorKind.UnknownDefType, 3) }));
            Assert.That(defs.Errors[0].Message, Does.Contain("sample:other"));
            Assert.That(defs.Errors[0].Stage, Is.EqualTo(ContentStage.Binding));
        });
    }

    [Test]
    public void Of_ADefWithoutATypeField_SaysSoAtTheLineTheDefStartsOn()
    {
        using var folder = TestFolder.Create();
        using var packs = Opened(folder, "base", (Defs, $"[\n{OneDef("sample:thing-001").Replace("\"type\"", "\"kind\"", StringComparison.Ordinal)}\n]"));

        var defs = DefSet.Of(packs.Lookup, Things.Registered());

        Assert.That(defs.Errors.Select(fault => (fault.Kind, fault.Where.Line, fault.Ids[^1])),
            Is.EqualTo(new[] { (ContentErrorKind.MissingField, 2, "type") }));
    }

    [Test]
    public void Of_ADefWhoseIdIsNotAnId_SaysSoAtTheLineItIsWrittenOn()
    {
        using var folder = TestFolder.Create();
        using var packs = Opened(folder, "base", (Defs, $"[{OneDef("Sample:Thing")}]"));

        var defs = DefSet.Of(packs.Lookup, Things.Registered());

        Assert.Multiple(() =>
        {
            Assert.That(defs.Errors.Select(fault => (fault.Kind, fault.Ids[^1])),
                Is.EqualTo(new[] { (ContentErrorKind.WrongFieldType, "id") }));
            Assert.That(defs.Errors[0].Where.Line, Is.EqualTo(3));
        });
    }

    [Test]
    public void Of_ADefFileThatIsNotAListOfDefs_SaysSo()
    {
        using var folder = TestFolder.Create();
        using var packs = Opened(folder, "base", (Defs, OneDef("sample:thing-001")));

        var defs = DefSet.Of(packs.Lookup, Things.Registered());

        Assert.Multiple(() =>
        {
            Assert.That(defs.Errors.Select(fault => fault.Kind),
                Is.EqualTo(new[] { ContentErrorKind.WrongFieldType }));
            Assert.That(defs.Errors[0].Message, Does.Contain("list of defs"));
        });
    }

    [Test]
    public void Of_ADefWithAFaultyField_ReportsItAndStillBindsTheRestOfTheFile()
    {
        using var folder = TestFolder.Create();
        using var packs = Opened(folder, "base", (Defs, $"[\n{OneDef("sample:thing-001").Replace("\"count\": 7", "\"count\": 1.5", StringComparison.Ordinal)},\n{OneDef("sample:thing-002")}\n]"));

        var defs = DefSet.Of(packs.Lookup, Things.Registered());

        Assert.Multiple(() =>
        {
            Assert.That(defs.Errors.Select(fault => (fault.Kind, fault.Ids[1])),
                Is.EqualTo(new[] { (ContentErrorKind.MalformedNumber, "sample:thing-001") }));
            Assert.That(defs.Defs.Select(def => def.Id.ToString()), Is.EqualTo(OnlyTheSecondThing));
        });
    }

    // One fixed order for a def's faults, whatever order the walk found them in: the line each one is at, and
    // then the field path, so a def that left a field out is reported at its own first line rather than last.
    [Test]
    public void Of_ADefWithSeveralFaults_ReportsThemByTheLineAndThenByTheFieldPath()
    {
        using var folder = TestFolder.Create();
        using var packs = Opened(folder, "base", (Defs, """
            [
              {
                "type": "sample:thing",
                "id": "sample:thing-001",
                "count": 7,
                "enabled": true,
                "needs": "sample:thing-002",
                "steps": "no", "rate": "no",
                "part": { "weight": 2.5, "limit": 9 }
              }
            ]
            """));

        var defs = DefSet.Of(packs.Lookup, Things.Registered());

        Assert.That(defs.Errors.Select(fault => (fault.Where.Line, fault.Ids[^1])), Is.EqualTo(new[]
        {
            (2, "label"),
            (8, "rate"),
            (8, "steps"),
        }));
    }

    // A boundary fault, not one of the stage-(b) kinds: a def whose ID another def of the same pack already
    // took, named at both the lines a modder has to look at (questions.md, A6).
    [Test]
    public void Of_ADefIdWrittenTwiceInOnePack_SaysSoAndNamesBothLines()
    {
        using var folder = TestFolder.Create();
        using var packs = Opened(
            folder, "base", (Defs, $"[\n{OneDef("sample:thing-001")},\n{OneDef("sample:thing-001")}\n]"));

        var defs = DefSet.Of(packs.Lookup, Things.Registered());

        Assert.Multiple(() =>
        {
            Assert.That(defs.Errors.Select(fault => (fault.Kind, fault.Where.Line)),
                Is.EqualTo(new[] { (ContentErrorKind.DefIdTwiceInPack, 13) }));
            Assert.That(defs.Errors[0].Also?.Line, Is.EqualTo(2), "the line the first one starts on");
            Assert.That(defs.Errors[0].Message, Does.Contain("sample:thing-001"));
            Assert.That(defs.Errors[0].Stage, Is.EqualTo(ContentStage.Binding));
            Assert.That(defs.Defs, Has.Length.EqualTo(1),
                "the repeat is not bound, and the faulted set loads nothing at all");
        });
    }

    [Test]
    public void Of_OneIdOnTwoDefsOfDifferentTypes_IsStillOneNameUsedTwice()
    {
        using var folder = TestFolder.Create();
        using var packs = Opened(folder, "base", (Defs, """
            [
              {
                "type": "sample:thing", "id": "sample:one",
                "count": 1, "rate": 0.5, "enabled": true, "label": "one",
                "needs": "sample:thing-002", "steps": [1], "measure": { "weight": 0.25, "limit": 4 }
              },
              {
                "type": "sample:group", "id": "sample:one",
                "members": [], "measures": [], "labels": [], "flags": [], "rates": []
              }
            ]
            """));
        var bothTypes = new DefTypeRegistry();
        SampleBasePack.BasePack.Register(bothTypes);

        var defs = DefSet.Of(packs.Lookup, bothTypes);

        Assert.That(defs.Errors.Select(fault => fault.Kind),
            Is.EqualTo(new[] { ContentErrorKind.DefIdTwiceInPack }),
            "one name means one thing in a pack, whatever kind of thing it is: that is what lets everything "
                + "else refer to a def by its ID alone");
    }

    [Test]
    public void Of_TheSameDefIdInTwoPacks_IsNoFaultAtAll()
    {
        using var folder = TestFolder.Create();
        var basePack = PackAt(folder, "base", null, (Defs, $"[{OneDef("sample:thing-001")}]"));
        var mod = PackAt(folder, "mod", "base", (Defs, $"[{OneDef("sample:thing-001")}]"));
        using var packs = PackSet.Open([mod, basePack]);

        var defs = DefSet.Of(packs.Lookup, Things.Registered());

        Assert.Multiple(() =>
        {
            Assert.That(defs.Errors, Is.Empty, Faults(defs));
            Assert.That(defs.Defs, Has.Length.EqualTo(2),
                "a def of a later pack overrides one of the same name, which is the next child's work");
        });
    }

    [Test]
    public void Of_AFieldWrittenTwiceInOneDef_SaysSoAndNamesBothLines()
    {
        using var folder = TestFolder.Create();
        var twice = OneDef("sample:thing-001")
            .Replace("\"enabled\": true,", "\"enabled\": true,\n    \"count\": 9,", StringComparison.Ordinal);
        using var packs = Opened(folder, "base", (Defs, $"[\n{twice}\n]"));

        var defs = DefSet.Of(packs.Lookup, Things.Registered());

        Assert.Multiple(() =>
        {
            Assert.That(defs.Errors.Select(fault => (fault.Kind, fault.Where.Line)),
                Is.EqualTo(new[] { (ContentErrorKind.RepeatedKey, 8) }));
            Assert.That(defs.Errors[0].Also?.Line, Is.EqualTo(5), "the line it was first written on");
            Assert.That(defs.Errors[0].Stage, Is.EqualTo(ContentStage.Binding));
        });
    }

    [Test]
    public void Of_ADefFileNestedDeeperThanTheReaderAccepts_SaysSoNamingTheLimit()
    {
        using var folder = TestFolder.Create();
        var depth = ContentReader.MaxDepth + 2;
        using var packs = Opened(
            folder, "base", (Defs, new string('[', depth) + new string(']', depth)));

        var defs = DefSet.Of(packs.Lookup, Things.Registered());

        Assert.Multiple(() =>
        {
            Assert.That(defs.Errors.Select(fault => fault.Kind),
                Is.EqualTo(new[] { ContentErrorKind.NestingTooDeep }));
            Assert.That(defs.Errors[0].Message, Does.Contain(TheLimit(ContentReader.MaxDepth)));
            Assert.That(defs.Errors[0].Stage, Is.EqualTo(ContentStage.Binding));
        });
    }

    private static string OneDef(string id) => $$"""
          {
            "type": "sample:thing",
            "id": "{{id}}",
            "count": 7,
            "rate": 0.1,
            "enabled": true,
            "label": "{{id}}",
            "needs": "sample:thing-002",
            "steps": [1, 2, 3],
            "part": { "weight": 2.5, "limit": 9 }
          }
        """;

    private static PackSet Opened(TestFolder folder, string name, params (string Path, string Text)[] files) =>
        PackSet.Open([PackAt(folder, name, null, files)]);

    private static string PackAt(
        TestFolder folder, string name, string? dependency, params (string Path, string Text)[] files)
    {
        folder.Write($"{name}/{PackManifest.FileName}", $$"""
            {
              "id": "{{name}}",
              "version": "1.0.0",
              "gameVersions": "(,)",
              "dependencies": [{{(dependency is null ? string.Empty : $"\"{dependency}\"")}}]
            }
            """);
        foreach (var file in files)
        {
            folder.Write($"{name}/{file.Path}", file.Text);
        }

        return folder.PathOf(name);
    }

    /// <summary>A limit as its own rejection names it, so a test reads the number from one place.</summary>
    private static string TheLimit(int limit) => limit.ToString(CultureInfo.InvariantCulture);

    private static string Faults(DefSet defs) =>
        string.Join("; ", defs.Errors.Select(fault => fault.ToString()));
}
