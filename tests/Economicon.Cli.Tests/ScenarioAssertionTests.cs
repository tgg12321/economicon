// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What a scenario claims about its run, and how a run answers: the world hash at a tick, or the value one
/// selector names - the <c>pack:name</c> of a store, a row, a field - at a tick. Every claim is in
/// <c>report.json</c> with what was expected and what was there, a claim that does not hold makes the run
/// exit 1, and a claim about state the world does not have is refused before a single tick runs.
/// </summary>
public class ScenarioAssertionTests
{
    private const int Ok = 0;
    private const int ScenarioFailed = 1;
    private const int UsageError = 2;
    private const int EngineError = 3;

    // No scenario here splits its work, so each run is given the one thread that calls it rather than a pool
    // of the machine's cores (RunCommandTests says why).
    private const string OneThread = "1";

    private const int Ticks = 6;

    // The stand-in mod's stockroom: four shelves in one column of whole numbers, with a delivery every third
    // tick that puts one crate more on each shelf than on the shelf before it. Shelf 1 holds 2 crates once
    // tick 0 has closed and 4 once tick 3 has, so a claim about a tick of its own is a different claim.
    private const string Stockroom = "testmod:stockroom";
    private const string Shelf1 = "testmod:stock/1/0";
    private const int CratesOnShelf1AtTickZero = 2;
    private const int CratesOnShelf1AtTheEnd = 4;

    // The map-like world of PriceMapModule, whose last column holds the warmth of a cell as a decimal
    // number: the one field in these tests a claim cannot be made about at all.
    private static readonly string ThePriceMap = new PriceMapModule().Id.ToString();

    private static readonly string TheWarmth =
        FormattableString.Invariant($"{PriceMapModule.Cells}/0/{PriceMapModule.WarmthColumn}");

    private static readonly DateTimeOffset Now = new(2026, 12, 10, 19, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;
    private ScenarioFolder _scenarios = null!;

    [SetUp]
    public void MakeTheFolders()
    {
        _runs = RunsFolder.Create();
        _scenarios = ScenarioFolder.Create();
    }

    [TearDown]
    public void RemoveTheFolders()
    {
        _runs.Dispose();
        _scenarios.Dispose();
    }

    [Test]
    public void Run_WithAClaimOnATableFieldThatHolds_ExitsZero_AndTheReportHoldsTheClaim()
    {
        var exitCode = RunTheStockroom(Claim(Shelf1, CratesOnShelf1AtTheEnd), out var output, out var error);

        var claim = TheClaims()[0];
        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(claim.GetProperty("select").GetString(), Is.EqualTo(Shelf1));
            Assert.That(claim.GetProperty("tick").GetInt64(), Is.EqualTo(Ticks - 1));
            Assert.That(claim.GetProperty("expected").GetInt64(), Is.EqualTo(CratesOnShelf1AtTheEnd));
            Assert.That(claim.GetProperty("actual").GetInt64(), Is.EqualTo(CratesOnShelf1AtTheEnd));
            Assert.That(claim.GetProperty("pass").GetBoolean(), Is.True);
            Assert.That(TheReport().GetProperty("pass").GetBoolean(), Is.True);
            Assert.That(output, Does.Contain("Pass"));
        });
    }

    [Test]
    public void Run_WithAClaimOnATableFieldThatDoesNotHold_ExitsOne_AndTheReportHoldsBothValues()
    {
        const int NoShelfHoldsThat = 99;

        var exitCode = RunTheStockroom(Claim(Shelf1, NoShelfHoldsThat), out var output, out var error);

        var claim = TheClaims()[0];
        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((ScenarioFailed, string.Empty)));
            Assert.That(claim.GetProperty("expected").GetInt64(), Is.EqualTo(NoShelfHoldsThat));
            Assert.That(claim.GetProperty("actual").GetInt64(), Is.EqualTo(CratesOnShelf1AtTheEnd));
            Assert.That(claim.GetProperty("pass").GetBoolean(), Is.False);
            Assert.That(TheReport().GetProperty("pass").GetBoolean(), Is.False);
            Assert.That(output, Does.Contain(Shelf1).And.Contain("Fail"));
        });
    }

    // A claim is judged as the tick it names closes, so the same field at two ticks is two claims, each
    // against what the world held then.
    [Test]
    public void Run_WithAClaimAtATickOfItsOwn_JudgesItAsThatTickClosed()
    {
        var exitCode = RunTheStockroom(
            Claim(Shelf1, CratesOnShelf1AtTickZero, tick: 0) + "," + Claim(Shelf1, CratesOnShelf1AtTheEnd),
            out _, out var error);

        var claims = TheClaims();
        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(claims[0].GetProperty("tick").GetInt64(), Is.Zero);
            Assert.That(claims[1].GetProperty("tick").GetInt64(), Is.EqualTo(Ticks - 1));
        });
    }

    // The same field at the same tick, claimed as the wrong tick's value: the tick is what tells them apart.
    [Test]
    public void Run_WithAClaimAtATickOfItsOwnThatDoesNotHold_ExitsOne()
    {
        var exitCode = RunTheStockroom(Claim(Shelf1, CratesOnShelf1AtTheEnd, tick: 0), out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((ScenarioFailed, string.Empty)));
            Assert.That(TheClaims()[0].GetProperty("actual").GetInt64(), Is.EqualTo(CratesOnShelf1AtTickZero));
        });
    }

    // A field of prices, rates and ratios is claimed in decimal, exactly as it prints: the text that prints
    // is the text that reads back (NumberText), so no claim is rounded into holding.
    [Test]
    public void Run_WithAClaimOnAFieldOfExactFractions_ReadsItsValueAsADecimal()
    {
        var path = _scenarios.Write(ScenarioOf(
            Modules(ScalesModule.Named), Claim(ScalesModule.Reading, ScalesModule.WhatItReads)));

        var exitCode = RunTheVerb(path, TheScales, out _, out var error);

        var claim = TheClaims()[0];
        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(claim.GetProperty("expected").GetRawText(), Does.StartWith(ScalesModule.WhatItReads));
            Assert.That(claim.GetProperty("actual").GetRawText(), Is.EqualTo(claim.GetProperty("expected").GetRawText()));
            Assert.That(claim.GetProperty("pass").GetBoolean(), Is.True);
        });
    }

    [Test]
    public void Run_WithAClaimOnAFieldOfExactFractionsThatDoesNotHold_ExitsOne()
    {
        var path = _scenarios.Write(ScenarioOf(Modules(ScalesModule.Named), Claim(ScalesModule.Reading, "2")));

        var exitCode = RunTheVerb(path, TheScales, out _, out _);

        Assert.That(exitCode, Is.EqualTo(ScenarioFailed));
    }

    // The world hash a run reached is the hash a scenario claims, in the sixteen digits report.json writes:
    // the claim is written from one run and holds on the next.
    [Test]
    public void Run_WithAClaimOnTheWorldHashTheRunReaches_ExitsZero()
    {
        RunTheStockroom(claims: "", out _, out _);
        var withoutClaims = _runs.Runs()[0];
        var reached = TheHashOfTheLastTick(withoutClaims);

        var exitCode = RunTheStockroom(HashClaim(reached), out _, out var error);

        var claim = TheClaims(TheOtherRun(withoutClaims))[0];
        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(claim.GetProperty("select").GetString(), Is.EqualTo("hash"));
            Assert.That(claim.GetProperty("actual").GetString(), Is.EqualTo(reached));
        });
    }

    [Test]
    public void Run_WithAClaimOnAWorldHashTheRunDoesNotReach_ExitsOne_AndTheReportHoldsBothHashes()
    {
        const string NoWorldHasThatHash = "0123456789abcdef";

        var exitCode = RunTheStockroom(HashClaim(NoWorldHasThatHash), out var output, out _);

        var claim = TheClaims()[0];
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ScenarioFailed));
            Assert.That(claim.GetProperty("expected").GetString(), Is.EqualTo(NoWorldHasThatHash));
            Assert.That(claim.GetProperty("actual").GetString(), Is.Not.EqualTo(NoWorldHasThatHash));
            Assert.That(output, Does.Contain(NoWorldHasThatHash));
        });
    }

    // A claim about a checkpoint tick is a claim about the hash the trail recorded for it, so one run's
    // trail is what the next run's scenario claims, whichever tick it names.
    [Test]
    public void Run_WithAClaimOnTheWorldHashAtACheckpointTick_IsJudgedAgainstTheTrail()
    {
        RunTheStockroom(claims: "", out _, out _);
        var trail = ReportIn(_runs.Runs()[0]).GetProperty("hashTrail").EnumerateArray().First();

        var exitCode = RunTheStockroom(
            HashClaim(trail.GetProperty("hash").GetString()!, (int)trail.GetProperty("tick").GetInt64()),
            out _, out var error);

        Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
    }

    // An engine error ends the run, so a claim about a later tick was never judged: it is in the report as
    // one nothing answered, and the run's own code is the engine error's.
    [Test]
    public void Run_WithAClaimAtATickAnEngineErrorNeverReached_ExitsThree_AndTheClaimHoldsNoValue()
    {
        var path = _scenarios.Write(ScenarioOf(
            Modules(Stockroom, BreakingModule.Named), Claim(Shelf1, CratesOnShelf1AtTheEnd)));

        var exitCode = RunTheVerb(
            path, new ModuleCatalog(() => new TestMod.StockroomModule(), () => new BreakingModule()), out _, out _);

        var claim = TheClaims()[0];
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(EngineError));
            Assert.That(claim.GetProperty("actual").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(claim.GetProperty("pass").GetBoolean(), Is.False);
            Assert.That(TheReport().GetProperty("pass").GetBoolean(), Is.False);
        });
    }

    // Every claim a scenario makes is judged, not only the first to fail: a run says everything it learnt.
    [Test]
    public void Run_WithMoreFailedClaimsThanAPageHolds_PrintsAPageOfThemAndTheTotal()
    {
        const int PageSize = 2;
        var failures = Enumerable.Range(0, 4).Select(shelf => Claim($"testmod:stock/{shelf}/0", 99));
        var path = _scenarios.Write(ScenarioOf(
            Modules(Stockroom), string.Join(",", failures), $$"""{ "pageSize": {{PageSize}} }"""));

        var exitCode = RunTheVerb(path, TheStockroom, out var output, out _);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ScenarioFailed));
            Assert.That(TheClaims(), Has.Length.EqualTo(4));
            Assert.That(output, Does.Contain("4"));
            Assert.That(
                output.Split('\n').Count(line => line.Contains("testmod:stock/", StringComparison.Ordinal)),
                Is.EqualTo(PageSize));
        });
    }

    // Every part of a selector the world has to have, with one case for each: nothing is built on a claim
    // about state that is not there, and the message names the selector and the part that is wrong.
    [TestCase("nope:store/0/0", "nope:store", "testmod:stock", TestName = "Run_WithAClaimOnAStoreTheWorldHasNot_ExitsTwo")]
    [TestCase("testmod:stock/4/0", "row", "4", TestName = "Run_WithAClaimOnARowTheStoreHasNot_ExitsTwo")]
    [TestCase("testmod:stock/0/1", "field", "1", TestName = "Run_WithAClaimOnAFieldTheStoreHasNot_ExitsTwo")]
    [TestCase("engine:entity-ids/0/0", "engine:entity-ids", "table", TestName = "Run_WithAClaimOnAStoreThatIsNoTable_ExitsTwo")]
    public void Run_WithAClaimOnStateTheWorldHasNot_ExitsTwo_NamingTheSelectorAndThePart(
        string selector, params string[] whatItMustSay)
    {
        var exitCode = RunTheStockroom(Claim(selector, 1), out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(output, Is.Empty);
            Assert.That(error, Does.Contain(selector));
            foreach (var said in whatItMustSay)
            {
                Assert.That(error, Does.Contain(said));
            }
        });
    }

    // What a claim's expected value may be is the field's own type, since that is what it is compared with.
    [TestCase("\"four\"", "number", TestName = "Run_WithAnExpectedValueThatIsNoNumber_ExitsTwo")]
    [TestCase("true", "number", TestName = "Run_WithAnExpectedValueThatIsNotEvenANumber_ExitsTwo")]
    [TestCase("1.5", "whole number", TestName = "Run_WithAnExpectedDecimalForAFieldOfWholeNumbers_ExitsTwo")]
    [TestCase("1e3", "number", TestName = "Run_WithAnExpectedValueWrittenAsAPowerOfTen_ExitsTwo")]
    public void Run_WithAnExpectedValueTheFieldCannotHold_ExitsTwo_NamingTheSelector(
        string expected, params string[] whatItMustSay)
    {
        var exitCode = RunTheStockroom(
            $$"""{ "select": "{{Shelf1}}", "expected": {{expected}} }""", out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(output, Is.Empty);
            Assert.That(error, Does.Contain(Shelf1));
            foreach (var said in whatItMustSay)
            {
                Assert.That(error, Does.Contain(said));
            }
        });
    }

    /// <summary>
    /// A claim's expected value is a number a file holds, so a field of decimal numbers is refused rather
    /// than compared with one. Catches a refusal that calls the column something else: the message a scenario
    /// writer gets has to name what the field really holds, and the column that holds it.
    /// </summary>
    [Test]
    public void Run_WithAClaimOnAFieldOfDecimalNumbers_ExitsTwo_NamingTheStoreTheColumnAndTheType()
    {
        var path = _scenarios.Write(ScenarioOf(Modules(ThePriceMap), Claim(TheWarmth, 1)));

        var exitCode = RunTheVerb(path, new ModuleCatalog(() => new PriceMapModule()), out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(output, Is.Empty);
            Assert.That(
                error,
                Does.Contain(TheWarmth)
                    .And.Contain($"'{PriceMapModule.Cells}'")
                    .And.Contain($"field {PriceMapModule.WarmthColumn}")
                    .And.Contain(typeof(double).ToString()));
        });
    }

    // A claim about state the world has not is refused before anything ticks, so the run leaves no report.
    [Test]
    public void Run_WithAClaimOnStateTheWorldHasNot_LeavesNoReport()
    {
        RunTheStockroom(Claim("nope:store/0/0", 1), out _, out _);

        Assert.That(Directory.GetFiles(_runs.Runs()[0]).Select(Path.GetFileName), Does.Not.Contain("report.json"));
    }

    // Refused before any tick runs: the world is built, since only a world says what state there is, but not
    // one tick of it goes by on a scenario whose claims could never be answered.
    [Test]
    public void Run_WithAClaimOnStateTheWorldHasNot_RunsNoTick()
    {
        var ticked = 0;
        var path = _scenarios.Write(ScenarioOf(
            Modules(Stockroom, CountingModule.Named), Claim("nope:store/0/0", 1)));

        var exitCode = RunTheVerb(
            path,
            new ModuleCatalog(() => new TestMod.StockroomModule(), () => new CountingModule(() => ticked++)),
            out _, out _);

        Assert.That((exitCode, ticked), Is.EqualTo((UsageError, 0)));
    }

    private static ModuleCatalog TheStockroom => new(() => new TestMod.StockroomModule());

    private static ModuleCatalog TheScales => new(() => new ScalesModule());

    private static string Claim(string selector, object expected) =>
        $$"""{ "select": "{{selector}}", "expected": {{expected}} }""";

    private static string Claim(string selector, object expected, int tick) =>
        $$"""{ "select": "{{selector}}", "expected": {{expected}}, "tick": {{tick}} }""";

    private static string HashClaim(string hash) => $$"""{ "hash": "{{hash}}" }""";

    private static string HashClaim(string hash, int tick) => $$"""{ "hash": "{{hash}}", "tick": {{tick}} }""";

    // The modules a scenario names, each at version 1.0.0, which every module these tests use is at.
    private static string Modules(params string[] ids) =>
        string.Join(", ", ids.Select(id => $$"""{ "id": "{{id}}", "version": "1.0.0" }"""));

    private static string ScenarioOf(string modules, string claims, string settings = """{ "checkpointInterval": 2 }""") =>
        $$"""
        {
          "formatVersion": 2,
          "name": "test:claims",
          "modules": [{{modules}}],
          "seed": 7,
          "ticks": {{Ticks}},
          "settings": {{settings}},
          "assertions": [{{claims}}]
        }
        """;

    private static JsonElement ReportIn(string folder) =>
        JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, "report.json"))).RootElement;

    private static JsonElement[] TheClaims(string folder) =>
        [.. ReportIn(folder).GetProperty("assertions").EnumerateArray()];

    private JsonElement TheReport() => ReportIn(_runs.Runs()[0]);

    private JsonElement[] TheClaims() => TheClaims(_runs.Runs()[0]);

    private static string TheHashOfTheLastTick(string folder) =>
        ReportIn(folder).GetProperty("hashTrail").EnumerateArray().Last().GetProperty("hash").GetString()!;

    // Run folders are named by the second the run started and six random digits, so which of two is the
    // later one is not its name's order: the one a test asks about is the one it has not seen yet.
    private string TheOtherRun(string seen) =>
        _runs.Runs().Single(folder => !string.Equals(folder, seen, StringComparison.Ordinal));

    private int RunTheStockroom(string claims, out string output, out string error) =>
        RunTheVerb(_scenarios.Write(ScenarioOf(Modules(Stockroom), claims)), TheStockroom, out output, out error);

    private int RunTheVerb(string path, ModuleCatalog catalog, out string output, out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(
            ["run", path, "--runs", _runs.Path, "--threads", OneThread], written, problems, new FakeClock(Now),
            catalog);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }

    /// <summary>
    /// A test-only module whose one table store holds exact fractions, so a claim on a field of prices,
    /// rates and ratios is read and printed as the decimal it is. No engine file names it: a test hands it in
    /// through the catalog, as a mod's module is handed in.
    /// </summary>
    private sealed class ScalesModule : IModule
    {
        public const string Named = "scalesmod:mod";

        /// <summary>The selector of the one field the module's system writes.</summary>
        public const string Reading = "scalesmod:scales/0/0";

        /// <summary>What the system writes there, as a scenario file writes it.</summary>
        public const string WhatItReads = "1.5";

        // 1.5 in Q32.32: three halves of the step 2^32.
        private const long ThreeHalves = 3L << 31;

        private static readonly NamespacedId Store = new("scalesmod:scales");

        public NamespacedId Id { get; } = new(Named);

        public ModuleVersion Version => new(1, 0, 0);

        public IReadOnlyList<NamespacedId> DependsOn => [];

        public void Register(ModuleBuilder builder)
        {
            ArgumentNullException.ThrowIfNull(builder);

            var scales = builder.AddTableStore(Store, rowCount: 1, typeof(Fixed64));
            builder.AddSystem(new SystemDeclaration(new NamespacedId("scalesmod:weigh"), SystemPhase.Update, new Weigh(scales))
            {
                Writes = [Store],
            });
        }

        private sealed class Weigh(TableStore scales) : ISystem
        {
            public void Run(in SystemContext context) =>
                scales.Write<Fixed64>(0)[0] = Fixed64.FromRaw(ThreeHalves);
        }
    }

    /// <summary>
    /// A test-only module whose one system counts the ticks it runs, so a test can see whether a tick ran at
    /// all.
    /// </summary>
    private sealed class CountingModule(Action onTick) : IModule
    {
        public const string Named = "countmod:mod";

        public NamespacedId Id { get; } = new(Named);

        public ModuleVersion Version => new(1, 0, 0);

        public IReadOnlyList<NamespacedId> DependsOn => [];

        public void Register(ModuleBuilder builder)
        {
            ArgumentNullException.ThrowIfNull(builder);

            builder.AddSystem(new SystemDeclaration(
                new NamespacedId("countmod:counter"), SystemPhase.Update, new Counter(onTick)));
        }

        private sealed class Counter(Action onTick) : ISystem
        {
            public void Run(in SystemContext context) => onTick();
        }
    }

    /// <summary>
    /// A test-only module that depends on the stockroom and whose system throws on the first tick, so a test
    /// can see what a claim about a later tick comes to when the run never reaches it.
    /// </summary>
    private sealed class BreakingModule : IModule
    {
        public const string Named = "failmod:breaks-the-stockroom";

        public NamespacedId Id { get; } = new(Named);

        public ModuleVersion Version => new(1, 0, 0);

        public IReadOnlyList<NamespacedId> DependsOn { get; } = [new NamespacedId(Stockroom)];

        public void Register(ModuleBuilder builder)
        {
            ArgumentNullException.ThrowIfNull(builder);

            builder.AddSystem(new SystemDeclaration(
                new NamespacedId("failmod:breaking"), SystemPhase.PostUpdate, new Breaking()));
        }

        private sealed class Breaking : ISystem
        {
            public void Run(in SystemContext context) =>
                throw new InvalidOperationException("the shelf gave way");
        }
    }
}
