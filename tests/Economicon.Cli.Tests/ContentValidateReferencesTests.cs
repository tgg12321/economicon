// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Core.Tests;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Cli.Tests;

/// <summary>
/// <c>econ content validate</c> on the stage that checks what the defs refer to: a reference naming no loaded
/// def is one fault at the line the reference itself is written on, with the pack, the file, the stage, the
/// kind, the referring def's type and ID, the field path and the missing ID (design section 7). The def types
/// reach the verb in-process until the mod loader exists (M6), as they do for stage (b); no engine file names
/// the sample pack.
/// </summary>
public class ContentValidateReferencesTests
{
    // Design section 9: 0 no faults, 1 content faults.
    private const int ContentFaults = 1;

    private const string Things = "defs/things.json";
    private const string Groups = "defs/groups.json";

    /// <summary>A def the pack really holds, which every sound reference of these files names.</summary>
    private const string Loaded = "sample:thing-001";

    private const string Missing = "sample:nobody";

    /// <summary>A def of the mod's own, beside the base pack's rather than in place of it.</summary>
    private const string TheModsOwn = "sample:thing-002";

    /// <summary>Everything a reported fault says, and nothing else.</summary>
    private static readonly string[] WhatAFaultSays =
        ["stage", "kind", "pack", "path", "line", "column", "message", "ids"];

    private static readonly string[] TheBasePackTwiceThenTheMod = ["zzz.base", "zzz.base", "aaa.mod"];

    // The base pack's def files in the order the loader reads them, which is by path within a pack.
    private static readonly string[] BothFilesOfTheBasePack = [Groups, Things];

    // The three places a def file can write a reference, each seeded with exactly that one fault and nothing
    // else wrong with the pack set (goal.md, "Broken references").
    [TestCase("at the top level", Things, 9, "sample:thing", Loaded, "needs")]
    [TestCase("inside a list", Groups, 5, "sample:group", "sample:group-001", "members[1]")]
    [TestCase("inside a nested record", Things, 12, "sample:thing", Loaded, "source.from")]
    public void ContentValidate_OneReferenceNamingNoLoadedDef_ExitsOne_AndReportsItOnceAtItsLine(
        string position, string path, int line, string defType, string def, string field)
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack(
            "base",
            PackFolder.Manifest("base"),
            (Things, AThing(NamedIn("at the top level", position), NamedIn("inside a nested record", position))),
            (Groups, AGroup(Loaded, NamedIn("inside a list", position))));

        var run = Run(["content", "validate", pack, "--json"]);

        using var report = JsonDocument.Parse(run.Output);
        var errors = report.RootElement.GetProperty("errors");
        var only = errors.GetProperty("shown")[0];
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ContentFaults), run.Error);
            Assert.That(errors.GetProperty("total").GetInt32(), Is.EqualTo(1), run.Output);
            Assert.That(only.GetProperty("stage").GetString(), Is.EqualTo("references"));
            Assert.That(only.GetProperty("kind").GetString(), Is.EqualTo("missing-reference"));
            Assert.That(only.GetProperty("pack").GetString(), Is.EqualTo("base"));
            Assert.That(only.GetProperty("path").GetString(), Is.EqualTo(path));
            Assert.That(only.GetProperty("line").GetInt32(), Is.EqualTo(line));
            Assert.That(Ids(only), Is.EqualTo(new[] { defType, def, field, Missing }));
            Assert.That(only.GetProperty("message").GetString(), Does.Contain(Missing));
            Assert.That(Says(only), Is.EqualTo(WhatAFaultSays), "a broken reference says this and nothing else");
        });
    }

    [Test]
    public void ContentValidate_ThePackWithEveryReferenceNamingALoadedDef_ExitsZeroWithNoError()
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack(
            "base", PackFolder.Manifest("base"),
            (Things, AThing(Loaded, Loaded)), (Groups, AGroup(Loaded, Loaded)));

        var run = Run(["content", "validate", pack, "--json"]);

        using var report = JsonDocument.Parse(run.Output);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(report.RootElement.GetProperty("errors").GetProperty("total").GetInt32(), Is.Zero,
                run.Output);
            Assert.That(report.RootElement.GetProperty("defsChecked").GetBoolean(), Is.True);
        });
    }

    // A reference holds a def's name and says nothing about which kind of content it points at
    // (work/m3-defs-database/questions.md, A6): pointing at a def of another def type loads, and reading that
    // def as the wrong record type is what throws, where the slot and both types are named.
    [Test]
    public void ContentValidate_AReferenceNamingADefOfAnotherDefType_ExitsZeroWithNoError()
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack(
            "base", PackFolder.Manifest("base"),
            (Things, AThing("sample:group-001", Loaded)), (Groups, AGroup(Loaded, Loaded)));

        var run = Run(["content", "validate", pack, "--json"]);

        using var report = JsonDocument.Parse(run.Output);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(report.RootElement.GetProperty("errors").GetProperty("total").GetInt32(), Is.Zero,
                run.Output);
        });
    }

    // One run tells a modder everything that is wrong, in the order every stage reports in: pack by pack in
    // load order - not by pack ID - then file by file. The mod's def has an ID of its own: one declared again
    // by a later pack replaces the earlier (design section 7), and a def nothing loads is not checked.
    [Test]
    public void ContentValidate_BrokenReferencesInSeveralFilesOfTwoPacks_ReportsThemAllInOneRunInLoadOrder()
    {
        using var folder = PackFolder.Create();
        var late = folder.Pack(
            "aaa", PackFolder.Manifest("aaa.mod", dependencies: "zzz.base"),
            (Things, AThing(Missing, Loaded, TheModsOwn)));
        var early = folder.Pack(
            "zzz", PackFolder.Manifest("zzz.base"),
            (Things, AThing(Missing, Loaded)), (Groups, AGroup(Loaded, Missing)));

        var run = Run(["content", "validate", late, early, "--json"]);

        using var report = JsonDocument.Parse(run.Output);
        var errors = report.RootElement.GetProperty("errors");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ContentFaults), run.Error);
            Assert.That(errors.GetProperty("total").GetInt32(), Is.EqualTo(3), run.Output);
            Assert.That(Reported(errors, "pack"), Is.EqualTo(TheBasePackTwiceThenTheMod));
            Assert.That(Reported(errors, "path").Take(2).ToArray(), Is.EqualTo(BothFilesOfTheBasePack));
        });
    }

    // The same pack set without the faults, which is what says the run above reported the references and not
    // the pack set.
    [Test]
    public void ContentValidate_TheSameTwoPacksWithoutTheFaults_ExitsZeroWithNoError()
    {
        using var folder = PackFolder.Create();
        var late = folder.Pack(
            "aaa", PackFolder.Manifest("aaa.mod", dependencies: "zzz.base"), (Things, AThing(Loaded, Loaded)));
        var early = folder.Pack(
            "zzz", PackFolder.Manifest("zzz.base"),
            (Things, AThing(Loaded, Loaded)), (Groups, AGroup(Loaded, Loaded)));

        var run = Run(["content", "validate", late, early, "--json"]);

        using var report = JsonDocument.Parse(run.Output);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(report.RootElement.GetProperty("errors").GetProperty("total").GetInt32(), Is.Zero,
                run.Output);
        });
    }

    // A mod repairs a base def's broken reference by declaring the def again: the def it replaced is in no
    // slot and nothing can reach it, so its reference is not checked (work/m3-defs-database/summary.md, the
    // follow-up this goal owns).
    [Test]
    public void ContentValidate_ABrokenReferenceInADefALaterPackDeclaresAgain_ExitsZeroWithNoError()
    {
        using var folder = PackFolder.Create();
        var late = folder.Pack(
            "aaa", PackFolder.Manifest("aaa.mod", dependencies: "zzz.base"), (Things, AThing(Loaded, Loaded)));
        var early = folder.Pack("zzz", PackFolder.Manifest("zzz.base"), (Things, AThing(Missing, Missing)));

        var run = Run(["content", "validate", late, early, "--json"]);

        using var report = JsonDocument.Parse(run.Output);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(report.RootElement.GetProperty("errors").GetProperty("total").GetInt32(), Is.Zero,
                run.Output);
        });
    }

    // References are checked once binding found nothing, so a def that did not bind is never also reported as
    // a reference nobody can resolve (design section 7).
    [Test]
    public void ContentValidate_ABindingFaultAndABrokenReference_ReportsOnlyTheBindingFault()
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack(
            "base",
            PackFolder.Manifest("base"),
            (Things, AThing(Loaded, Loaded).Replace("\"count\": 1", "\"count\": 1.5", StringComparison.Ordinal)),
            (Groups, AGroup(Missing, Missing)));

        var run = Run(["content", "validate", pack, "--json"]);

        using var report = JsonDocument.Parse(run.Output);
        var errors = report.RootElement.GetProperty("errors");
        Assert.Multiple(() =>
        {
            Assert.That(errors.GetProperty("total").GetInt32(), Is.EqualTo(1), run.Output);
            Assert.That(errors.GetProperty("shown")[0].GetProperty("stage").GetString(), Is.EqualTo("binding"));
        });
    }

    // Ordinal comparisons throughout, so the order holds under a culture whose own letter order differs.
    [Test]
    public void ContentValidate_UnderATurkishCulture_ReportsTheBrokenReferencesInTheSameOrder()
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack(
            "base", PackFolder.Manifest("base"),
            (Things, AThing(Missing, Missing)), (Groups, AGroup(Missing, Missing)));
        var invariant = Run(["content", "validate", pack, "--json"]);

        using var turkish = new WhileTheCultureIs(new CultureInfo("tr-TR"));
        var run = Run(["content", "validate", pack, "--json"]);

        Assert.That(run.Output, Is.EqualTo(invariant.Output));
    }

    [Test]
    public void ContentValidate_WithoutJson_WritesOneLinePerBrokenReference()
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack("base", PackFolder.Manifest("base"), (Things, AThing(Missing, Loaded)));

        var run = Run(["content", "validate", pack]);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ContentFaults), run.Error);
            Assert.That(run.Output, Does.Contain("1 fault"));
            Assert.That(run.Output, Does.Contain("references"));
            Assert.That(run.Output, Does.Contain(Missing));
        });
    }

    /// <summary>
    /// A def with a reference at the top level and one inside a nested record, each naming whatever it is
    /// given. Its own ID is the def every sound reference of these files names, so one def is a whole pack.
    /// </summary>
    private static string AThing(string needs, string from, string id = Loaded) => $$"""
        [
          {
            "type": "sample:thing",
            "id": "{{id}}",
            "count": 1,
            "rate": 0.5,
            "enabled": true,
            "label": "one",
            "needs": "{{needs}}",
            "steps": [1, 2],
            "measure": { "weight": 0.25, "limit": 4 },
            "source": { "from": "{{from}}" }
          }
        ]
        """;

    /// <summary>A def of the other def type, whose references are a list of them.</summary>
    private static string AGroup(string first, string second) => $$"""
        [
          {
            "type": "sample:group",
            "id": "sample:group-001",
            "members": ["{{first}}", "{{second}}"],
            "measures": [],
            "labels": [],
            "flags": [],
            "rates": []
          }
        ]
        """;

    /// <summary>
    /// What the reference in one position names: the def nobody declares when that is the position seeded,
    /// and a loaded def otherwise.
    /// </summary>
    private static string NamedIn(string here, string seeded) =>
        string.Equals(here, seeded, StringComparison.Ordinal) ? Missing : Loaded;

    private static string[] Reported(JsonElement errors, string field) =>
        [.. errors.GetProperty("shown").EnumerateArray().Select(fault => fault.GetProperty(field).GetString()!)];

    private static string[] Ids(JsonElement fault) =>
        [.. fault.GetProperty("ids").EnumerateArray().Select(id => id.GetString()!)];

    private static string[] Says(JsonElement fault) =>
        [.. fault.EnumerateObject().Select(member => member.Name)];

    /// <summary>
    /// A registry holding the sample pack's def types, registered through the one public call a mod's def
    /// type goes through as well.
    /// </summary>
    /// <summary>
    /// The modules whose def types the run has: the only place a verb's def types come from, as a mod's are.
    /// </summary>
    private static ModuleCatalog Catalog() => new(() => new SampleModule());

    /// <summary>
    /// Runs the verb and writes what it wrote into the test's own output, so the JSON of a seeded pack set
    /// can be read without a window (.claude/rules/visibility.md).
    /// </summary>
    private static (int ExitCode, string Output, string Error) Run(string[] arguments)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Program.Run(arguments, output, error, TimeProvider.System, Catalog());
        TestContext.Out.WriteLine($"econ {string.Join(' ', arguments)} -> {exitCode}");
        TestContext.Out.WriteLine(output.ToString());
        return (exitCode, output.ToString(), error.ToString());
    }
}
