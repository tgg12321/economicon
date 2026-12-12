// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Core.Tests;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Cli.Tests;

/// <summary>
/// <c>econ content validate</c> at the resolving stage: what each pack did to the defs of the packs before
/// it, and what each def inherits. Every fault names the pack, the file, the line, the stage, what kind of
/// fault it is and the IDs it is about, and a pack set is told everything that is wrong with it in one run
/// (goal.md, "Precise errors, stage (c)"). The def types reach the verb in-process until the mod loader
/// exists, as they do for stage (b); no engine file names the sample pack.
/// </summary>
public class ContentValidateResolvingTests
{
    // Design section 9: 0 no faults, 1 content faults.
    private const int ContentFaults = 1;

    private const string Things = "defs/things.json";

    private const string Thing = "sample:thing-001";

    private const string Other = "sample:thing-002";

    /// <summary>A def whose one reference names <see cref="Spare"/> rather than another loaded def.</summary>
    private const string Referrer = "sample:thing-003";

    /// <summary>The def <see cref="Referrer"/> refers to, which the last pack of the set can cut away.</summary>
    private const string Spare = "sample:thing-004";

    /// <summary>A def chain longer than any def may inherit through, so one def of it is past the limit.</summary>
    private const int ChainTooLong = 20;

    /// <summary>The fields of a whole sample thing other than the one reference it holds.</summary>
    private const string TheFieldsBesideTheReference =
        "\"count\": 1, \"rate\": 0.5, \"enabled\": true, \"label\": \"one\", "
        + "\"steps\": [1, 2], \"measure\": { \"weight\": 0.25, \"limit\": 4 }";

    /// <summary>The fields of a whole sample thing, which a def and a replacing body both write in full.</summary>
    private const string TheFields = "\"needs\": \"" + Thing + "\", " + TheFieldsBesideTheReference;

    /// <summary>The fields of a whole def of the second sample def type, whose fields are all lists.</summary>
    private const string TheGroupsFields =
        "\"members\": [], \"measures\": [], \"labels\": [], \"flags\": [], \"rates\": []";

    /// <summary>Every fault kind this goal adds to the resolving stage, one def file apiece.</summary>
    private static readonly string[] EveryResolvingFault =
    [
        "parent-cycle", "parent-chain-too-long", "missing-parent", "def-id-already-declared",
        "operation-on-missing-def",
    ];

    /// <summary>
    /// Every kind both lanes of stage (c) report: the five above and the one the references stage reports
    /// (<c>m3-defs-database</c>), which one run tells a modder about together (goal.md, "Precise errors,
    /// stage (c)").
    /// </summary>
    private static readonly string[] EveryStageCFault = [.. EveryResolvingFault, "missing-reference"];

    /// <summary>The stage of each of those: the resolving lane's five and the reference lane's one.</summary>
    private static readonly string[] FiveResolvingAndOneReference =
        ["resolving", "resolving", "resolving", "resolving", "resolving", "references"];

    /// <summary>
    /// The one kind the references stage reports, which the same pack set holds with its resolving faults
    /// fixed: the lane runs whether or not the other found anything.
    /// </summary>
    private static readonly string[] JustTheBrokenReference = ["missing-reference"];

    private static readonly string[] JustTheBasePack = ["base"];

    private static readonly string[] TheReferringDefAndTheDefThatIsGone =
        ["sample:thing", Referrer, "needs", Spare];

    private static readonly string[] TheBasePacksParentThenTheModsOperation = ["base", "mod"];

    private static readonly string[] JustTheDefFault = ["malformed-number"];

    private static readonly string[] JustTheMissingParent = ["missing-parent"];

    /// <summary>The two faults of the adversary's probe, in the order one file writes the two defs.</summary>
    private static readonly string[] TheBrokenReferenceThenTheMissingParent =
        ["missing-reference", "missing-parent"];

    /// <summary>The lines those two are written on: the referring def first, the orphan two lines below.</summary>
    private static readonly int[] TheLineOfEachOfThem = [2, 4];

    private static readonly string[] TheParentFileThenTheOperationFile =
        ["defs/a-parent.json", "defs/z-operation.json"];

    [TestCase("patch", TestName = "a patch of a def that is not there")]
    [TestCase("replace", TestName = "a replace of a def that is not there")]
    [TestCase("remove", TestName = "a remove of a def that is not there")]
    public void ContentValidate_AnOperationOnADefNoPackDeclares_ExitsOne_AndReportsItOnceNamingTheOperation(
        string operation)
    {
        using var folder = PackFolder.Create();
        var packs = new[]
        {
            Pack(folder, "base", FileOf(Whole(Other))),
            Pack(folder, "mod", FileOf(Operation(operation, Thing))),
        };

        var run = Validate(packs);

        using var report = JsonDocument.Parse(run.Output);
        var errors = report.RootElement.GetProperty("errors");
        var only = Shown(errors, 0);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ContentFaults), run.Error);
            Assert.That(errors.GetProperty("total").GetInt32(), Is.EqualTo(1), run.Output);
            Assert.That(only.GetProperty("kind").GetString(), Is.EqualTo("operation-on-missing-def"));
            Assert.That(only.GetProperty("stage").GetString(), Is.EqualTo("resolving"));
            Assert.That(only.GetProperty("pack").GetString(), Is.EqualTo("mod"));
            Assert.That(only.GetProperty("path").GetString(), Is.EqualTo(Things));
            Assert.That(only.GetProperty("line").GetInt32(), Is.EqualTo(2));
            Assert.That(Ids(only), Does.Contain(operation).And.Contains(Thing));
            Assert.That(only.GetProperty("message").GetString(), Does.Contain(operation).And.Contains(Thing));
        });
    }

    // A def a pack took away is a different story from one nobody ever wrote: the modder has to look at the
    // pack that took it (goal.md, "Precise errors, stage (c)").
    [Test]
    public void ContentValidate_AnOperationOnADefAnEarlierPackRemoved_NamesThePackThatRemovedIt()
    {
        using var folder = PackFolder.Create();
        var packs = new[]
        {
            Pack(folder, "base", FileOf(Whole(Thing))),
            Pack(folder, "mod-a", FileOf(Operation("remove", Thing)), dependsOn: "base"),
            Pack(folder, "mod-b", FileOf(Operation("patch", Thing)), dependsOn: "mod-a"),
        };

        var run = Validate(packs);

        using var report = JsonDocument.Parse(run.Output);
        var errors = report.RootElement.GetProperty("errors");
        var only = Shown(errors, 0);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ContentFaults), run.Error);
            Assert.That(errors.GetProperty("total").GetInt32(), Is.EqualTo(1), run.Output);
            Assert.That(only.GetProperty("kind").GetString(), Is.EqualTo("operation-on-missing-def"));
            Assert.That(only.GetProperty("pack").GetString(), Is.EqualTo("mod-b"));
            Assert.That(only.GetProperty("message").GetString(), Does.Contain("mod-a"));
            Assert.That(Also(only).GetProperty("pack").GetString(), Is.EqualTo("mod-a"));
            Assert.That(Also(only).GetProperty("line").GetInt32(), Is.EqualTo(2), "the line of the remove");
        });
    }

    [Test]
    public void ContentValidate_ADefWhoseParentALaterPackRemoved_NamesThatPackAndTheLineOfItsRemove()
    {
        using var folder = PackFolder.Create();
        var packs = new[]
        {
            Pack(folder, "base", FileOf(Whole(Other), Whole(Thing, Parent(Other)))),
            Pack(folder, "mod", FileOf(Operation("remove", Other)), dependsOn: "base"),
        };

        var run = Validate(packs);

        using var report = JsonDocument.Parse(run.Output);
        var errors = report.RootElement.GetProperty("errors");
        var only = Shown(errors, 0);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ContentFaults), run.Error);
            Assert.That(errors.GetProperty("total").GetInt32(), Is.EqualTo(1), run.Output);
            Assert.That(only.GetProperty("kind").GetString(), Is.EqualTo("missing-parent"));
            Assert.That(only.GetProperty("stage").GetString(), Is.EqualTo("resolving"));
            Assert.That(only.GetProperty("pack").GetString(), Is.EqualTo("base"));
            Assert.That(only.GetProperty("line").GetInt32(), Is.EqualTo(3), "the line the child names it on");
            Assert.That(Ids(only), Does.Contain(Thing).And.Contains(Other));
            Assert.That(Also(only).GetProperty("pack").GetString(), Is.EqualTo("mod"));
            Assert.That(Also(only).GetProperty("line").GetInt32(), Is.EqualTo(2), "the line of the remove");
        });
    }

    // A chain past the limit is told the number at the def that is one too deep, and the defs below it are
    // left alone: one fault for one broken chain, however long it is (goal.md, "Untrusted files").
    [Test]
    public void ContentValidate_AParentChainPastTheLimit_ReportsItOnceNamingTheLimit()
    {
        using var folder = PackFolder.Create();
        var pack = Pack(folder, "base", FileOf(Chain(ChainTooLong)));

        var run = Validate([pack]);

        using var report = JsonDocument.Parse(run.Output);
        var errors = report.RootElement.GetProperty("errors");
        var only = Shown(errors, 0);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ContentFaults), run.Error);
            Assert.That(errors.GetProperty("total").GetInt32(), Is.EqualTo(1), run.Output);
            Assert.That(only.GetProperty("kind").GetString(), Is.EqualTo("parent-chain-too-long"));
            Assert.That(only.GetProperty("stage").GetString(), Is.EqualTo("resolving"));
            Assert.That(only.GetProperty("line").GetInt32(), Is.EqualTo(LineOfTheChainDef(Ids(only)[^1])));
            Assert.That(only.GetProperty("message").GetString(), Does.Match(@"\d"), "the limit itself");
        });
    }

    // The faults outside the kinds the epic lists for this stage: a boundary error apiece, with the pack,
    // the file, the line, a plain message, and both lines where a modder has two to look at.
    [TestCase("a patch of another def type than its target", "wrong-field-type", "resolving", 2, 2)]
    [TestCase("a replace that changes a def's type", "wrong-field-type", "resolving", 2, 2)]
    [TestCase("a repeated id of another def type", "wrong-field-type", "resolving", 2, 2)]
    [TestCase("an add of an id an earlier pack declared", "def-id-already-declared", "resolving", 2, 2)]
    [TestCase("an operation on a def of its own pack", "def-id-twice-in-pack", "binding", 3, 2)]
    [TestCase("two patches of one def in one pack", "def-id-twice-in-pack", "binding", 3, 2)]
    [TestCase("a parent of another def type", "wrong-field-type", "resolving", 3, 2)]
    [TestCase("a parent circle", "parent-cycle", "resolving", 2, null)]
    [TestCase("a patch that names a parent", "wrong-field-type", "binding", 2, null)]
    [TestCase("two operation fields in one entry", "wrong-field-type", "binding", 2, null)]
    [TestCase("an operation field that is not a record", "wrong-field-type", "binding", 2, null)]
    [TestCase("a remove that holds fields", "wrong-field-type", "binding", 2, null)]
    [TestCase("a field of the def written beside the operation", "unknown-field", "binding", 2, null)]
    public void ContentValidate_APackSetSeededWithOneBoundaryFault_ExitsOne_AndReportsItAtItsLine(
        string seed, string kind, string stage, int line, int? alsoLine)
    {
        using var folder = PackFolder.Create();
        var packs = Seeded(folder, seed);

        var run = Validate(packs);

        using var report = JsonDocument.Parse(run.Output);
        var errors = report.RootElement.GetProperty("errors");
        var only = Shown(errors, 0);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ContentFaults), run.Error);
            Assert.That(errors.GetProperty("total").GetInt32(), Is.EqualTo(1), run.Output);
            Assert.That(only.GetProperty("kind").GetString(), Is.EqualTo(kind));
            Assert.That(only.GetProperty("stage").GetString(), Is.EqualTo(stage));
            Assert.That(only.GetProperty("path").GetString(), Is.EqualTo(Things));
            Assert.That(only.GetProperty("line").GetInt32(), Is.EqualTo(line));
            Assert.That(only.GetProperty("message").GetString(), Is.Not.Empty);
            Assert.That(
                only.TryGetProperty("also", out var also) ? also.GetProperty("line").GetInt32() : (int?)null,
                Is.EqualTo(alsoLine),
                "a fault a modder has two lines to look at names both of them");
        });
    }

    [Test]
    public void ContentValidate_EveryKindOfResolvingFaultOnePerFile_ReportsThemAllInOneRun()
    {
        using var folder = PackFolder.Create();
        var packs = EveryFaultSeeded(folder, sound: false);

        var run = Validate(packs);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ContentFaults), run.Error);
            Assert.That(KindsReported(run.Output), Is.EquivalentTo(EveryResolvingFault));
        });
    }

    // The one pack set holds every kind of both stage-(c) lanes: this goal's resolving faults and the broken
    // reference m3-defs-database reports. One run tells a modder all of them, because the reference lane
    // looks up the references of the defs that did resolve even though the other lane found faults
    // (goal.md, "Precise errors, stage (c)"; questions.md, A13).
    [Test]
    public void ContentValidate_EveryResolvingFaultBesideAReferenceToARemovedDef_ReportsEveryStageCKind()
    {
        using var folder = PackFolder.Create();
        var packs = EveryFaultSeeded(folder, sound: false, breakAReference: true);

        var run = Validate(packs);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ContentFaults), run.Error);
            Assert.That(KindsReported(run.Output), Is.EquivalentTo(EveryStageCFault), run.Output);
            Assert.That(StagesReported(run.Output), Is.EquivalentTo(FiveResolvingAndOneReference));
            Assert.That(PacksReported(run.Output), Is.All.Not.Empty);
            Assert.That(PathsReported(run.Output), Is.All.Not.Empty);
            Assert.That(LinesReported(run.Output), Is.All.GreaterThan(1));
            Assert.That(IdsReported(run.Output), Is.All.Not.Empty);
        });
    }

    // The probe the adversary wrote for this (progress.md, T10): a set whose only faults are one def's
    // missing parent and one reference a mod's remove broke, each reported at the line it is written on.
    [Test]
    public void ContentValidate_AMissingParentBesideAReferenceAModRemoved_ReportsBothAtTheirOwnLines()
    {
        using var folder = PackFolder.Create();
        var packs = new[]
        {
            Pack(folder, "base", FileOf(
                Referring(Referrer, Spare),
                Whole(Spare),
                Whole(Thing, Parent("sample:nobody")))),
            Pack(folder, "mod", FileOf(Operation("remove", Spare)), dependsOn: "base"),
        };

        var run = Validate(packs);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ContentFaults), run.Error);
            Assert.That(KindsReported(run.Output), Is.EqualTo(TheBrokenReferenceThenTheMissingParent),
                run.Output);
            Assert.That(LinesReported(run.Output), Is.EqualTo(TheLineOfEachOfThem));
        });
    }

    // The no-follow-on rule is per def: a def the resolving lane refused is not bound at all, so neither
    // its own references nor the reference another def makes to it is a fault of its own (design section 7).
    [Test]
    public void ContentValidate_ADefWhoseParentAndReferenceAreBothMissing_ReportsOnlyTheMissingParent()
    {
        using var folder = PackFolder.Create();
        var packs = new[]
        {
            Pack(folder, "base", FileOf(Referring(Thing, "sample:nowhere", Parent("sample:nobody")))),
        };

        var run = Validate(packs);

        Assert.That(KindsReported(run.Output), Is.EqualTo(JustTheMissingParent), run.Output);
    }

    [Test]
    public void ContentValidate_AReferenceToADefThatNeverResolved_ReportsOnlyThatDefsResolvingFault()
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack(
            "base",
            PackFolder.Manifest("base"),
            ("defs/orphan.json", FileOf(Whole(Thing, Parent("sample:nobody")))),
            ("defs/refers.json", FileOf(Referring(Referrer, Thing))));

        var run = Validate([pack]);

        Assert.That(KindsReported(run.Output), Is.EqualTo(JustTheMissingParent), run.Output);
    }

    // The same pack set with its resolving faults fixed: now the stage after them runs, and the reference the
    // last pack's remove left broken is the one thing the run reports.
    [Test]
    public void ContentValidate_TheSameFilesWithOnlyTheReferenceBroken_ReportsThatReferenceAlone()
    {
        using var folder = PackFolder.Create();
        var packs = EveryFaultSeeded(folder, sound: true, breakAReference: true);

        var run = Validate(packs);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ContentFaults), run.Error);
            Assert.That(KindsReported(run.Output), Is.EquivalentTo(JustTheBrokenReference));
            Assert.That(PacksReported(run.Output), Is.EqualTo(JustTheBasePack));
            Assert.That(Ids(Shown(Errors(run.Output), 0)), Is.EqualTo(TheReferringDefAndTheDefThatIsGone));
            Assert.That(Also(Shown(Errors(run.Output), 0)).GetProperty("pack").GetString(), Is.EqualTo("zcut"));
        });
    }

    [Test]
    public void ContentValidate_TheSameFilesWithoutTheFaults_ExitsZeroWithNoError()
    {
        using var folder = PackFolder.Create();
        var packs = EveryFaultSeeded(folder, sound: true);

        var run = Validate(packs);

        using var report = JsonDocument.Parse(run.Output);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(report.RootElement.GetProperty("errors").GetProperty("total").GetInt32(), Is.Zero,
                run.Output);
            Assert.That(report.RootElement.GetProperty("defsChecked").GetBoolean(), Is.True);
        });
    }

    // The resolving stage runs only once stage (b) found nothing: a def whose own fields are wrong has
    // nothing sound for another def to inherit, so what it would inherit is not worked out at all.
    [Test]
    public void ContentValidate_ADefFaultBesideAMissingParent_ReportsOnlyTheDefFault()
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack(
            "base",
            PackFolder.Manifest("base"),
            ("defs/number.json", FileOf(Whole(Other).Replace("\"count\": 1", "\"count\": 1.5",
                StringComparison.Ordinal))),
            ("defs/orphan.json", FileOf(Whole(Thing, Parent("sample:nobody")))));

        var run = Validate([pack]);

        Assert.That(KindsReported(run.Output), Is.EqualTo(JustTheDefFault));
    }

    // Stage (b) gates the whole of stage (c), the reference lane as well: a def whose own fields are wrong
    // may be the one a reference names, so nothing is looked up until every def's fields are sound.
    [Test]
    public void ContentValidate_ADefFaultBesideABrokenReference_ReportsOnlyTheDefFault()
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack(
            "base",
            PackFolder.Manifest("base"),
            ("defs/number.json", FileOf(Whole(Other).Replace("\"count\": 1", "\"count\": 1.5",
                StringComparison.Ordinal))),
            ("defs/refers.json", FileOf(Referring(Referrer, "sample:nobody"))));

        var run = Validate([pack]);

        Assert.That(KindsReported(run.Output), Is.EqualTo(JustTheDefFault), run.Output);
    }

    // Pack by pack in load order and file by file down a pack, as every other stage reports: the stage finds
    // what the packs did to the defs before it works out what each def inherits, and a modder still reads
    // the faults in the order the engine met the files.
    [Test]
    public void ContentValidate_AParentFaultAndAnOperationFaultInTwoPacks_ReportsThemInLoadOrder()
    {
        using var folder = PackFolder.Create();
        var packs = new[]
        {
            Pack(folder, "base", FileOf(Whole(Thing, Parent("sample:nobody")))),
            Pack(folder, "mod", FileOf(Operation("patch", "sample:nowhere")), dependsOn: "base"),
        };

        var run = Validate(packs);

        Assert.That(PacksReported(run.Output), Is.EqualTo(TheBasePacksParentThenTheModsOperation));
    }

    [Test]
    public void ContentValidate_AParentFaultAndAnOperationFaultInOnePack_ReportsThemInFileOrder()
    {
        using var folder = PackFolder.Create();
        var pack = folder.Pack(
            "base",
            PackFolder.Manifest("base"),
            ("defs/a-parent.json", FileOf(Whole(Thing, Parent("sample:nobody")))),
            ("defs/z-operation.json", FileOf(Operation("patch", "sample:nowhere"))));

        var run = Validate([pack]);

        Assert.That(PathsReported(run.Output), Is.EqualTo(TheParentFileThenTheOperationFile));
    }

    [Test]
    public void ContentValidate_MoreResolvingFaultsThanThePageHolds_SaysHowManyThereAreAndPagesThroughThem()
    {
        using var folder = PackFolder.Create();
        var packs = EveryFaultSeeded(folder, sound: false);

        var run = Validate(packs, "--limit", "2", "--skip", "3");

        using var report = JsonDocument.Parse(run.Output);
        var errors = report.RootElement.GetProperty("errors");
        Assert.Multiple(() =>
        {
            Assert.That(errors.GetProperty("total").GetInt32(), Is.EqualTo(EveryResolvingFault.Length));
            Assert.That(errors.GetProperty("skipped").GetInt32(), Is.EqualTo(3));
            Assert.That(errors.GetProperty("limit").GetInt32(), Is.EqualTo(2));
            Assert.That(errors.GetProperty("shown").GetArrayLength(), Is.EqualTo(2));
        });
    }

    [Test]
    public void ContentValidate_RunTwice_ReportsTheResolvingFaultsInTheSameOrder()
    {
        using var folder = PackFolder.Create();
        var packs = EveryFaultSeeded(folder, sound: false);

        var first = Validate(packs);
        var second = Validate(packs);

        Assert.That(second.Output, Is.EqualTo(first.Output));
    }

    // Ordinal comparisons throughout, so the order holds under a culture whose own letter order differs.
    [Test]
    public void ContentValidate_UnderATurkishCulture_ReportsTheResolvingFaultsInTheSameOrder()
    {
        using var folder = PackFolder.Create();
        var packs = EveryFaultSeeded(folder, sound: false);
        var invariant = Validate(packs);

        using var turkish = new WhileTheCultureIs(new CultureInfo("tr-TR"));
        var run = Validate(packs);

        Assert.That(run.Output, Is.EqualTo(invariant.Output));
    }

    /// <summary>
    /// A pack set with one file per fault kind this stage adds, or the same files with nothing wrong with
    /// them, which the same run must accept. It holds the references stage's kind as well: a third pack cuts
    /// away either the def the referring def names (and the reference is left broken) or the referring def
    /// itself (and the remove is what a mod does to cut content out, so it is no fault at all).
    /// </summary>
    private static string[] EveryFaultSeeded(PackFolder folder, bool sound, bool breakAReference = false)
    {
        var basePack = folder.Pack(
            "base",
            PackFolder.Manifest("base"),
            ("defs/circle.json", FileOf(
                Whole("sample:ring-a", sound ? string.Empty : Parent("sample:ring-b")),
                Whole("sample:ring-b", Parent("sample:ring-a")))),
            ("defs/deep.json", FileOf(Chain(sound ? 4 : ChainTooLong, "sample:deep"))),
            ("defs/orphan.json", FileOf(Whole("sample:orphan", Parent(sound ? Thing : "sample:nobody")))),
            ("defs/refers.json", FileOf(Referring(Referrer, Spare), Whole(Spare))),
            ("defs/keep.json", FileOf(Whole(Thing))));
        var mod = folder.Pack(
            "mod",
            PackFolder.Manifest("mod", dependencies: "base"),
            ("defs/add.json", FileOf(Operation("add", sound ? "sample:brought-in" : Thing, TheFields))),
            ("defs/missing.json", FileOf(Operation("patch", sound ? Thing : "sample:nowhere"))));
        var cut = folder.Pack(
            "zcut",
            PackFolder.Manifest("zcut", dependencies: "base"),
            ("defs/cut.json", FileOf(Operation("remove", breakAReference ? Spare : Referrer))));
        return [basePack, mod, cut];
    }

    /// <summary>The pack set one boundary case is seeded on, with nothing else wrong with it.</summary>
    private static string[] Seeded(PackFolder folder, string seed) => seed switch
    {
        "a patch of another def type than its target" =>
        [
            Pack(folder, "base", FileOf(Whole(Thing))),
            Pack(folder, "mod", FileOf(GroupOperation("patch", Thing, "\"labels\": [\"one\"]")),
                dependsOn: "base"),
        ],
        "a replace that changes a def's type" =>
        [
            Pack(folder, "base", FileOf(Whole(Thing))),
            Pack(folder, "mod", FileOf(GroupOperation("replace", Thing, TheGroupsFields)), dependsOn: "base"),
        ],
        "a repeated id of another def type" =>
        [
            Pack(folder, "base", FileOf(Whole(Thing))),
            Pack(folder, "mod", FileOf(Group(Thing)), dependsOn: "base"),
        ],
        "an add of an id an earlier pack declared" =>
        [
            Pack(folder, "base", FileOf(Whole(Thing))),
            Pack(folder, "mod", FileOf(Operation("add", Thing, TheFields)), dependsOn: "base"),
        ],
        "an operation on a def of its own pack" =>
            [Pack(folder, "base", FileOf(Whole(Thing), Operation("patch", Thing)))],
        "two patches of one def in one pack" =>
        [
            Pack(folder, "base", FileOf(Whole(Thing))),
            Pack(folder, "mod", FileOf(Operation("patch", Thing), Operation("patch", Thing)),
                dependsOn: "base"),
        ],
        "a parent of another def type" =>
            [Pack(folder, "base", FileOf(Group(Other), Whole(Thing, Parent(Other))))],
        "a parent circle" =>
        [
            Pack(folder, "base", FileOf(
                Whole(Thing, Parent(Other)),
                Whole(Other, Parent(Thing)))),
        ],
        "a patch that names a parent" =>
        [
            Pack(folder, "base", FileOf(Whole(Thing))),
            Pack(folder, "mod", FileOf(
                $"{{ \"type\": \"sample:thing\", \"id\": \"{Thing}\", \"parent\": \"{Other}\", "
                + "\"patch\": { \"count\": 42 } }"), dependsOn: "base"),
        ],
        "two operation fields in one entry" =>
        [
            Pack(folder, "base", FileOf(Whole(Thing))),
            Pack(folder, "mod", FileOf(
                $"{{ \"type\": \"sample:thing\", \"id\": \"{Thing}\", \"patch\": {{ \"count\": 42 }}, "
                + "\"remove\": { } }"), dependsOn: "base"),
        ],
        "an operation field that is not a record" =>
        [
            Pack(folder, "base", FileOf(Whole(Thing))),
            Pack(folder, "mod", FileOf($"{{ \"type\": \"sample:thing\", \"id\": \"{Thing}\", \"patch\": 42 }}"),
                dependsOn: "base"),
        ],
        "a remove that holds fields" =>
        [
            Pack(folder, "base", FileOf(Whole(Thing))),
            Pack(folder, "mod", FileOf(
                $"{{ \"type\": \"sample:thing\", \"id\": \"{Thing}\", \"remove\": {{ \"count\": 42 }} }}"),
                dependsOn: "base"),
        ],
        "a field of the def written beside the operation" =>
        [
            Pack(folder, "base", FileOf(Whole(Thing))),
            Pack(folder, "mod", FileOf(
                $"{{ \"type\": \"sample:thing\", \"id\": \"{Thing}\", \"count\": 99, "
                + "\"patch\": { \"count\": 42 } }"), dependsOn: "base"),
        ],
        _ => throw new ArgumentOutOfRangeException(nameof(seed), seed, "no pack set is seeded with that"),
    };

    private static string Pack(PackFolder folder, string id, string defs, string dependsOn = "") =>
        folder.Pack(id, PackFolder.Manifest(id, dependencies: dependsOn), (Things, defs));

    /// <summary>
    /// A def file holding one entry per line, so the line a fault is reported at is the entry's own place
    /// in the file: the first entry is on line 2, under the bracket the list opens with.
    /// </summary>
    private static string FileOf(params string[] entries) =>
        "[\n" + string.Join(",\n", entries.Select(entry => "  " + entry)) + "\n]";

    /// <summary>A whole def of the sample thing type whose one reference names the def given.</summary>
    private static string Referring(string id, string to, string extra = "") =>
        $"{{ \"type\": \"sample:thing\", \"id\": \"{id}\", \"needs\": \"{to}\", "
        + $"{TheFieldsBesideTheReference}{extra} }}";

    /// <summary>
    /// A whole def of the sample thing type, on one line. Its one reference names the def itself, so a
    /// whole def brings no reference to another def with it and a test is told only the fault it seeded;
    /// a def that refers to another is written with <see cref="Referring"/>.
    /// </summary>
    private static string Whole(string id, string extra = "") => Referring(id, id, extra);

    /// <summary>A whole def of the second sample def type, whose fields are lists.</summary>
    private static string Group(string id) =>
        $"{{ \"type\": \"sample:group\", \"id\": \"{id}\", {TheGroupsFields} }}";

    /// <summary>An operation written as the second sample def type, whatever type its target is.</summary>
    private static string GroupOperation(string operation, string id, string body) =>
        $"{{ \"type\": \"sample:group\", \"id\": \"{id}\", \"{operation}\": {{ {body} }} }}";

    private static string Parent(string id) => $", \"parent\": \"{id}\"";

    /// <summary>
    /// One of the four things a pack does to a def of an earlier pack. A replace brings a whole def, so its
    /// body holds every field; a patch names one; a remove holds none.
    /// </summary>
    private static string Operation(string operation, string id, string? body = null)
    {
        var written = body ?? operation switch
        {
            "patch" => "\"count\": 42",
            "remove" => string.Empty,
            _ => TheFields,
        };
        return $"{{ \"type\": \"sample:thing\", \"id\": \"{id}\", \"{operation}\": {{ {written} }} }}";
    }

    /// <summary>A chain of defs, each inheriting from the one before it, the first inheriting from nothing.</summary>
    private static string[] Chain(int defs, string id = "sample:link")
    {
        var chain = new string[defs];
        for (var at = 0; at < defs; at++)
        {
            chain[at] = Whole(NameInTheChain(id, at), at == 0 ? string.Empty : Parent(NameInTheChain(id, at - 1)));
        }

        return chain;
    }

    private static string NameInTheChain(string id, int at) =>
        $"{id}-{at.ToString("00", CultureInfo.InvariantCulture)}";

    /// <summary>The line a def of a chain is written on: one entry per line, under the opening bracket.</summary>
    private static int LineOfTheChainDef(string id) =>
        int.Parse(id[^2..], CultureInfo.InvariantCulture) + 2;

    /// <summary>
    /// A registry holding the sample pack's def types, registered through the one public call a mod's def
    /// type goes through as well.
    /// </summary>
    /// <summary>
    /// The modules whose def types the run has: the only place a verb's def types come from, as a mod's are.
    /// </summary>
    private static ModuleCatalog Catalog() => new(() => new SampleModule());

    private static JsonElement Shown(JsonElement listing, int index) => listing.GetProperty("shown")[index];

    private static JsonElement Also(JsonElement fault) => fault.GetProperty("also");

    private static string[] Ids(JsonElement fault) =>
        [.. fault.GetProperty("ids").EnumerateArray().Select(id => id.GetString()!)];

    private static JsonElement Errors(string output) =>
        JsonDocument.Parse(output).RootElement.GetProperty("errors");

    private static string[] KindsReported(string output) => Reported(output, "kind");

    private static string[] PacksReported(string output) => Reported(output, "pack");

    private static string[] PathsReported(string output) => Reported(output, "path");

    private static string[] StagesReported(string output) => Reported(output, "stage");

    private static int[] LinesReported(string output)
    {
        using var report = JsonDocument.Parse(output);
        return [.. report.RootElement.GetProperty("errors").GetProperty("shown")
            .EnumerateArray().Select(fault => fault.GetProperty("line").GetInt32())];
    }

    private static string[][] IdsReported(string output)
    {
        using var report = JsonDocument.Parse(output);
        return [.. report.RootElement.GetProperty("errors").GetProperty("shown")
            .EnumerateArray().Select(Ids)];
    }

    private static string[] Reported(string output, string field)
    {
        using var report = JsonDocument.Parse(output);
        return [.. report.RootElement.GetProperty("errors").GetProperty("shown")
            .EnumerateArray().Select(fault => fault.GetProperty(field).GetString()!)];
    }

    /// <summary>
    /// Runs the verb over a pack set and writes what it wrote into the test's own output, so the JSON of a
    /// seeded run can be read without a window (.claude/rules/visibility.md).
    /// </summary>
    private static (int ExitCode, string Output, string Error) Validate(
        string[] packs, params string[] paging)
    {
        string[] arguments = ["content", "validate", .. packs, "--json", .. paging];
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Program.Run(arguments, output, error, TimeProvider.System, Catalog());
        TestContext.Out.WriteLine($"econ {string.Join(' ', arguments)} -> {exitCode}");
        TestContext.Out.WriteLine(output.ToString());
        return (exitCode, output.ToString(), error.ToString());
    }
}
