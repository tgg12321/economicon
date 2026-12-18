// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using NUnit.Framework;
using SampleBasePack;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// A mod's own values inside a running world (goal.md, "A module can expose values"): one of the stand-in
/// mod's modules registers a value a rule may read and a value a rule may write, and a rule written in that
/// mod's pack data reads the first and writes the second over every row. Everything here goes through the
/// public API of Economicon.Core, Economicon.Sim and Economicon.Content alone, and no engine file names the
/// mod.
/// </summary>
public class TestModRuleValuesTests
{
    private const int Ok = 0;

    /// <summary>What the mod's pack writes as the price of each widget, which is the value its rule reads.</summary>
    private const string FirstWidgetsPrice = "0.5";
    private const string SecondWidgetsPrice = "1.5";

    /// <summary>Twice each of those: what the rule in the pack's data writes into the value it may write.</summary>
    private const string FirstWidgetsTakings = "1.0";
    private const string SecondWidgetsTakings = "3.0";

    /// <summary>What that value holds where no rule writes it: the zero its column was made with.</summary>
    private const string NoTakings = "0.0";

    /// <summary>The rule the mod's pack data writes, naming both of the values the mod's module registered.</summary>
    private const string TheRule = """
        "effects": [
                      { "target": "testmod.takings", "kind": "set", "value": "testmod.price * 2.0" }
                    ],
        """;

    private static readonly DateTimeOffset Now = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    // The bug this catches: a value a mod's module registers that a rule in data cannot reach - read from
    // nothing, or written nowhere the mod can see - which would leave every rule the mod ships doing nothing
    // while the load stayed green.
    [Test]
    public void Run_WithAScenarioNamingTheModsPack_AppliesTheRuleItWroteOverTheValuesItsModuleRegistered()
    {
        using var packs = PackFolder.Create();
        using var scenarios = ScenarioFolder.Create();
        var path = scenarios.Write(TillScenario(
            Both(BasePack.Folder, ModsPack(packs, TheRule)), FirstWidgetsTakings, SecondWidgetsTakings));

        var exitCode = RunScenario(path, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(output, Does.Contain("Pass."));
        });
    }

    // The other side of the same claim: the same pack without that rule leaves the written value at zero, so
    // what the run above read came from the rule and not from the column or the price beside it.
    [Test]
    public void Run_WithAScenarioNamingThatPackWithoutTheRule_LeavesTheValueARuleWouldWrite()
    {
        using var packs = PackFolder.Create();
        using var scenarios = ScenarioFolder.Create();
        var path = scenarios.Write(TillScenario(
            Both(BasePack.Folder, ModsPack(packs, rule: "")), NoTakings, NoTakings));

        var exitCode = RunScenario(path, out _, out var error);

        Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
    }

    /// <summary>
    /// The mod's own pack: two widgets of its def type, each priced, with <paramref name="rule"/> written on
    /// the first of them as a modder writes a rule - on a def of their own, naming values of a module.
    /// </summary>
    private static string ModsPack(PackFolder packs, string rule) =>
        packs.Pack(
            "testmod",
            PackFolder.Manifest("testmod", dependencies: "sample"),
            ("defs/widgets.json", $$"""
                [
                  {
                    "type": "{{WidgetPack.WidgetType}}",
                    "id": "{{WidgetPack.FirstWidget}}",
                    "batch": 7,
                    "price": {{FirstWidgetsPrice}},
                    "sold": false,
                    "name": "the first widget",
                    "madeIn": "sample:thing-002",
                    "trail": [1, 2],
                    {{rule}}
                    "grade": { "weight": 0.25, "limit": 4 }
                  },
                  {
                    "type": "{{WidgetPack.WidgetType}}",
                    "id": "{{WidgetPack.SecondWidget}}",
                    "batch": 5,
                    "price": {{SecondWidgetsPrice}},
                    "sold": true,
                    "name": "the second widget",
                    "madeIn": "sample:thing-001",
                    "trail": [3],
                    "grade": { "weight": 0.75, "limit": 8 }
                  }
                ]
                """));

    // The packs of a scenario file, where the separators of this machine are not the escape JSON reads a
    // backslash as.
    private static string Both(params string[] packs) =>
        string.Join(", ", packs.Select(pack => FormattableString.Invariant($"\"{pack.Replace('\\', '/')}\"")));

    private static string TillScenario(string packs, string firstTakings, string secondTakings) =>
        $$"""
        {
          "formatVersion": 3,
          "name": "test:till",
          "packs": [{{packs}}],
          "modules": [
            { "id": "sample:base", "version": "1.0.0" },
            { "id": "testmod:widgets", "version": "1.0.0" },
            { "id": "{{TillModule.Named}}", "version": "1.0.0" },
            { "id": "engine:defs", "version": "1.0.0" }
          ],
          "seed": 5,
          "ticks": 2,
          "assertions": [
            { "select": "{{TillModule.Till}}/0/{{TillModule.PriceColumn}}", "expected": {{FirstWidgetsPrice}} },
            { "select": "{{TillModule.Till}}/1/{{TillModule.PriceColumn}}", "expected": {{SecondWidgetsPrice}} },
            { "select": "{{TillModule.Till}}/0/{{TillModule.TakingsColumn}}", "expected": {{firstTakings}} },
            { "select": "{{TillModule.Till}}/1/{{TillModule.TakingsColumn}}", "expected": {{secondTakings}} }
          ]
        }
        """;

    private int RunScenario(string path, out string output, out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var catalog = new ModuleCatalog(
            [
                () => new SampleModule(),
                () => new WidgetModule(),
                () => new TillModule(),
                () => new EngineDefsModule(),
            ]);
        var exitCode = Program.Run(
            ["run", path, "--runs", _runs.Path, "--threads", "1"],
            written,
            problems,
            new FakeClock(Now),
            catalog);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }
}
