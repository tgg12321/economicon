// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Persistence;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// A scenario file's own orders: each gives a player slot, the tick it is submitted after, its command type
/// and its payload bytes, and the run submits it to the session the world is played inside, which hands it
/// the slot's next sequence number and the tick the turn delay points at
/// (work/m2-play-sessions/goal.md, Scripted commands). What the file alone cannot be right about - a type
/// the run's modules do not register, a slot the scenario has not, a target tick past the run, bytes that
/// are not the type's input - is refused before any tick runs. An order the game's own checks refuse does
/// not fail the run: it is counted and listed in the report.
/// </summary>
public class ScriptedCommandTests
{
    private const int Ok = 0;
    private const int UsageError = 2;

    private const int Ticks = 4;

    // No scenario here splits its work, so each run is given the one thread that calls it.
    private const string OneThread = "1";

    // The lane the scripted orders send crates down, which is not the one the mod's own system fills.
    private const int Lane = 1;

    private const long Crates = 3;

    // The payload bytes an order of the payload-byte test carries: the most one command of a session may
    // carry, so the fewest orders reach the limit.
    private const int PayloadBytes = Economicon.Session.PlaySessionBuilder.DefaultCommandPayloadByteLimit;

    private static readonly DateTimeOffset Now = new(2026, 12, 11, 9, 0, 0, TimeSpan.Zero);

    // What the report says of two slots' orders, in slot order, when every one of them was applied.
    private static readonly string[] TwoSlotsOrdersAllApplied =
        ["0: 2 submitted, 2 applied, 0 rejected", "1: 1 submitted, 1 applied, 0 rejected"];

    // One order of slot 0, which the mod's own validation refused.
    private static readonly string[] OneOrderRefused = ["0: 1 submitted, 0 applied, 1 rejected"];

    private static readonly string[] TheRefusedDispatch =
        ["tick 1 slot 0 sequence 0 testmod:dispatch testmod:lane-full"];

    // The two orders the session gathered, in the ticks they were applied in and with the sequence numbers
    // the session gave them.
    private static readonly string[] TheTwoDispatches =
    [
        "tick 1 slot 0 sequence 0 testmod:dispatch",
        "tick 2 slot 0 sequence 1 testmod:dispatch",
    ];

    private RunsFolder _runs = null!;
    private ScenarioFolder _scenarios = null!;

    [Test]
    public void Run_WithAScriptedReloadCommand_RefusesItBeforeCreatingARecording()
    {
        var scenario = TheDeskWith(
            """{ "slot": 0, "afterTick": 0, "type": "engine:reload-content", "payload": "0100000000000000EFBEADDEEFBEADDE" }""");

        var exitCode = Run(scenario, out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain("commands[0].type").And.Contain("only the host may submit"));
            Assert.That(_runs.Runs(), Is.Empty);
        });
    }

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

    /// <summary>
    /// The turn delay of a run is one tick, so an order submitted after tick 1 is applied in tick 2 and in
    /// no earlier tick: the scenario's own claims say so, at the tick before and at the tick itself. The bug
    /// this catches is an order handed to the world for the tick it was written against.
    /// </summary>
    [Test]
    public void Run_WithAScriptedCommand_AppliesItInTheTickAfterTheOneItWasSubmittedAfter()
    {
        var scenario = TheDeskWith(
            Dispatching(slot: 0, afterTick: 1, Lane, Crates),
            claims: """
                { "select": "testmod:desk/1/0", "expected": 0, "tick": 1 },
                { "select": "testmod:desk/1/0", "expected": 3, "tick": 2 }
                """);

        var exitCode = Run(scenario, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(output, Does.Contain("Pass"));
        });
    }

    // Each slot's orders carry that slot's own sequence numbers, which is what the world's queue orders a
    // tick's commands by: the report counts what each slot submitted and what was applied.
    [Test]
    public void Run_WithScriptedCommandsOfTwoSlots_CountsEachSlotsOrdersOnItsOwn()
    {
        var scenario = TheDeskWith(
            string.Join(",\n", [
                Dispatching(slot: 0, afterTick: 0, Lane, Crates),
                Dispatching(slot: 0, afterTick: 0, Lane, Crates),
                Dispatching(slot: 1, afterTick: 1, Lane: 2, Crates),
            ]),
            slots: 2);

        var exitCode = Run(scenario, out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(SlotCountsOf(TheReport()), Is.EqualTo(TwoSlotsOrdersAllApplied));
        });
    }

    /// <summary>
    /// An order the game's own checks refuse is part of play, not a broken run: every tick still runs, the
    /// run passes, and the report says which order was refused and why, with the mod's own reason. The bug
    /// this catches is a refused order failing a run, which would make a scenario of a rejected order
    /// impossible to write.
    /// </summary>
    [Test]
    public void Run_WithACommandTheGamesChecksRefuse_ExitsZero_AndListsItInTheReport()
    {
        var scenario = TheDeskWith(
            Dispatching(slot: 0, afterTick: 0, Lane, DispatchModule.CratesALaneHolds + 1));

        var exitCode = Run(scenario, out _, out var error);
        var report = TheReport();

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(report.GetProperty("scenario").GetProperty("ticks").GetInt32(), Is.EqualTo(Ticks));
            Assert.That(SlotCountsOf(report), Is.EqualTo(OneOrderRefused));
            Assert.That(RefusedIn(report), Is.EqualTo(TheRefusedDispatch));
        });
    }

    // Bounded, as every list a run writes is (.claude/rules/visibility.md): the report lists a page of the
    // refused orders and says how many there were in all.
    [Test]
    public void Report_OfMoreRefusedCommandsThanTheLimit_ListsTheLimitAndSaysHowManyThereWere()
    {
        var tooMany = new string[CommandTally.DefaultRejectedLimit + 2];
        for (var i = 0; i < tooMany.Length; i++)
        {
            tooMany[i] = Dispatching(slot: 0, afterTick: 0, Lane, DispatchModule.CratesALaneHolds + 1);
        }

        Run(TheDeskWith(string.Join(",\n", tooMany)), out _, out var error);
        var commands = TheReport().GetProperty("commands");

        Assert.Multiple(() =>
        {
            Assert.That(error, Is.Empty);
            Assert.That(commands.GetProperty("rejected").GetInt32(), Is.EqualTo(tooMany.Length));
            Assert.That(
                commands.GetProperty("rejectedListed").GetInt32(),
                Is.EqualTo(CommandTally.DefaultRejectedLimit));
            Assert.That(
                TheReport().GetProperty("rejectedCommands").GetArrayLength(),
                Is.EqualTo(CommandTally.DefaultRejectedLimit));
        });
    }

    [Test]
    public void Run_WithScriptedCommands_CarriesTheirCountsInTheJsonSummary()
    {
        var scenario = TheDeskWith(string.Join(",\n", [
            Dispatching(slot: 0, afterTick: 0, Lane, Crates),
            Dispatching(slot: 0, afterTick: 1, Lane, DispatchModule.CratesALaneHolds + 1),
        ]));

        Run(scenario, out var output, out var error, "--json");
        var commands = JsonDocument.Parse(output).RootElement.GetProperty("commands");

        Assert.Multiple(() =>
        {
            Assert.That(error, Is.Empty);
            Assert.That(commands.GetProperty("submitted").GetInt64(), Is.EqualTo(2));
            Assert.That(commands.GetProperty("applied").GetInt64(), Is.EqualTo(1));
            Assert.That(commands.GetProperty("rejected").GetInt64(), Is.EqualTo(1));
        });
    }

    // The record of orders holds what the session gathered, refused orders among them, so a replay of the
    // run reads the same commands the run applied.
    [Test]
    public void Run_WithScriptedCommands_RecordsThemInTheRunsCommandLog()
    {
        var scenario = TheDeskWith(string.Join(",\n", [
            Dispatching(slot: 0, afterTick: 0, Lane, Crates),
            Dispatching(slot: 0, afterTick: 1, Lane, DispatchModule.CratesALaneHolds + 1),
        ]));

        Run(scenario, out _, out var error);

        Assert.That(error, Is.Empty);
        Assert.That(TheCommandLog(), Is.EqualTo(TheTwoDispatches));
    }

    /// <summary>
    /// Which orders a run refuses, and why, is the simulation's answer and not the machine's: two runs of
    /// one scenario say the same thing, down to the sequence numbers and the reasons. The bug this catches
    /// is a refusal that depends on when an order reached the session rather than on what the world held.
    /// </summary>
    [Test]
    public void Run_TwiceOfAScenarioWithOrders_RefusesTheSameOnesForTheSameReasons()
    {
        var scenario = _scenarios.Write(TheDeskWith(string.Join(",\n", [
            Dispatching(slot: 0, afterTick: 0, Lane, Crates),
            Dispatching(slot: 0, afterTick: 1, Lane, DispatchModule.CratesALaneHolds + 1),
        ])));

        RunTheVerb(scenario, out _, out _);
        RunTheVerb(scenario, out _, out _);
        var runs = _runs.Runs();

        Assert.That(TheOrdersOf(runs[1]), Is.EqualTo(TheOrdersOf(runs[0])));
    }

    // The things a scripted order can be wrong about, each refused before any tick runs, naming the
    // order's own entry in the file and the part that is wrong.
    [TestCase(
        """{ "slot": 0, "afterTick": 0, "type": "testmod:nothing", "payload": "010000000300000000000000" }""",
        "commands[0]", "testmod:nothing", "testmod:dispatch",
        TestName = "Run_WithAScriptedCommandOfATypeTheModulesDoNotRegister_ExitsTwo")]
    [TestCase(
        """{ "slot": 0, "afterTick": 0, "type": "testmod:dispatch", "payload": "0100" }""",
        "commands[0]", "payload",
        TestName = "Run_WithAScriptedCommandWhosePayloadIsNotItsTypesInput_ExitsTwo")]
    [TestCase(
        """{ "slot": 0, "afterTick": 2147483647, "type": "testmod:dispatch", "payload": "010000000300000000000000" }""",
        "commands[0]", "afterTick", "2147483647",
        TestName = "Run_WithAScriptedCommandAfterTheLargestTick_ExitsTwo")]
    public void Run_WithAScriptedCommandTheWorldCannotTake_ExitsTwo_NamingTheEntryAndWhatIsWrong(
        string command, params string[] whatItMustSay)
    {
        var path = _scenarios.Write(TheDeskWith(command));

        var exitCode = RunTheVerb(path, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, output), Is.EqualTo((UsageError, string.Empty)));
            Assert.That(error, Does.Contain(path));
            foreach (var said in whatItMustSay)
            {
                Assert.That(error, Does.Contain(said));
            }
        });
    }

    /// <summary>
    /// A tick carries the orders its session's ordering peer and its world's command queue hold at once, and
    /// a file that puts more than that after one tick is refused when it is read, naming the order that goes
    /// over and the limit. The bug this catches is a run that crashes in the middle of a tick on the order
    /// that does not fit - an unhandled refusal out of the session, a stack trace for a shell to read, and a
    /// run folder left holding a report with no verdict in it (adversary round 1, finding 2).
    /// </summary>
    [Test]
    public void Run_WithMoreOrdersAfterOneTickThanATickCarries_ExitsTwo_NamingTheEntryAndTheLimit()
    {
        var overTheLimit = OnePlayerSession.OrdersOfOneTick + 1;
        var path = _scenarios.Write(TheDeskWith(Dispatches(overTheLimit, afterTick: 0)));

        var exitCode = RunTheVerb(path, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, output), Is.EqualTo((UsageError, string.Empty)));
            Assert.That(error, Does.Contain(path));
            Assert.That(error, Does.Contain($"commands[{OnePlayerSession.OrdersOfOneTick}]"));
            Assert.That(error, Does.Contain(Number(overTheLimit)));
            Assert.That(error, Does.Contain(Number(OnePlayerSession.OrdersOfOneTick)));
        });
    }

    // The payload bytes of one tick's orders are bounded as their count is, and by the same two things: the
    // order whose bytes go over is named with the limit.
    [Test]
    public void Run_WithMoreOrderPayloadBytesAfterOneTickThanATickCarries_ExitsTwo_NamingTheEntryAndTheLimit()
    {
        var ordersThatFit = OnePlayerSession.PayloadBytesOfOneTick / PayloadBytes;
        var orders = new string[ordersThatFit + 1];
        Array.Fill(orders, AnOrderOf(PayloadBytes));
        var path = _scenarios.Write(TheDeskWith(string.Join(",\n", orders)));

        var exitCode = RunTheVerb(path, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, output), Is.EqualTo((UsageError, string.Empty)));
            Assert.That(error, Does.Contain(path));
            Assert.That(error, Does.Contain($"commands[{ordersThatFit}]"));
            Assert.That(error, Does.Contain(Number(OnePlayerSession.PayloadBytesOfOneTick)));
        });
    }

    // A refused scenario leaves nothing half written: no run folder at all, so no report without a verdict,
    // command counts or tick times in it.
    [Test]
    public void Run_WithMoreOrdersAfterOneTickThanATickCarries_LeavesNoRunFolder()
    {
        var path = _scenarios.Write(TheDeskWith(Dispatches(OnePlayerSession.OrdersOfOneTick + 1, afterTick: 0)));

        RunTheVerb(path, out _, out _);

        Assert.That(_runs.Runs(), Is.Empty);
    }

    /// <summary>
    /// The limit is the one a tick really carries: as many orders after one tick as a tick holds runs, every
    /// one of them submitted. The bug this catches is a refusal one order early, which would refuse a
    /// scenario the session plays.
    /// </summary>
    [Test]
    public void Run_WithAsManyOrdersAfterOneTickAsATickCarries_ExitsZero_AndSubmitsThemAll()
    {
        var scenario = TheDeskWith(Dispatches(OnePlayerSession.OrdersOfOneTick, afterTick: 0));

        var exitCode = Run(scenario, out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(
                TheReport().GetProperty("commands").GetProperty("submitted").GetInt64(),
                Is.EqualTo(OnePlayerSession.OrdersOfOneTick));
        });
    }

    // Nothing of the run happened: a refused scenario leaves no run folder with a report in it.
    [Test]
    public void Run_WithAScriptedCommandTheWorldCannotTake_RunsNoTick()
    {
        var path = _scenarios.Write(TheDeskWith(
            """{ "slot": 0, "afterTick": 0, "type": "testmod:nothing", "payload": "00" }"""));

        RunTheVerb(path, out _, out _);

        Assert.That(_runs.Runs().SelectMany(Directory.GetFiles).Select(Path.GetFileName), Does.Not.Contain("report.json"));
    }

    // One dispatch of the mod's command type as a scenario file writes one: its payload is the bytes of the
    // mod's own input, in hex, which is the stopgap until command payloads have a text form (questions.md, A5).
    private static string Dispatching(int slot, int afterTick, int Lane, long Crates) =>
        $$"""
        { "slot": {{slot}}, "afterTick": {{afterTick}}, "type": "testmod:dispatch", "payload": "{{PayloadOf(Lane, Crates)}}" }
        """;

    private static string PayloadOf(int lane, long crates)
    {
        var bytes = new byte[Dispatch.ByteCount];
        BitConverter.TryWriteBytes(bytes.AsSpan(), lane);
        BitConverter.TryWriteBytes(bytes.AsSpan(sizeof(int)), crates);
        return Convert.ToHexString(bytes);
    }

    // One tick's worth of the mod's own order, as a file lists them: enough to reach a limit and no more.
    private static string Dispatches(int count, int afterTick)
    {
        var orders = new string[count];
        Array.Fill(orders, Dispatching(slot: 0, afterTick, Lane, Crates));
        return string.Join(",\n", orders);
    }

    // An order of exactly as many payload bytes as asked for. Nothing reads the bytes: a tick's payload
    // bytes are counted and refused before the world is built.
    private static string AnOrderOf(int payloadBytes) =>
        $$"""
        { "slot": 0, "afterTick": 0, "type": "testmod:dispatch", "payload": "{{new string('0', payloadBytes * 2)}}" }
        """;

    private static string Number(int value) =>
        value.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static string TheDeskWith(string commands, string claims = "", int slots = 1) =>
        $$"""
        {
          "formatVersion": 2,
          "name": "test:dispatch",
          "modules": [{ "id": "testmod:dispatch-desk", "version": "1.0.0" }],
          "seed": 3,
          "ticks": {{Ticks}},
          "slots": {{slots}},
          "commands": [{{commands}}],
          "assertions": [{{claims}}]
        }
        """;

    // Each slot's counts as one line, in slot order, which is the order the report lists them in.
    private static string[] SlotCountsOf(JsonElement report) =>
    [
        .. report.GetProperty("commands").GetProperty("slots").EnumerateArray().Select(slot => string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"{slot.GetProperty("slot").GetInt32()}: {slot.GetProperty("submitted").GetInt64()} submitted, "
            + $"{slot.GetProperty("applied").GetInt64()} applied, {slot.GetProperty("rejected").GetInt64()} rejected")),
    ];

    private static string[] RefusedIn(JsonElement report) =>
    [
        .. report.GetProperty("rejectedCommands").EnumerateArray().Select(refused => string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"tick {refused.GetProperty("tick").GetInt64()} slot {refused.GetProperty("slot").GetInt32()} "
            + $"sequence {refused.GetProperty("sequence").GetInt64()} {refused.GetProperty("type").GetString()} "
            + $"{refused.GetProperty("reason").GetString()}")),
    ];

    // The command section of one run's report as its text: what two runs of one scenario must agree on
    // (docs/formats/report-file.md).
    private static string TheOrdersOf(string folder)
    {
        var report = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, "report.json"))).RootElement;
        return report.GetProperty("commands").GetRawText()
            + report.GetProperty("rejectedCommands").GetRawText();
    }

    private JsonElement TheReport() =>
        JsonDocument.Parse(File.ReadAllBytes(Path.Combine(_runs.Runs()[0], "report.json"))).RootElement;

    // Every command the run's session gathered, read back out of the run folder's own record.
    private string[] TheCommandLog()
    {
        var log = new CommandLogReader(File.ReadAllBytes(Path.Combine(_runs.Runs()[0], "commands.ecmd")));
        var recorded = new List<string>();
        while (log.TryReadNext(out var command))
        {
            recorded.Add(string.Create(
                System.Globalization.CultureInfo.InvariantCulture,
                $"tick {command.TargetTick} slot {command.PlayerSlot} sequence {command.Sequence} {command.Type}"));
        }

        return [.. recorded];
    }

    private int Run(string scenario, out string output, out string error, params string[] options) =>
        RunTheVerb(_scenarios.Write(scenario), out output, out error, options);

    private int RunTheVerb(string path, out string output, out string error, params string[] options)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(
            ["run", path, "--runs", _runs.Path, "--threads", OneThread, .. options],
            written,
            problems,
            new FakeClock(Now),
            new ModuleCatalog(() => new DispatchModule()));
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }
}
