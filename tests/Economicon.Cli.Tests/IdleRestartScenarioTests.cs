// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The <c>idle-restart</c> scenario the engine ships: the one shipped file that plays a game, from an empty
/// start through a restart, with every command a player has. A run of it proves the shipped binary plays the
/// idle game's own pack and that its report carries what a player watches, over time.
/// </summary>
public class IdleRestartScenarioTests
{
    private const int Ok = 0;

    // The coins the restart's def asks a run to have earned before it may be started over.
    private const int TheRestartThreshold = 250;

    // The one module the file names: the game's own, which registers every def type its pack holds.
    private static readonly string[] TheIdleGame = ["idle:game"];

    // The pack folder the file names, by its own name beside the binary.
    private static readonly string[] TheGamesPack = ["pack"];

    // Buying a workshop, buying an upgrade, selling by hand, switching auto-sell and starting over: the five
    // commands the goal names, in the order the claim reads them.
    private static readonly string[] EveryPlayerCommand =
    [
        "idle:buy-upgrade", "idle:buy-workshop", "idle:restart", "idle:sell", "idle:switch-auto-sell",
    ];

    // The goods the game ships, each of which the stockroom holds at some point of the run.
    private static readonly string[] TheGoods = ["ore", "plate", "tool"];

    private RunsFolder _runs = null!;

    /// <summary>The shipped file, as it is published beside the binary.</summary>
    private static string Path =>
        System.IO.Path.Combine(AppContext.BaseDirectory, "scenarios", "idle-restart.json");

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    [Test]
    public void TheShippedIdleRestartScenario_NamesTheGamesPack_AndScriptsEveryCommandAPlayerHas()
    {
        var scenario = ScenarioFile.ReadFrom(Path);

        var modules = ModuleCatalog.OfTheEngine.Build(scenario);

        Assert.Multiple(() =>
        {
            Assert.That(scenario.Name.ToString(), Is.EqualTo("idle:restart-run"));
            Assert.That(ModuleIdsOf(modules), Is.EqualTo(TheIdleGame));
            Assert.That(scenario.Packs.Select(System.IO.Path.GetFileName), Is.EqualTo(TheGamesPack));
            Assert.That(
                scenario.Commands.Select(command => command.Type.ToString()).Distinct(StringComparer.Ordinal)
                    .Order(StringComparer.Ordinal),
                Is.EqualTo(EveryPlayerCommand));
        });
    }

    [Test]
    public void Run_OnTheShippedIdleRestartScenario_StartsTheRunOver_AndReportsCoinsStockAndWorkshopsOverTime()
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
            Assert.That(output.ToString(), Does.Contain("World built from 1 pack: idle 1.0.0"));

            // Every scripted command was taken: a refused one would mean the script no longer plays the game
            // it was written for, whatever the claims below still hold.
            var commands = report.GetProperty("commands");
            Assert.That(commands.GetProperty("rejected").GetInt32(), Is.Zero);
            Assert.That(commands.GetProperty("applied").GetInt32(), Is.EqualTo(commands.GetProperty("submitted").GetInt32()));

            // The claims the file makes about the world it ends with: the restart was taken, on the tick it
            // names, and the run it started carries the bonus while the upgrades and workshops of the run it
            // ended are gone.
            var claims = report.GetProperty("assertions").EnumerateArray().ToArray();
            Assert.That(claims, Is.Not.Empty);
            Assert.That(claims.Select(claim => claim.GetProperty("pass").GetBoolean()), Is.All.True);

            // What a player watches, each over the whole run: coins earned past the threshold and spent back
            // down by the restart, every good held in the stockroom at some point, and a workshop founded and
            // then cleared away.
            Assert.That(Metric(report, "idle:coins").Greatest, Is.GreaterThanOrEqualTo(TheRestartThreshold));
            Assert.That(Metric(report, "idle:coins").Last, Is.LessThan(Metric(report, "idle:coins").Greatest));
            foreach (var good in TheGoods)
            {
                Assert.That(Metric(report, $"idle:stock.idle.{good}").Greatest, Is.Positive);
            }

            var standing = Metric(report, "idle:workshops.standing");
            Assert.That(standing.Greatest, Is.GreaterThan(standing.Least));
            Assert.That(standing.Last, Is.EqualTo(standing.Least));
        });
    }

    private static (long Last, long Least, long Greatest) Metric(JsonElement report, string name)
    {
        var metric = report.GetProperty("metrics").EnumerateArray()
            .Single(each => string.Equals(each.GetProperty("name").GetString(), name, StringComparison.Ordinal));
        return (metric.GetProperty("last").GetInt64(),
            metric.GetProperty("least").GetInt64(),
            metric.GetProperty("greatest").GetInt64());
    }

    private static string[] ModuleIdsOf(IModule[] modules) => [.. modules.Select(module => module.Id.ToString())];
}
