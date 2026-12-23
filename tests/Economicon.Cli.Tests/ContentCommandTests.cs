// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// <c>econ content validate</c>: the packs a game was given, in load order with the reason for each place,
/// and then stage (a)'s faults, each naming the pack, the file and the line. Every pack a test here builds is
/// synthetic and has no game meaning.
/// </summary>
public class ContentCommandTests
{
    // Design section 9: 0 no faults, 1 content faults, 2 usage error, 3 engine error.
    private const int ContentFaults = 1;
    private const int UsageError = 2;
    private const int EngineError = 3;

    private const string Thing = "defs/thing.json";

    // The fields a manifest of these tests is built from, each written as a modder would write it, and the
    // broken ones a pack set is seeded with.
    private const string Id = """  "id": "odd" """;
    private const string Version = """  "version": "1.0.0" """;
    private const string Range = """  "gameVersions": "(,)" """;
    private const string Nope = """  "nope": 1 """;
    private const string NotText = """  "version": 3 """;
    private const string TooShort = """  "version": "1.2" """;
    private const string NotARange = """  "gameVersions": "nope" """;
    private const string NotADepRange = """  "dependencies": [{ "id": "base", "versions": "nope" }] """;

    // Every kind of fault reading a pack set can find in a pack whose own structure is sound. The faults of
    // a pack that holds a link, two paths differing only in case or an archive past a limit need a link, a
    // case-sensitive file system or gigabytes of bytes to seed; they are proven at the loading API
    // (FolderPackTests, ZipPackTests) and reach this output through the one reporting path (questions.md, A31).
    private static readonly string[] EveryReadingFault =
    [
        "pack-not-found", "manifest-missing", "unclosed-object", "malformed-pack-id", "duplicate-pack-id",
        "unknown-field", "wrong-field-type", "missing-field", "malformed-version", "malformed-game-versions",
        "reserved-pack-id", "archive-corrupt", "malformed-dependency-versions",
    ];

    private static readonly string[] EveryOrderingFault =
    [
        "missing-dependency", "dependency-cycle", "game-version-mismatch",
        "player-order-breaks-dependency", "dependency-version-mismatch",
    ];

    [Test]
    public void ContentValidate_AWholePackSet_ExitsZero_AndListsThePacksInLoadOrderWithTheReasonForEachPlace()
    {
        using var folder = PackFolder.Create();
        var basePack = folder.Pack("base-folder", PackFolder.Manifest("base"));
        var mod = folder.ZipCarrying(
            "mod",
            PackFolder.Manifest("alpha.mod", dependencies: "base", carriesCode: true),
            TheModsAssembly);

        var run = Run(["content", "validate", mod, basePack, "--json", "--game", "1.2.0"]);

        using var report = JsonDocument.Parse(run.Output);
        var packs = report.RootElement.GetProperty("packs");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(report.RootElement.GetProperty("ok").GetBoolean(), Is.True);
            Assert.That(report.RootElement.GetProperty("gameVersion").GetString(), Is.EqualTo("1.2.0"));
            Assert.That(packs.GetProperty("total").GetInt32(), Is.EqualTo(2));
            Assert.That(Shown(packs, 0).GetProperty("id").GetString(), Is.EqualTo("base"));
            Assert.That(Shown(packs, 0).GetProperty("reason").GetString(), Is.EqualTo("id-tie-break"));
            Assert.That(Shown(packs, 0).GetProperty("carriesCode").GetBoolean(), Is.False);
            Assert.That(Shown(packs, 1).GetProperty("id").GetString(), Is.EqualTo("alpha.mod"));
            Assert.That(Shown(packs, 1).GetProperty("version").GetString(), Is.EqualTo("1.0.0"));
            Assert.That(Shown(packs, 1).GetProperty("reason").GetString(), Is.EqualTo("follows-dependency"));
            Assert.That(Shown(packs, 1).GetProperty("follows").GetString(), Is.EqualTo("base"));
            Assert.That(Shown(packs, 1).GetProperty("carriesCode").GetBoolean(), Is.True);

            // Which assemblies a pack carries is what a host loads from it, so the listing names them: a
            // pack that carries code and names nothing a tool can see would be code nobody can account for.
            Assert.That(Assembly(Shown(packs, 1), 0).GetProperty("path").GetString(), Is.EqualTo(PackFolder.CodePath));
            Assert.That(Assembly(Shown(packs, 1), 0).GetProperty("runs").GetString(), Is.EqualTo("simulation"));
            Assert.That(Shown(packs, 0).GetProperty("assemblies").GetProperty("total").GetInt32(), Is.Zero);
            Assert.That(Dependency(Shown(packs, 1), 0).GetProperty("id").GetString(), Is.EqualTo("base"));
            Assert.That(report.RootElement.GetProperty("errors").GetProperty("total").GetInt32(), Is.Zero);
        });
    }

    [Test]
    public void ContentValidate_WithoutJson_WritesOneLinePerPackAndNoJson()
    {
        using var folder = PackFolder.Create();
        var basePack = folder.Pack("base", PackFolder.Manifest("base"));
        var mod = folder.Pack("mod", PackFolder.Manifest("mod", dependencies: "base"));

        var run = Run(["content", "validate", basePack, mod]);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(run.Output, Does.Contain("2 packs").And.Not.Contain("{"));
            Assert.That(run.Output, Does.Contain("base 1.0.0").And.Contain("mod 1.0.0"));
            Assert.That(run.Output, Does.Contain("no faults"));
        });
    }

    [Test]
    public void ContentValidate_ADependencyThatNamesVersions_ListsThePackIdAndTheRangeItNeeds()
    {
        using var folder = PackFolder.Create();
        var basePack = folder.Pack("base-folder", PackFolder.Manifest("base"));
        var mod = folder.Pack("mod", PackFolder.Manifest("mod", dependencies: "base [1.0.0,2.0.0)"));

        var run = Run(["content", "validate", basePack, mod, "--json"]);

        using var report = JsonDocument.Parse(run.Output);
        var listed = Dependency(Shown(report.RootElement.GetProperty("packs"), 1), 0);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(listed.GetProperty("id").GetString(), Is.EqualTo("base"));
            Assert.That(listed.GetProperty("versions").GetString(), Is.EqualTo("[1.0.0,2.0.0)"));
        });
    }

    // An entry that names a pack by ID alone means any version of it (questions.md, A7), so it carries no
    // range: the listing says so with null rather than with a range that allows everything.
    [Test]
    public void ContentValidate_ADependencyNamedByIdAlone_ListsItWithNoRangeAtAll()
    {
        using var folder = PackFolder.Create();
        var basePack = folder.Pack("base-folder", PackFolder.Manifest("base"));
        var mod = folder.Pack("mod", PackFolder.Manifest("mod", dependencies: "base"));

        var run = Run(["content", "validate", basePack, mod, "--json"]);

        using var report = JsonDocument.Parse(run.Output);
        var listed = Dependency(Shown(report.RootElement.GetProperty("packs"), 1), 0);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(listed.GetProperty("id").GetString(), Is.EqualTo("base"));
            Assert.That(listed.GetProperty("versions").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    [Test]
    public void ContentValidate_WithoutJson_ShowsADependencysRangeBesideItsPackId()
    {
        using var folder = PackFolder.Create();
        var basePack = folder.Pack("base-folder", PackFolder.Manifest("base"));
        var asksForVersions = folder.Pack("mod", PackFolder.Manifest("mod", dependencies: "base [1.0.0,2.0.0)"));
        var asksForAny = folder.Pack("any", PackFolder.Manifest("any", dependencies: "base"));

        var run = Run(["content", "validate", basePack, asksForVersions, asksForAny]);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(run.Output, Does.Contain("needs:base@[1.0.0,2.0.0)"));
            Assert.That(run.Output, Does.Contain("needs:base").And.Not.Contain("needs:base@(,)"));
        });
    }

    [Test]
    public void ContentValidate_ADependencyAtAVersionOutsideItsRange_NamesBothPacksTheVersionAndTheRange()
    {
        using var folder = PackFolder.Create();
        var basePack = folder.Pack("base-folder", PackFolder.Manifest("base"));
        var mod = folder.Pack("mod", PackFolder.Manifest("mod", dependencies: "base [2.0.0,)"));

        var run = Run(["content", "validate", basePack, mod, "--json"]);

        using var report = JsonDocument.Parse(run.Output);
        var only = Shown(report.RootElement.GetProperty("errors"), 0);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ContentFaults));
            Assert.That(only.GetProperty("kind").GetString(), Is.EqualTo("dependency-version-mismatch"));
            Assert.That(only.GetProperty("stage").GetString(), Is.EqualTo("ordering"));
            Assert.That(only.GetProperty("pack").GetString(), Is.EqualTo("mod"));
            Assert.That(only.GetProperty("ids").GetArrayLength(), Is.EqualTo(2));
            Assert.That(only.GetProperty("ids")[0].GetString(), Is.EqualTo("mod"));
            Assert.That(only.GetProperty("ids")[1].GetString(), Is.EqualTo("base"));
            Assert.That(only.GetProperty("line").GetInt32(), Is.GreaterThan(0));
            Assert.That(only.GetProperty("message").GetString(), Does.Contain("[2.0.0,)").And.Contain("1.0.0"));
        });
    }

    [Test]
    public void ContentValidate_NoGameVersionGiven_ReportsThatCheckAsNotRun()
    {
        using var folder = PackFolder.Create();
        var only = folder.Pack("only", PackFolder.Manifest("only", gameVersions: "[2.0.0,3.0.0)"));

        var run = Run(["content", "validate", only, "--json"]);

        using var report = JsonDocument.Parse(run.Output);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(report.RootElement.GetProperty("gameVersionsChecked").GetBoolean(), Is.False);
            Assert.That(report.RootElement.TryGetProperty("gameVersion", out var version), Is.True);
            Assert.That(version.ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    [TestCase("manifest-missing")]
    [TestCase("unclosed-object")]
    [TestCase("unknown-field")]
    [TestCase("wrong-field-type")]
    [TestCase("missing-field")]
    [TestCase("malformed-version")]
    [TestCase("malformed-game-versions")]
    [TestCase("reserved-pack-id")]
    [TestCase("archive-corrupt")]
    [TestCase("malformed-pack-id")]
    [TestCase("duplicate-pack-id")]
    [TestCase("pack-not-found")]
    [TestCase("missing-dependency")]
    [TestCase("dependency-cycle")]
    [TestCase("game-version-mismatch")]
    [TestCase("player-order-breaks-dependency")]
    [TestCase("malformed-dependency-versions")]
    [TestCase("dependency-version-mismatch")]
    public void ContentValidate_APackSetSeededWithOneFault_ExitsOne_AndReportsItExactlyOnce(string kind)
    {
        using var folder = PackFolder.Create();
        var run = Run(SeededWith(kind, folder));

        using var report = JsonDocument.Parse(run.Output);
        var errors = report.RootElement.GetProperty("errors");
        var only = Shown(errors, 0);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ContentFaults), run.Error);
            Assert.That(report.RootElement.GetProperty("ok").GetBoolean(), Is.False);
            Assert.That(errors.GetProperty("total").GetInt32(), Is.EqualTo(1), run.Output);
            Assert.That(only.GetProperty("kind").GetString(), Is.EqualTo(kind));
            Assert.That(only.GetProperty("pack").GetString(), Is.Not.Empty);
            Assert.That(only.GetProperty("message").GetString(), Is.Not.Empty);
            Assert.That(only.TryGetProperty("line", out _), Is.True);
            Assert.That(only.GetProperty("stage").GetString(), Is.Not.Empty);
            Assert.That(report.RootElement.GetProperty("packs").GetProperty("total").GetInt32(), Is.Zero);
        });
    }

    // The manifest fault and nothing else: a pack whose manifest cannot be read has no ID, so a dependency
    // on it would otherwise be reported as missing as well.
    [Test]
    public void ContentValidate_APackWhoseManifestIsBrokenAndOneDependingOnIt_ReportsTheManifestFaultAlone()
    {
        using var folder = PackFolder.Create();
        var broken = folder.Pack("base", """{ "id": "base", """);
        var mod = folder.Pack("mod", PackFolder.Manifest("mod", dependencies: "base"));

        var run = Run(["content", "validate", broken, mod, "--json"]);

        using var report = JsonDocument.Parse(run.Output);
        var errors = report.RootElement.GetProperty("errors");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ContentFaults));
            Assert.That(errors.GetProperty("total").GetInt32(), Is.EqualTo(1));
            Assert.That(Shown(errors, 0).GetProperty("stage").GetString(), Is.EqualTo("reading"));
        });
    }

    [Test]
    public void ContentValidate_EveryKindOfReadingFaultOnePerPack_ReportsThemAllInOneRun()
    {
        using var folder = PackFolder.Create();
        string[] sources =
        [
            folder.PathOf("gone"),
            folder.Pack("no-manifest", null, (Thing, "{}")),
            folder.Pack("broken-json", """{ "id": "broken", """),
            folder.Pack("bad-id", PackFolder.Manifest("Not An Id")),
            folder.Pack("twin-one", PackFolder.Manifest("twin")),
            folder.Pack("twin-other", PackFolder.Manifest("twin")),
            folder.Pack("odd-field", ManifestOf(Id, Version, Range, Nope)),
            folder.Pack("odd-type", ManifestOf(Id, NotText)),
            folder.Pack("short", ManifestOf(Id)),
            folder.Pack("odd-version", ManifestOf(Id, TooShort)),
            folder.Pack("odd-range", ManifestOf(Id, Version, NotARange)),
            folder.Pack("odd-dep-range", ManifestOf(Id, Version, Range, NotADepRange)),
            folder.Pack("theEngine", PackFolder.Manifest("engine")),
            folder.NotAnArchive("pretend"),
        ];

        var run = Run(["content", "validate", .. sources, "--json"]);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ContentFaults));
            Assert.That(
                KindsReported(run.Output),
                Is.EquivalentTo(EveryReadingFault));
        });
    }

    [Test]
    public void ContentValidate_EveryKindOfOrderingFaultOnePerManifest_ReportsThemAllInOneRun()
    {
        using var folder = PackFolder.Create();
        string[] sources =
        [
            folder.Pack("needs-nobody", PackFolder.Manifest("needs-nobody", dependencies: "nobody")),
            folder.Pack("circle-one", PackFolder.Manifest("circle-one", dependencies: "circle-two")),
            folder.Pack("circle-two", PackFolder.Manifest("circle-two", dependencies: "circle-one")),
            folder.Pack("old", PackFolder.Manifest("old", gameVersions: "[2.0.0,3.0.0)")),
            folder.Pack("after", PackFolder.Manifest("after", dependencies: "before")),
            folder.Pack("before", PackFolder.Manifest("before")),
            folder.Pack("wants-later", PackFolder.Manifest("wants-later", dependencies: "before [2.0.0,)")),
        ];
        const string ThePlayersOrder = "after,before,circle-one,circle-two,needs-nobody,old,wants-later";

        var run = Run(["content", "validate", .. sources, "--json", "--game", "1.0.0", "--player-order", ThePlayersOrder]);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ContentFaults));
            Assert.That(
                KindsReported(run.Output),
                Is.EquivalentTo(EveryOrderingFault));
        });
    }

    [Test]
    public void ContentValidate_TheSamePacksWithoutTheirFaults_ExitsZeroWithNoFaults()
    {
        using var folder = PackFolder.Create();
        string[] sources =
        [
            folder.Pack("one", PackFolder.Manifest("one")),
            folder.Pack("two", PackFolder.Manifest("two", dependencies: "one [1.0.0,2.0.0)")),
            folder.Pack("three", PackFolder.Manifest("three", gameVersions: "[1.0.0,2.0.0)")),
        ];

        var run = Run(["content", "validate", .. sources, "--json", "--game", "1.0.0", "--player-order", "one,two,three"]);

        using var report = JsonDocument.Parse(run.Output);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(report.RootElement.GetProperty("errors").GetProperty("total").GetInt32(), Is.Zero);
            Assert.That(report.RootElement.GetProperty("packs").GetProperty("total").GetInt32(), Is.EqualTo(3));
        });
    }

    [Test]
    public void ContentValidate_MorePacksThanTheLimit_ShowsTheLimitAndSaysHowManyThereAre()
    {
        using var folder = PackFolder.Create();
        string[] sources =
        [
            folder.Pack("one", PackFolder.Manifest("one")),
            folder.Pack("two", PackFolder.Manifest("two")),
            folder.Pack("three", PackFolder.Manifest("three")),
        ];

        var run = Run(["content", "validate", .. sources, "--json", "--limit", "1", "--skip", "1"]);

        using var report = JsonDocument.Parse(run.Output);
        var packs = report.RootElement.GetProperty("packs");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(packs.GetProperty("total").GetInt32(), Is.EqualTo(3));
            Assert.That(packs.GetProperty("limit").GetInt32(), Is.EqualTo(1));
            Assert.That(packs.GetProperty("skipped").GetInt32(), Is.EqualTo(1));
            Assert.That(packs.GetProperty("shown").GetArrayLength(), Is.EqualTo(1));
            Assert.That(Shown(packs, 0).GetProperty("id").GetString(), Is.EqualTo("three"));
        });
    }

    [Test]
    public void ContentValidate_PagedPastTheLastPack_ShowsNoneAndStillSaysHowManyThereAre()
    {
        using var folder = PackFolder.Create();
        var only = folder.Pack("only", PackFolder.Manifest("only"));

        var run = Run(["content", "validate", only, "--skip", "5"]);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(run.Output, Does.Contain("1 pack (none shown, 5 passed over)"));
        });
    }

    [Test]
    public void ContentValidate_MoreFaultsThanTheLimit_ShowsTheLimitAndSaysHowManyThereAre()
    {
        using var folder = PackFolder.Create();
        string[] sources =
        [
            folder.Pack("one", PackFolder.Manifest("one", dependencies: "nobody")),
            folder.Pack("two", PackFolder.Manifest("two", dependencies: "nobody")),
        ];

        var run = Run(["content", "validate", .. sources, "--json", "--limit", "1"]);

        using var report = JsonDocument.Parse(run.Output);
        var errors = report.RootElement.GetProperty("errors");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ContentFaults));
            Assert.That(errors.GetProperty("total").GetInt32(), Is.EqualTo(2));
            Assert.That(errors.GetProperty("shown").GetArrayLength(), Is.EqualTo(1));
        });
    }

    [Test]
    public void ContentFile_APathThreePacksHold_PrintsThePackItComesFromAndThePacksItOverrides()
    {
        using var folder = PackFolder.Create();
        var first = folder.Pack("first", PackFolder.Manifest("first"), (Thing, "{}"));
        var second = folder.Zip("second", PackFolder.Manifest("second", dependencies: "first"), (Thing, "{}"));
        var third = folder.Pack("third", PackFolder.Manifest("third", dependencies: "second"), (Thing, "{}"));

        var run = Run(["content", "file", "--path", Thing, first, second, third, "--json"]);

        using var report = JsonDocument.Parse(run.Output);
        var file = report.RootElement.GetProperty("file");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(file.GetProperty("path").GetString(), Is.EqualTo(Thing));
            Assert.That(file.GetProperty("found").GetBoolean(), Is.True);
            Assert.That(file.GetProperty("pack").GetString(), Is.EqualTo("third"));
            Assert.That(file.GetProperty("overrides")[0].GetString(), Is.EqualTo("first"));
            Assert.That(file.GetProperty("overrides")[1].GetString(), Is.EqualTo("second"));
        });
    }

    [Test]
    public void ContentFile_APathNoPackHolds_ExitsZero_AndSaysNoPackHasIt()
    {
        using var folder = PackFolder.Create();
        var only = folder.Pack("only", PackFolder.Manifest("only"), (Thing, "{}"));

        var run = Run(["content", "file", "--path", "defs/nothing.json", only, "--json"]);

        using var report = JsonDocument.Parse(run.Output);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(report.RootElement.GetProperty("file").GetProperty("found").GetBoolean(), Is.False);
            Assert.That(report.RootElement.GetProperty("file").GetProperty("pack").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    [Test]
    public void ContentFile_WithoutJson_WritesThePackThePathComesFromAsOneLine()
    {
        using var folder = PackFolder.Create();
        var first = folder.Pack("first", PackFolder.Manifest("first"), (Thing, "{}"));
        var second = folder.Pack("second", PackFolder.Manifest("second", dependencies: "first"), (Thing, "{}"));

        var run = Run(["content", "file", "--path", Thing, first, second]);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(run.Output, Does.Contain(Thing).And.Contain("second").And.Contain("first"));
            Assert.That(run.Output, Does.Not.Contain("{"));
        });
    }

    [Test]
    public void ContentFile_APackSetWithAFault_ExitsOne_AndAnswersNoPath()
    {
        using var folder = PackFolder.Create();
        var broken = folder.Pack("broken", """{ "id": "broken", """);

        var run = Run(["content", "file", "--path", Thing, broken, "--json"]);

        using var report = JsonDocument.Parse(run.Output);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ContentFaults));
            Assert.That(report.RootElement.GetProperty("errors").GetProperty("total").GetInt32(), Is.EqualTo(1));
            Assert.That(report.RootElement.TryGetProperty("file", out _), Is.False);
        });
    }

    [TestCase("content")]
    [TestCase("content frobnicate one")]
    [TestCase("content validate")]
    [TestCase("content validate --json")]
    [TestCase("content validate --limit")]
    [TestCase("content validate --limit x one")]
    [TestCase("content validate --limit 0 one")]
    [TestCase("content validate --game nope one")]
    [TestCase("content validate --frobnicate one")]
    [TestCase("content file one")]
    [TestCase("content validate --path defs/thing.json one")]
    public void Content_ACommandLineThatIsNotOne_ExitsTwo_SayingWhatItExpected(string commandLine)
    {
        var run = Run([.. commandLine.Split(' ')]);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(UsageError));
            Assert.That(run.Error, Does.Contain("econ content"));
            Assert.That(run.Output, Is.Empty);
        });
    }

    // A player order is a rearrangement of the packs being loaded: anything else is the caller's mistake,
    // not a fault of a pack, so it is a usage error and not a content fault.
    [TestCase("nobody", "nobody")]
    [TestCase("one", "two")]
    [TestCase("one,one,two", "more than once")]
    public void ContentValidate_APlayerOrderThatIsNotARearrangement_ExitsTwo_NamingIt(
        string playerOrder, string said)
    {
        using var folder = PackFolder.Create();
        var one = folder.Pack("one", PackFolder.Manifest("one"));
        var two = folder.Pack("two", PackFolder.Manifest("two"));

        var run = Run(["content", "validate", one, two, "--player-order", playerOrder]);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(UsageError));
            Assert.That(run.Error, Does.Contain(said));
            Assert.That(run.Output, Is.Empty);
        });
    }

    [Test]
    public void ContentValidate_AnArchiveSomethingElseHoldsOpen_ExitsThree_NamingIt()
    {
        using var folder = PackFolder.Create();
        var archive = folder.Zip("mod", PackFolder.Manifest("mod"));
        using var held = new FileStream(archive, FileMode.Open, FileAccess.Read, FileShare.None);

        var run = Run(["content", "validate", archive, "--json"]);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(EngineError));
            Assert.That(run.Error, Does.Contain(archive));
            Assert.That(run.Output, Is.Empty);
        });
    }

    private static string[] SeededWith(string kind, PackFolder folder) => kind switch
    {
        "manifest-missing" => ["content", "validate", folder.Pack("no-manifest", null, (Thing, "{}")), "--json"],
        "unclosed-object" => ["content", "validate", folder.Pack("broken", """{ "id": "broken", """), "--json"],
        "malformed-pack-id" => ["content", "validate", folder.Pack("bad", PackFolder.Manifest("Not An Id")), "--json"],
        "duplicate-pack-id" =>
        [
            "content", "validate", folder.Pack("one", PackFolder.Manifest("twin")),
            folder.Pack("other", PackFolder.Manifest("twin")), "--json",
        ],
        "pack-not-found" => ["content", "validate", folder.PathOf("gone"), "--json"],
        "unknown-field" => ["content", "validate", folder.Pack("odd", ManifestOf(Id, Version, Range, Nope)), "--json"],
        "wrong-field-type" => ["content", "validate", folder.Pack("odd", ManifestOf(Id, NotText)), "--json"],
        "missing-field" => ["content", "validate", folder.Pack("short", ManifestOf(Id)), "--json"],
        "malformed-version" => ["content", "validate", folder.Pack("odd", ManifestOf(Id, TooShort)), "--json"],
        "malformed-game-versions" =>
            ["content", "validate", folder.Pack("odd", ManifestOf(Id, Version, NotARange)), "--json"],
        "reserved-pack-id" =>
            ["content", "validate", folder.Pack("theEngine", PackFolder.Manifest("engine")), "--json"],
        "archive-corrupt" => ["content", "validate", folder.NotAnArchive("pretend"), "--json"],
        "missing-dependency" =>
            ["content", "validate", folder.Pack("mod", PackFolder.Manifest("mod", dependencies: "nobody")), "--json"],
        "dependency-cycle" =>
        [
            "content", "validate", folder.Pack("one", PackFolder.Manifest("one", dependencies: "two")),
            folder.Pack("two", PackFolder.Manifest("two", dependencies: "one")), "--json",
        ],
        "game-version-mismatch" =>
        [
            "content", "validate", folder.Pack("old", PackFolder.Manifest("old", gameVersions: "[2.0.0,3.0.0)")),
            "--json", "--game", "1.0.0",
        ],
        "malformed-dependency-versions" =>
            ["content", "validate", folder.Pack("odd", ManifestOf(Id, Version, Range, NotADepRange)), "--json"],
        "dependency-version-mismatch" =>
        [
            "content", "validate", folder.Pack("base", PackFolder.Manifest("base")),
            folder.Pack("mod", PackFolder.Manifest("mod", dependencies: "base [2.0.0,)")), "--json",
        ],
        "player-order-breaks-dependency" =>
        [
            "content", "validate", folder.Pack("base", PackFolder.Manifest("base")),
            folder.Pack("mod", PackFolder.Manifest("mod", dependencies: "base")), "--json",
            "--player-order", "mod,base",
        ],
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "no pack set is seeded with that fault"),
    };

    /// <summary>A manifest holding exactly the fields a test needs it to hold, one per line.</summary>
    private static string ManifestOf(params string[] fields) =>
        "{" + Environment.NewLine + string.Join("," + Environment.NewLine, fields) + Environment.NewLine + "}";

    private static JsonElement Shown(JsonElement listing, int index) =>
        listing.GetProperty("shown")[index];

    private static JsonElement Dependency(JsonElement pack, int index) =>
        pack.GetProperty("dependencies")[index];

    private static JsonElement Assembly(JsonElement pack, int index) =>
        pack.GetProperty("assemblies").GetProperty("shown")[index];

    private static string[] KindsReported(string output)
    {
        using var report = JsonDocument.Parse(output);
        return [.. report.RootElement.GetProperty("errors").GetProperty("shown")
            .EnumerateArray().Select(fault => fault.GetProperty("kind").GetString()!)];
    }

    // The mod's assembly as any pack's bytes: validate loads the code of a set it takes a fingerprint over,
    // so a pack of this set that says it carries code has to carry code a load can read.
    private static byte[] TheModsAssembly =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "TestMod.dll"));

    private static (int ExitCode, string Output, string Error) Run(string[] arguments)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Program.Run(arguments, output, error);
        return (exitCode, output.ToString(), error.ToString());
    }
}
