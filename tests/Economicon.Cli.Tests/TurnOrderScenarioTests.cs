// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Economicon.Persistence;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The multi-slot scenario the engine ships: four player slots give the <c>turn-order</c> world marks, several
/// of one slot in one tick and marks of different slots in the same tick, and one mark the world refuses. Its
/// commands do not commute, so its claims hold only where the tick applied them in (player slot, sequence)
/// order - the order the world's command queue decides and the session never changes
/// (work/m2-play-sessions/goal.md, The multi-slot scenario).
/// </summary>
public class TurnOrderScenarioTests
{
    private const int Ok = 0;
    private const int ClaimFailed = 1;

    // The slots the scenario scripts, which m2-multi-peer-checks spreads over 2 and 4 peers.
    private const int Slots = 4;

    // The two orders of slot 0 in the scenario's first tick: swapping where the file lists them swaps the
    // sequence numbers the session gives them.
    private const int FirstOrderOfSlotZero = 0;
    private const int SecondOrderOfSlotZero = 1;

    // An order of another slot in that same tick, for the swap that moves a mark between slots.
    private const int TheOrderOfSlotOne = 3;

    // No system of the world splits its work, so each run is given the one thread that calls it.
    private const string OneThread = "1";

    private static readonly DateTimeOffset Now = new(2026, 12, 11, 10, 0, 0, TimeSpan.Zero);

    // The one module the file names, which the binary's own catalog must have at that version.
    private static readonly string[] TheTurnOrderModule = ["engine:turn-order"];

    // The mark the world refuses - no digit of the trail holds it - with the module's own reason.
    private static readonly string[] TheRefusedMark =
        [$"tick 4 slot 2 sequence 1 engine:turn-order-mark {TurnOrderModule.NoSuchMark}"];

    // Twenty marks of one slot in one tick: more than the sixteen elements Array.Sort covers with an
    // insertion sort, so beyond them the submit order holds only because it breaks a tie between two orders
    // of one tick by where the file wrote each (adversary round 1, finding 3). The marks run 1 to 9 twice
    // over, so a reordering shows in the trail.
    private static readonly int[] TwentyMarksOfOneSlot =
        [1, 2, 3, 4, 5, 6, 7, 8, 9, 1, 2, 3, 4, 5, 6, 7, 8, 9, 1, 2];

    // The trail those twenty marks leave applied in that order: the trail keeps its last twelve digits
    // (TurnOrderModule.TrailBound), which are the marks from the ninth on.
    private const long TheTrailOfTwentyMarksInFileOrder = 912_345_678_912;

    private RunsFolder _runs = null!;
    private ScenarioFolder _scenarios = null!;

    /// <summary>The shipped file, as it is published beside the binary.</summary>
    private static string ShippedPath =>
        Path.Combine(AppContext.BaseDirectory, "scenarios", "turn-order.json");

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
    public void TheShippedTurnOrderScenario_NamesTheModuleOfTheBinarysOwnCatalog()
    {
        var scenario = ScenarioFile.ReadFrom(ShippedPath);

        var modules = ModuleCatalog.OfTheEngine.Build(scenario);

        Assert.Multiple(() =>
        {
            Assert.That(scenario.Name.ToString(), Is.EqualTo("engine:turn-order"));
            Assert.That(modules.Select(module => module.Id.ToString()), Is.EqualTo(TheTurnOrderModule));
            Assert.That(scenario.Slots, Is.EqualTo(Slots));
        });
    }

    /// <summary>
    /// The scenario as it is shipped: every claim holds, so the run passes with the exit code the owner
    /// checks it by. The mark the world refuses is play and not a broken run.
    /// </summary>
    [Test]
    public void Run_OfTheShippedTurnOrderScenario_ExitsZeroAndPasses()
    {
        var exitCode = TheVerbsText(ShippedPath, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(output, Does.Contain("Pass"));
        });
    }

    // Marks from all four slots, counted slot by slot, with the one the world refused among them: what the
    // owner and an agent read a run's orders off (.claude/rules/visibility.md).
    [Test]
    public void Run_OfTheShippedTurnOrderScenario_CountsEverySlotsOrdersAndListsTheRefusedOne()
    {
        RunTheVerb(ShippedPath, out var run, out var error);
        var report = TheReportOf(run);
        var commands = report.GetProperty("commands");

        Assert.Multiple(() =>
        {
            Assert.That(error, Is.Empty);
            Assert.That(commands.GetProperty("slots").GetArrayLength(), Is.EqualTo(Slots));
            Assert.That(commands.GetProperty("submitted").GetInt64(), Is.EqualTo(10));
            Assert.That(commands.GetProperty("applied").GetInt64(), Is.EqualTo(9));
            Assert.That(commands.GetProperty("rejected").GetInt64(), Is.EqualTo(1));
            Assert.That(RefusedIn(report), Is.EqualTo(TheRefusedMark));
        });
    }

    /// <summary>
    /// Two orders of one slot in one tick with the file's order reversed: the session gives them the other
    /// sequence numbers, the tick applies their marks the other way round, the world ends on another hash
    /// and the claim about the tick fails. The bug this catches is a tick that applies one slot's commands in
    /// whatever order they arrived in.
    /// </summary>
    [Test]
    public void Run_WithTwoOrdersOfOneSlotInTheOtherSequenceOrder_FailsAClaimAndLeavesAnotherHash()
    {
        var swapped = _scenarios.Write(
            TheShippedFileWithOrdersSwapped(FirstOrderOfSlotZero, SecondOrderOfSlotZero));

        var asShipped = RunTheVerb(ShippedPath, out var shippedRun, out _);
        var reordered = RunTheVerb(swapped, out var reorderedRun, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((asShipped, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(reordered, Is.EqualTo(ClaimFailed));
            Assert.That(FailedClaimsIn(TheReportOf(reorderedRun)), Is.Not.Empty);
            Assert.That(LastHashOf(reorderedRun), Is.Not.EqualTo(LastHashOf(shippedRun)));
        });
    }

    /// <summary>
    /// Two orders of the same tick with their player slots exchanged: the tick applies them by slot, so the
    /// marks land the other way round, the hash moves and the claim fails. The bug this catches is a tick
    /// that orders a turn's commands by anything but the player slot first.
    /// </summary>
    [Test]
    public void Run_WithTwoOrdersOfOneTickWhoseSlotsAreSwapped_FailsAClaimAndLeavesAnotherHash()
    {
        var swapped = _scenarios.Write(
            TheShippedFileWithSlotsSwapped(FirstOrderOfSlotZero, TheOrderOfSlotOne));

        var asShipped = RunTheVerb(ShippedPath, out var shippedRun, out _);
        var reslotted = RunTheVerb(swapped, out var reslottedRun, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((asShipped, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(reslotted, Is.EqualTo(ClaimFailed));
            Assert.That(FailedClaimsIn(TheReportOf(reslottedRun)), Is.Not.Empty);
            Assert.That(LastHashOf(reslottedRun), Is.Not.EqualTo(LastHashOf(shippedRun)));
        });
    }

    // The record of orders in the run's own folder holds every mark the session gathered, the refused one
    // among them, so a replay of the run reads the commands the run applied.
    [Test]
    public void Run_OfTheShippedTurnOrderScenario_RecordsEveryMarkInTheRunsCommandLog()
    {
        RunTheVerb(ShippedPath, out var run, out var error);

        Assert.That(error, Is.Empty);
        Assert.That(TheCommandLogOf(run), Is.EqualTo(TheMarksOfTheScenario()));
    }

    /// <summary>
    /// The order a file lists two orders of one tick in is the order the session gives them their sequence
    /// numbers in, however many of them there are: twenty marks of one slot in one tick leave the trail the
    /// file's own order implies, and the run's record of orders holds them in that order. The bug this
    /// catches is a submit order that leans on Array.Sort being stable, which it is only for sixteen
    /// elements or fewer - every other scenario of the suite has at most five orders in a tick, so nothing
    /// else would notice (adversary round 1, finding 3).
    /// </summary>
    [Test]
    public void Run_WithTwentyOrdersOfOneSlotInOneTick_SequencesThemInTheOrderTheFileListsThem()
    {
        var path = _scenarios.Write(
            TheTrailClaiming(TwentyMarksOfOneSlot, TheTrailOfTwentyMarksInFileOrder));

        var exitCode = RunTheVerb(path, out var run, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(FailedClaimsIn(TheReportOf(run)), Is.Empty);
            Assert.That(TheMarksRecordedIn(run), Is.EqualTo(TwentyMarksOfOneSlot));
        });
    }

    /// <summary>
    /// Two runs of one scenario write the same record of orders down to the byte, which is what a replay
    /// built from a run's log rests on (work/m2-play-sessions/goal.md, The command log: identical runs). The
    /// bug this catches is anything of the machine or the moment reaching the log - a time, a path, a run's
    /// own id, or a tick that gathered its orders in an order a second run would not repeat.
    /// </summary>
    [Test]
    public void Run_TwiceOfTheShippedTurnOrderScenario_GivesByteIdenticalCommandLogs()
    {
        RunTheVerb(ShippedPath, out var first, out _);
        RunTheVerb(ShippedPath, out var second, out var error);
        var recorded = TheLogBytesOf(first);

        Assert.Multiple(() =>
        {
            Assert.That(error, Is.Empty);
            Assert.That(recorded, Is.Not.Empty);
            Assert.That(TheLogBytesOf(second), Is.EqualTo(recorded));
        });
    }

    // The marks of the shipped file in the ticks they are applied in and with the sequence numbers the
    // session gives each slot: the turn delay is one tick, so an order submitted after tick t applies in t+1.
    private static string[] TheMarksOfTheScenario() =>
    [
        "tick 1 slot 0 sequence 0",
        "tick 1 slot 0 sequence 1",
        "tick 1 slot 1 sequence 0",
        "tick 1 slot 2 sequence 0",
        "tick 1 slot 3 sequence 0",
        "tick 3 slot 1 sequence 1",
        "tick 3 slot 3 sequence 1",
        "tick 4 slot 2 sequence 1",
        "tick 5 slot 0 sequence 2",
        "tick 5 slot 2 sequence 2",
    ];

    // The shipped file with two of its orders in each other's place, which is how the session's sequence
    // numbers for one slot's orders of one tick are swapped.
    private static string TheShippedFileWithOrdersSwapped(int first, int second)
    {
        var file = TheShippedFile();
        var orders = file["commands"]!.AsArray();
        var one = orders[first]!.DeepClone();
        var other = orders[second]!.DeepClone();
        orders[first] = other;
        orders[second] = one;
        return file.ToJsonString();
    }

    // The shipped file with two of its orders holding each other's player slot.
    private static string TheShippedFileWithSlotsSwapped(int first, int second)
    {
        var file = TheShippedFile();
        var orders = file["commands"]!.AsArray();
        var one = orders[first]!["slot"]!.GetValue<int>();
        var other = orders[second]!["slot"]!.GetValue<int>();
        orders[first]!["slot"] = other;
        orders[second]!["slot"] = one;
        return file.ToJsonString();
    }

    // A turn-order scenario whose every mark is submitted after its first tick by slot 0, claiming the trail
    // that tick leaves and how many marks it applied.
    private static string TheTrailClaiming(int[] marks, long trail) =>
        $$"""
        {
          "formatVersion": 2,
          "name": "test:turn-order-sequence",
          "modules": [{ "id": "engine:turn-order", "version": "1.0.0" }],
          "seed": 1,
          "ticks": 2,
          "slots": 1,
          "settings": { "checkpointInterval": 1, "pageSize": 20 },
          "commands": [{{Marking(marks)}}],
          "assertions": [
            { "select": "engine:turn-order-trail/0/0", "expected": {{trail}}, "tick": 1 },
            { "select": "engine:turn-order-trail/0/1", "expected": {{marks.Length}}, "tick": 1 }
          ]
        }
        """;

    private static string Marking(int[] marks) => string.Join(
        ",\n",
        marks.Select(mark => string.Create(
            CultureInfo.InvariantCulture,
            $$"""{ "slot": 0, "afterTick": 0, "type": "engine:turn-order-mark", "payload": "{{PayloadOf(mark)}}" }""")));

    private static string PayloadOf(int mark)
    {
        var bytes = new byte[TurnOrderMark.ByteCount];
        BitConverter.TryWriteBytes(bytes.AsSpan(), mark);
        return Convert.ToHexString(bytes);
    }

    private static byte[] TheLogBytesOf(string folder) =>
        File.ReadAllBytes(Path.Combine(folder, "commands.ecmd"));

    // The marks the run recorded, in the order its ticks applied them: the payload of each record read back
    // as the mark its order carried.
    private static int[] TheMarksRecordedIn(string folder)
    {
        var log = new CommandLogReader(TheLogBytesOf(folder));
        var marks = new List<int>();
        while (log.TryReadNext(out var command))
        {
            marks.Add(BitConverter.ToInt32(command.Payload));
        }

        return [.. marks];
    }

    private static JsonObject TheShippedFile() =>
        JsonNode.Parse(File.ReadAllBytes(ShippedPath))!.AsObject();

    private static JsonElement TheReportOf(string folder) =>
        JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, "report.json"))).RootElement;

    private static string? LastHashOf(string folder)
    {
        var trail = TheReportOf(folder).GetProperty("hashTrail");
        return trail[trail.GetArrayLength() - 1].GetProperty("hash").GetString();
    }

    private static string[] FailedClaimsIn(JsonElement report) =>
    [
        .. report.GetProperty("assertions").EnumerateArray()
            .Where(claim => !claim.GetProperty("pass").GetBoolean())
            .Select(claim => claim.GetProperty("select").GetString() ?? string.Empty),
    ];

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
                $"tick {command.TargetTick} slot {command.PlayerSlot} sequence {command.Sequence}"));
        }

        return [.. recorded];
    }

    // The run and the folder it left, which the verb itself names: two runs of one scenario are told apart
    // by what each reported, not by the order the folders are listed in.
    private int RunTheVerb(string path, out string folder, out string error)
    {
        var exitCode = TheVerbsText(path, out var output, out error, "--json");
        folder = JsonDocument.Parse(output).RootElement.GetProperty("folder").GetString()!;
        return exitCode;
    }

    private int TheVerbsText(string path, out string output, out string error, params string[] options)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(
            ["run", path, "--runs", _runs.Path, "--threads", OneThread, .. options],
            written,
            problems,
            new FakeClock(Now),
            ModuleCatalog.OfTheEngine);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }
}
