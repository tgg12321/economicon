// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The <c>idle-mod</c> scenario the engine ships: the game's own pack with a second pack over it that adds,
/// replaces, patches and removes content. A run of it proves a mod changes what the shipped binary plays
/// without a line of the game's code: the good the mod adds is made and sold, the one it removes is nowhere
/// in the run, and the workshop whose cost curve it patched charges what the patch says.
/// </summary>
public class IdleGameModScenarioTests
{
    private const int Ok = 0;

    // The one module the file names: the game's own, which the mod adds nothing to.
    private static readonly string[] TheIdleGame = ["idle:game"];

    // The two pack folders the file names, by the folder each pack sits in beside the binary.
    private static readonly string[] TheGamesPackThenTheMod = ["IdleGame", "IdleGameMod"];

    // Every good the run holds stock of: the two the game keeps, and the one the mod adds. The good the mod
    // removes has no metric here, which is how a removed good shows in a run at all.
    private static readonly string[] TheGoodsOfTheModdedGame =
    [
        "idle:stock.idle.mod.gem", "idle:stock.idle.ore", "idle:stock.idle.plate",
    ];

    // What the mod's patch makes the fourth workshop of the pressworks cost: a base of 60 doubling with each
    // one standing, where the game's own pack charges a base of 150 growing by a sixth.
    private const int TheFourthPressworksCosts = 480;

    private RunsFolder _runs = null!;

    /// <summary>The shipped file, as it is published beside the binary.</summary>
    private static string Path => System.IO.Path.Combine(AppContext.BaseDirectory, "scenarios", "idle-mod.json");

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    [Test]
    public void TheShippedIdleModScenario_NamesTheGamesPackAndTheModOverIt_AndNoModuleOfItsOwn()
    {
        var scenario = ScenarioFile.ReadFrom(Path);

        var modules = ModuleCatalog.OfTheEngine.Build(scenario);

        Assert.Multiple(() =>
        {
            Assert.That(scenario.Name.ToString(), Is.EqualTo("idle:play-the-mod"));
            Assert.That(ModuleIdsOf(modules), Is.EqualTo(TheIdleGame));
            Assert.That(
                scenario.Packs.Select(pack => System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(pack))),
                Is.EqualTo(TheGamesPackThenTheMod));
        });
    }

    [Test]
    public void Run_OnTheShippedIdleModScenario_PlaysTheGoodTheModAdds_WithoutTheOneItRemoves()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["run", Path, "--runs", _runs.Path], output, error, TimeProvider.System, ModuleCatalog.OfTheEngine);

        var report = JsonDocument.Parse(
            File.ReadAllBytes(System.IO.Path.Combine(_runs.Runs()[0], "report.json"))).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error.ToString()), Is.EqualTo((Ok, string.Empty)));
            Assert.That(output.ToString(), Does.Contain("World built from 2 packs: idle 1.0.0, idle.mod 1.0.0"));

            // Every scripted command was taken, so the claims below are about a game that was really played.
            var commands = report.GetProperty("commands");
            Assert.That(commands.GetProperty("rejected").GetInt32(), Is.Zero);
            Assert.That(
                commands.GetProperty("applied").GetInt32(),
                Is.EqualTo(commands.GetProperty("submitted").GetInt32()));

            // The claims the file makes about the world it ends with: what each workshop kind stands at, what
            // its next one costs, how long its recipe runs and how much it makes, which upgrade was bought,
            // and what selling the added good has earned.
            var claims = report.GetProperty("assertions").EnumerateArray().ToArray();
            Assert.That(claims, Is.Not.Empty);
            Assert.That(claims.Select(claim => claim.GetProperty("pass").GetBoolean()), Is.All.True);
            Assert.That(ClaimedValue(claims, "idle:kinds/0/1"), Is.EqualTo(TheFourthPressworksCosts));

            // The added good was made and sold: the run earned coins for units of it, over and over, from
            // the workshop kind the mod adds working the recipe the mod adds.
            Assert.That(ClaimedValue(claims, "idle:sales/1/0"), Is.Positive);
            Assert.That(ClaimedValue(claims, "idle:sales/1/1"), Is.Positive);

            // The stock the run held: one row per good of the modded game, the added one among them and the
            // removed one nowhere, so nothing of the removed good was made, sold or held.
            Assert.That(StockMetricNames(report), Is.EqualTo(TheGoodsOfTheModdedGame));
        });
    }

    private static long ClaimedValue(JsonElement[] claims, string select) =>
        claims.Single(claim => string.Equals(claim.GetProperty("select").GetString(), select, StringComparison.Ordinal))
            .GetProperty("actual").GetInt64();

    private static string[] StockMetricNames(JsonElement report) =>
    [
        .. report.GetProperty("metrics").EnumerateArray()
            .Select(metric => metric.GetProperty("name").GetString()!)
            .Where(name => name.StartsWith("idle:stock.", StringComparison.Ordinal)),
    ];

    private static string[] ModuleIdsOf(IModule[] modules) => [.. modules.Select(module => module.Id.ToString())];
}
