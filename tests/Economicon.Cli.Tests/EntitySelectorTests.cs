// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// A claim about one entity's component, named by the same selector a claim about a table's row is: the
/// <c>pack:name</c> of the store, an entity instead of a row, and a field. The claim is in
/// <c>report.json</c> like any other, and a selector naming a component, an entity or a field the world
/// cannot have is refused before a single tick runs (work/m2-run-reports/progress.md, T8).
/// </summary>
public class EntitySelectorTests
{
    private const int Ok = 0;
    private const int ScenarioFailed = 1;
    private const int UsageError = 2;

    // No scenario here splits its work, so each run is given the one thread that calls it rather than a pool
    // of the machine's cores (RunCommandTests says why).
    private const string OneThread = "1";

    private const int Ticks = 3;

    // The crates the test-only module stacks in the world's first tick, each an entity of its own archetype:
    // the world hands slots out from 0, and a slot handed out for the first time has reuse counter 1.
    private const string FirstCrate = "cratemod:crate/0#1/0";
    private const string FirstCratesTick = "cratemod:crate/0#1/1";
    private const string LastCrate = "cratemod:crate/2#1/0";

    private static readonly DateTimeOffset Now = new(2026, 12, 10, 20, 0, 0, TimeSpan.Zero);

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
    public void Run_WithAClaimOnAComponentFieldThatHolds_ExitsZero_AndTheReportHoldsTheClaim()
    {
        var exitCode = RunTheCrates(
            Claim(FirstCrate, CratesModule.CountOfTheFirstCrate + Ticks - 1), out var output, out var error);

        var claim = TheClaims()[0];
        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(claim.GetProperty("select").GetString(), Is.EqualTo(FirstCrate));
            Assert.That(claim.GetProperty("tick").GetInt64(), Is.EqualTo(Ticks - 1));
            Assert.That(
                claim.GetProperty("actual").GetInt64(),
                Is.EqualTo(CratesModule.CountOfTheFirstCrate + Ticks - 1));
            Assert.That(claim.GetProperty("pass").GetBoolean(), Is.True);
            Assert.That(output, Does.Contain("Pass"));
        });
    }

    [Test]
    public void Run_WithAClaimOnAComponentFieldThatDoesNotHold_ExitsOne_AndTheReportHoldsBothValues()
    {
        const int NoCrateHoldsThat = 99;

        var exitCode = RunTheCrates(Claim(FirstCrate, NoCrateHoldsThat), out var output, out _);

        var claim = TheClaims()[0];
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ScenarioFailed));
            Assert.That(claim.GetProperty("expected").GetInt64(), Is.EqualTo(NoCrateHoldsThat));
            Assert.That(
                claim.GetProperty("actual").GetInt64(),
                Is.EqualTo(CratesModule.CountOfTheFirstCrate + Ticks - 1));
            Assert.That(output, Does.Contain(FirstCrate).And.Contain("Fail"));
        });
    }

    // A field of a component is numbered as the value's own type declares its fields, so two fields of one
    // entity are two claims that read different numbers.
    [Test]
    public void Run_WithAClaimOnASecondFieldOfAComponent_ReadsThatFieldAndNotTheFirst()
    {
        var exitCode = RunTheCrates(
            Claim(FirstCrate, CratesModule.CountOfTheFirstCrate, tick: 0) + ","
            + Claim(FirstCratesTick, 0, tick: 0), out _, out var error);

        Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
    }

    // Each entity of one component is its own claim: two entities' values are read apart.
    [Test]
    public void Run_WithAClaimOnEachOfTwoEntities_ReadsEachEntitysOwnValue()
    {
        var exitCode = RunTheCrates(
            Claim(FirstCrate, CratesModule.CountOfTheFirstCrate, tick: 0) + ","
            + Claim(LastCrate, CratesModule.CountOfTheFirstCrate + CratesModule.Crates - 1, tick: 0),
            out _, out var error);

        Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
    }

    // Every part of an entity selector the world has to have, with one case for each: nothing is built on a
    // claim about state that can never be there, and the message names the selector and the part.
    [TestCase("nope:crate/0#1/0", "nope:crate", TestName = "Run_WithAClaimOnAComponentTheWorldHasNot_ExitsTwo")]
    [TestCase("cratemod:crate/0#0/0", "entity", "odd", TestName = "Run_WithAClaimOnAnEntityNoWorldCanHaveAlive_ExitsTwo")]
    [TestCase("cratemod:crate/0#1/2", "field", "2", TestName = "Run_WithAClaimOnAFieldTheComponentHasNot_ExitsTwo")]
    [TestCase("cratemod:floor/0#1/0", "cratemod:floor", "row", TestName = "Run_WithAnEntityNamedOnATableStore_ExitsTwo")]
    [TestCase("cratemod:crate/0/0", "cratemod:crate", "entity", TestName = "Run_WithARowNamedOnAComponent_ExitsTwo")]
    [TestCase("engine:entity-ids/0#1/0", "engine:entity-ids", "neither", TestName = "Run_WithAnEntityNamedOnAStoreThatIsNeitherKind_ExitsTwo")]
    [TestCase("cratemod:marked/0#1/1", "entity ID", "field 1", TestName = "Run_WithAClaimOnAComponentFieldHoldingAnEntityId_ExitsTwo")]
    [TestCase(
        "cratemod:marked/0#1/2", "content reference", "field 2",
        TestName = "Run_WithAClaimOnAComponentFieldHoldingAContentReference_ExitsTwo")]
    [TestCase(
        "cratemod:floor/0/1", "content reference", "field 1",
        TestName = "Run_WithAClaimOnATableColumnHoldingAContentReference_ExitsTwo")]
    public void Run_WithAnEntityClaimOnStateTheWorldCannotHave_ExitsTwo_NamingTheSelectorAndThePart(
        string selector, params string[] whatItMustSay)
    {
        var exitCode = RunTheCrates(Claim(selector, 1), out var output, out var error);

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

    [Test]
    public void Run_WithAnEntityClaimOnStateTheWorldCannotHave_LeavesNoReport()
    {
        RunTheCrates(Claim("nope:crate/0#1/0", 1), out _, out _);

        Assert.That(Directory.GetFiles(_runs.Runs()[0]).Select(Path.GetFileName), Does.Not.Contain("report.json"));
    }

    // Which entities a run has is what its ticks spawned, so an entity a world could hold but never spawned
    // is a claim with no value: the run reached the tick and the value was not there. It does not hold, and
    // the report says so without a value, as a claim about a tick an error never reached does.
    [Test]
    public void Run_WithAClaimOnAnEntityTheRunNeverSpawned_ExitsOne_AndTheReportHoldsNoValue()
    {
        var exitCode = RunTheCrates(Claim("cratemod:crate/7#1/0", 1), out var output, out _);

        var claim = TheClaims()[0];
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ScenarioFailed));
            Assert.That(claim.GetProperty("actual").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(claim.GetProperty("pass").GetBoolean(), Is.False);
            Assert.That(output, Does.Contain("cratemod:crate/7#1/0"));
        });
    }

    // What the goal asks of a mod: a module that is not the engine's, through the public API alone, claims a
    // value of its own component and the run holds.
    [Test]
    public void Run_WithAModsClaimOnItsOwnComponent_ExitsZero_AndTheReportHoldsTheClaim()
    {
        var path = _scenarios.Write(ScenarioOf(
            TheWorkbenchsId,
            Claim(TheFirstOrdersWidgets, TestMod.OrdersModule.OrdersPerTick - 2, tick: 0) + ","
            + Claim(TheFirstOrdersTick, 0, tick: 0)));

        var exitCode = RunTheVerb(path, TheWorkbench, out _, out var error);

        var claims = TheClaims();
        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(claims, Has.Length.EqualTo(2));
            Assert.That(claims.Select(claim => claim.GetProperty("pass").GetBoolean()), Has.All.True);
            Assert.That(claims[0].GetProperty("select").GetString(), Is.EqualTo(TheFirstOrdersWidgets));
        });
    }

    [Test]
    public void Run_WithAModsClaimOnItsOwnComponentThatDoesNotHold_ExitsOne()
    {
        var path = _scenarios.Write(ScenarioOf(TheWorkbenchsId, Claim(TheFirstOrdersWidgets, 99, tick: 0)));

        var exitCode = RunTheVerb(path, TheWorkbench, out _, out _);

        Assert.That(exitCode, Is.EqualTo(ScenarioFailed));
    }

    // The mod's first order asks for one widget, and carries the tick it was placed on in its second field.
    private const string TheFirstOrdersWidgets = "testmod:order/0#1/0";
    private const string TheFirstOrdersTick = "testmod:order/0#1/1";

    private static string TheWorkbenchsId => TestMod.OrdersModule.OrderId.Pack + ":workbench";

    private static ModuleCatalog TheCrates => new(() => new CratesModule());

    private static ModuleCatalog TheWorkbench => new(() => new TestMod.OrdersModule());

    private static string Claim(string selector, object expected) =>
        $$"""{ "select": "{{selector}}", "expected": {{expected}} }""";

    private static string Claim(string selector, object expected, int tick) =>
        $$"""{ "select": "{{selector}}", "expected": {{expected}}, "tick": {{tick}} }""";

    private static string ScenarioOf(string module, string claims) =>
        $$"""
        {
          "formatVersion": 2,
          "name": "test:entity-claims",
          "modules": [{ "id": "{{module}}", "version": "1.0.0" }],
          "seed": 7,
          "ticks": {{Ticks}},
          "settings": { "checkpointInterval": 2, "maximumEntities": 16 },
          "assertions": [{{claims}}]
        }
        """;

    private static JsonElement ReportIn(string folder) =>
        JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, "report.json"))).RootElement;

    private JsonElement[] TheClaims() =>
        [.. ReportIn(_runs.Runs()[0]).GetProperty("assertions").EnumerateArray()];

    private int RunTheCrates(string claims, out string output, out string error) =>
        RunTheVerb(_scenarios.Write(ScenarioOf(CratesModule.Named, claims)), TheCrates, out output, out error);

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
    /// A test-only module whose entities carry a component of two fields, beside a table store of its own so
    /// a selector that names an entity of a table and one that names a row of a component are both refused.
    /// No engine file names it: a test hands it in through the catalog, as a mod's module is handed in.
    /// </summary>
    private sealed class CratesModule : IModule
    {
        public const string Named = "cratemod:mod";

        /// <summary>What the first crate stacked holds, and one more for each crate after it.</summary>
        public const long CountOfTheFirstCrate = 10;

        /// <summary>How many crates the module's system stacks in the world's first tick.</summary>
        public const int Crates = 3;

        private static readonly NamespacedId CrateId = new("cratemod:crate");
        private static readonly NamespacedId FloorId = new("cratemod:floor");
        private static readonly NamespacedId MarkedId = new("cratemod:marked");

        public NamespacedId Id { get; } = new(Named);

        public ModuleVersion Version => new(1, 0, 0);

        public IReadOnlyList<NamespacedId> DependsOn => [];

        public void Register(ModuleBuilder builder)
        {
            ArgumentNullException.ThrowIfNull(builder);

            // Its second column holds a reference to content, which shows a claim cannot name a column
            // whose number is the run's own.
            var floor = builder.AddTableStore(FloorId, rowCount: 1, typeof(long), typeof(ContentRef));
            var crate = builder.AddComponent<Crate>(CrateId);

            // Registered and never spawned into: its second field is an entity ID, which is what shows a
            // claim cannot name a field whose value is not a number.
            builder.AddComponent<Marked>(MarkedId);
            var stacking = new Stacking(floor, crate, builder.AddArchetype(crate), builder.AddQuery(crate));
            builder.AddSystem(new SystemDeclaration(new NamespacedId("cratemod:stacking"), SystemPhase.Update, stacking)
            {
                Writes = [FloorId, CrateId],
            });
        }

        // The first tick stacks the crates; every tick after it puts one more in each crate standing, so a
        // claim about a tick of its own reads another number.
        private sealed class Stacking(
            TableStore floor, Component<Crate> crate, Archetype crates, EntityQuery stacked) : ISystem
        {
            public void Run(in SystemContext context)
            {
                floor.Write<long>(0)[0] = context.Tick;
                if (context.Tick == 0)
                {
                    for (var number = 0; number < Crates; number++)
                    {
                        context.Spawn(crates).Set(crate, new Crate(CountOfTheFirstCrate + number, context.Tick));
                    }

                    return;
                }

                foreach (var rows in stacked)
                {
                    var counts = crate.Write(rows);
                    for (var row = 0; row < counts.Length; row++)
                    {
                        counts[row] = counts[row] with { Count = counts[row].Count + 1 };
                    }
                }
            }
        }
    }
}
