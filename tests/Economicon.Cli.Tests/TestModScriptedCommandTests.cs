// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Persistence;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// A mod's own orders scripted in a scenario file of its own (work/m2-play-sessions/goal.md, A mod can use
/// it): <c>testmods/TestMod</c> ships a file that gives its dispatch desk orders from two player slots, one
/// the mod's validation takes and one it refuses, naming its command type by the <c>pack:name</c> it
/// registered and writing its payload as the bytes of its own input. Nothing but the public API of
/// Economicon.Core and Economicon.Sim went into the mod, and no engine file names it: the run goes through
/// the one entry point a host uses, with the mod's module handed in through the catalog.
/// </summary>
public class TestModScriptedCommandTests
{
    private const int Ok = 0;

    // The lane the mod's scripted orders send crates down, which is not the one its own system fills.
    private const int LaneTheOrdersFill = 1;

    // What the accepted order sends down that lane, and what the refused one asks for on top of it: the
    // lane holds ten crates, so the second order is over what is left and the mod refuses it.
    private const long CratesTheDeskTakes = 4;
    private const long CratesTooMany = DispatchModule.CratesALaneHolds - CratesTheDeskTakes + 1;

    // The claim of the shipped file about the crates the accepted order sent down its lane.
    private const long TickTheAcceptedOrderIsAppliedIn = 1;

    // The mod's scenario splits no work, so the run is given the one thread that calls it.
    private const string OneThread = "1";

    private static readonly DateTimeOffset Now = new(2026, 12, 11, 11, 0, 0, TimeSpan.Zero);

    // The one module the mod's file names, which the catalog a host hands in must have at that version.
    private static readonly string[] TheModsDispatchModule = ["testmod:dispatch-desk"];

    // The order the mod's own validation refused, with the mod's own command type and its own reason.
    private static readonly string[] TheRefusedDispatch =
        [$"tick 2 slot 1 sequence 0 {DispatchModule.Dispatch} {DispatchModule.LaneFull}"];

    // Both orders as the run's own record holds them: the ticks the session targeted, the sequence numbers
    // it gave each slot, the mod's command type and the mod's own payload bytes, the refused one included.
    private static readonly string[] BothDispatches =
    [
        $"tick 1 slot 0 sequence 0 {DispatchModule.Dispatch} {PayloadOf(LaneTheOrdersFill, CratesTheDeskTakes)}",
        $"tick 2 slot 1 sequence 0 {DispatchModule.Dispatch} {PayloadOf(LaneTheOrdersFill, CratesTooMany)}",
    ];

    private RunsFolder _runs = null!;

    /// <summary>The file the mod ships, as it is published beside the mod's assembly.</summary>
    private static string TheScenarioTheModShips =>
        Path.Combine(AppContext.BaseDirectory, "testmod", "scenarios", "dispatch.json");

    // The mod's dispatch desk alone, as a host hands a mod's module in until the mod loader exists (M6).
    private static ModuleCatalog TheMod => new(() => new DispatchModule());

    [SetUp]
    public void MakeTheFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheFolder() => _runs.Dispose();

    // The file names the mod's own module and its own slots, so a host that holds the mod can build the
    // world the file describes without knowing anything else about the mod.
    [Test]
    public void TheModsScenarioOfItsOwnOrders_NamesTheModsModuleAndTwoPlayerSlots()
    {
        var scenario = ScenarioFile.ReadFrom(TheScenarioTheModShips);

        var modules = TheMod.Build(scenario);

        Assert.Multiple(() =>
        {
            Assert.That(modules.Select(module => module.Id.ToString()), Is.EqualTo(TheModsDispatchModule));
            Assert.That(scenario.Slots, Is.EqualTo(2));
        });
    }

    /// <summary>
    /// The mod's file as it is shipped: every claim holds and the run exits on the code the owner checks it
    /// by. The order the mod refused is play and not a broken run.
    /// </summary>
    [Test]
    public void Run_WithTheModsScenarioOfItsOwnOrders_ExitsZeroAndPasses()
    {
        var exitCode = RunTheModsScenario(out var output, out var error, out _);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(JsonDocument.Parse(output).RootElement.GetProperty("pass").GetBoolean(), Is.True);
        });
    }

    // The claim about the value the accepted order changed: the mod's store holds what the mod's action put
    // there, in the tick the session's turn delay pointed the order at.
    [Test]
    public void Run_WithTheModsScenarioOfItsOwnOrders_PassesTheClaimOnWhatTheAcceptedOrderChanged()
    {
        RunTheModsScenario(out _, out var error, out var run);

        var claim = TheClaimOf(run, $"{DispatchModule.Desk}/{LaneTheOrdersFill}/{DispatchModule.CratesColumn}");

        Assert.Multiple(() =>
        {
            Assert.That(error, Is.Empty);
            Assert.That(claim.GetProperty("pass").GetBoolean(), Is.True);
            Assert.That(claim.GetProperty("actual").GetInt64(), Is.EqualTo(CratesTheDeskTakes));
            Assert.That(claim.GetProperty("tick").GetInt64(), Is.EqualTo(TickTheAcceptedOrderIsAppliedIn));
        });
    }

    // The order the mod refused, in the report under the mod's own command type and the mod's own reason:
    // nothing of the engine knows either name.
    [Test]
    public void Run_WithTheModsScenarioOfItsOwnOrders_ListsTheRefusedOrderWithTheModsOwnCommandType()
    {
        RunTheModsScenario(out _, out var error, out var run);
        var commands = TheReportOf(run).GetProperty("commands");

        Assert.Multiple(() =>
        {
            Assert.That(error, Is.Empty);
            Assert.That(commands.GetProperty("submitted").GetInt64(), Is.EqualTo(2));
            Assert.That(commands.GetProperty("applied").GetInt64(), Is.EqualTo(1));
            Assert.That(commands.GetProperty("rejected").GetInt64(), Is.EqualTo(1));
            Assert.That(RefusedIn(TheReportOf(run)), Is.EqualTo(TheRefusedDispatch));
        });
    }

    // The run's own record of its orders holds both of the mod's, the refused one included, with the mod's
    // payload bytes whole: a replay of the run reads the mod's orders back without the mod's own file.
    [Test]
    public void Run_WithTheModsScenarioOfItsOwnOrders_RecordsBothOrdersInTheRunsCommandLog()
    {
        RunTheModsScenario(out _, out var error, out var run);

        Assert.That(error, Is.Empty);
        Assert.That(TheCommandLogOf(run), Is.EqualTo(BothDispatches));
    }

    // The bytes of one dispatch as the mod's file writes them: the lane then the crates, which is what the
    // reader the build generated into the mod's own input type reads (questions.md, A5).
    private static string PayloadOf(int lane, long crates)
    {
        var bytes = new byte[Dispatch.ByteCount];
        BitConverter.TryWriteBytes(bytes.AsSpan(), lane);
        BitConverter.TryWriteBytes(bytes.AsSpan(sizeof(int)), crates);
        return Convert.ToHexString(bytes);
    }

    private static JsonElement TheReportOf(string folder) =>
        JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, "report.json"))).RootElement;

    private static JsonElement TheClaimOf(string folder, string selector) =>
        TheReportOf(folder).GetProperty("assertions").EnumerateArray()
            .Single(claim => string.Equals(
                claim.GetProperty("select").GetString(), selector, StringComparison.Ordinal)
                && claim.GetProperty("tick").GetInt64() == TickTheAcceptedOrderIsAppliedIn);

    private static string[] RefusedIn(JsonElement report) =>
    [
        .. report.GetProperty("rejectedCommands").EnumerateArray().Select(refused => string.Create(
            CultureInfo.InvariantCulture,
            $"tick {refused.GetProperty("tick").GetInt64()} slot {refused.GetProperty("slot").GetInt32()} "
            + $"sequence {refused.GetProperty("sequence").GetInt64()} {refused.GetProperty("type").GetString()} "
            + $"{refused.GetProperty("reason").GetString()}")),
    ];

    private static string[] TheCommandLogOf(string folder)
    {
        var log = new CommandLogReader(File.ReadAllBytes(Path.Combine(folder, "commands.ecmd")));
        var recorded = new List<string>();
        while (log.TryReadNext(out var command))
        {
            recorded.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"tick {command.TargetTick} slot {command.PlayerSlot} sequence {command.Sequence} "
                + $"{command.Type} {Convert.ToHexString(command.Payload)}"));
        }

        return [.. recorded];
    }

    private int RunTheModsScenario(out string output, out string error, out string folder)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(
            ["run", TheScenarioTheModShips, "--runs", _runs.Path, "--threads", OneThread, "--json"],
            written,
            problems,
            new FakeClock(Now),
            TheMod);
        output = written.ToString();
        error = problems.ToString();
        folder = JsonDocument.Parse(output).RootElement.GetProperty("folder").GetString()!;
        return exitCode;
    }
}
