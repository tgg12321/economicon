// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// A second pack reading the mod's own sim event in the tick it was published, through the one entry point a
/// host uses (goal.md, "A mod can use it"): the mod's shipped file of scripted orders with a watching pack
/// added to its module list, both handed in through the catalog. The watcher names the mod's event type by
/// its <c>pack:name</c> alone and knows nothing else about the mod, which is what one mod reacting to
/// another looks like until the mod loader exists (M6).
/// </summary>
public class TestModEventReadByAnotherPackTests
{
    private const int Ok = 0;

    // The lane the mod's scripted orders send crates down, which is not the one its own system fills.
    private const int LaneTheOrdersFill = 1;

    // What the accepted order sends down that lane; the second order asks for more than the lane has left
    // and the mod refuses it, so it publishes no event at all.
    private const long CratesTheDeskTakes = 4;

    private const string OneThread = "1";

    // The module list of the shipped file, and the same list with the watching pack after the mod.
    private const string TheModsModuleAlone = "[{ \"id\": \"testmod:dispatch-desk\", \"version\": \"1.0.0\" }]";
    private const string TheModAndTheWatcher =
        "[{ \"id\": \"testmod:dispatch-desk\", \"version\": \"1.0.0\" },"
        + " { \"id\": \"watcher:crates\", \"version\": \"1.0.0\" }]";

    private static readonly DateTimeOffset Now = new(2026, 12, 17, 9, 0, 0, TimeSpan.Zero);

    private readonly List<(long Tick, Dispatched Dispatch)> _seen = [];

    private RunsFolder _runs = null!;
    private ScenarioFolder _scenarios = null!;

    /// <summary>The file the mod ships, as it is published beside the mod's assembly.</summary>
    private static string TheScenarioTheModShips =>
        Path.Combine(AppContext.BaseDirectory, "testmod", "scenarios", "dispatch.json");

    [SetUp]
    public void MakeTheFolders()
    {
        _runs = RunsFolder.Create();
        _scenarios = ScenarioFolder.Create();
        _seen.Clear();
    }

    [TearDown]
    public void RemoveTheFolders()
    {
        _runs.Dispose();
        _scenarios.Dispose();
    }

    /// <summary>
    /// Every dispatch the run published, as the watching pack read it: the crates the mod's own system sends
    /// down its own lane each of the four ticks, and the accepted order's crates in the tick it was applied
    /// in, before that tick's own delivery. The refused order leaves nothing behind.
    /// </summary>
    [Test]
    public void Run_WithTheModsOrdersAndAPackWatchingThem_GivesThatPackEveryDispatchInTheTickItWasPublished()
    {
        var exitCode = RunTheModsScenarioWithTheWatcher(out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(JsonDocument.Parse(output).RootElement.GetProperty("pass").GetBoolean(), Is.True);
            Assert.That(_seen, Is.EqualTo(TheDispatchesOfTheRun));
        });
    }

    private static (long Tick, Dispatched Dispatch)[] TheDispatchesOfTheRun =>
    [
        TheModsOwnDelivery(0),
        (1, new Dispatched(LaneTheOrdersFill, CratesTheDeskTakes)),
        TheModsOwnDelivery(1),
        TheModsOwnDelivery(2),
        TheModsOwnDelivery(3),
    ];

    private static (long Tick, Dispatched Dispatch) TheModsOwnDelivery(long tick) =>
        (tick, new Dispatched(DispatchModule.LaneTheModFills, DispatchModule.CratesATickByDefault));

    private int RunTheModsScenarioWithTheWatcher(out string output, out string error)
    {
        var watched = _scenarios.Write(
            File.ReadAllText(TheScenarioTheModShips)
                .Replace(TheModsModuleAlone, TheModAndTheWatcher, StringComparison.Ordinal));
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(
            ["run", watched, "--runs", _runs.Path, "--threads", OneThread, "--json"],
            written,
            problems,
            new FakeClock(Now),
            new ModuleCatalog(() => new DispatchModule(), () => new CrateWatchModule(_seen)));
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }
}
