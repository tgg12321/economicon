// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Sim;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// The two requests that change a served world: setting one of its tunables and submitting one command.
/// Both go the way a scenario's own scripted orders go, through the session's command path, so the tick
/// they land in applies them, the run's recording holds them, and playing that recording back reaches the
/// state the serve was left in.
/// </summary>
public class ServedOrdersTests
{
    private const int Ok = 0;
    private const int EngineError = 3;

    // Nothing here splits its work, so the served world is given the one thread that calls it.
    private const string OneThread = "1";

    // The slot a serve submits from, and the sequence number the first order of that slot carries.
    private const int TheFirstSlot = 0;
    private const int TheFirstSequence = 0;

    // The tick an order sent before the world has run anything lands in: the first tick it runs.
    private const int TheFirstTick = 0;

    // The stand-in mod's tunable and command type, as a client names them on the command line.
    private const string TheModsTunable = "testmod:crates-a-tick";
    private const string TheModsCommand = "testmod:dispatch";

    // A lane of the mod's desk its own system does not fill, so crates there came from the client's order
    // and nothing else, and how many that order sends.
    private const int ALaneTheModLeavesAlone = 1;
    private const long CratesTheOrderSends = 4;

    private static readonly DateTimeOffset Now = new(2026, 12, 15, 18, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    // The one thing a tunable is for: what the sim does next. The mod's system reads its tunable in the tick
    // it runs, so a set that reached the world beside the command path would leave the lane at its default.
    [Test]
    public void SetTunable_OfTheModsTunable_ChangesWhatTheNextTickDoes()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(TheModsWorld(
            TheClaimThat(DispatchModule.LaneTheModFills, DispatchModule.MostCratesATick))));

        var set = TheBinary(
            TheSetOf(TheModsTunable, "whole", DispatchModule.MostCratesATick), out var answered, out var refused);
        var stepped = TheBinary(["call", "world:step", "--runs", _runs.Path], out _, out var failed);
        var exitCode = StopAndWaitFor(serving);

        Assert.Multiple(() =>
        {
            Assert.That(set, Is.EqualTo(Ok), refused);
            Assert.That(stepped, Is.EqualTo(Ok), failed);
            Assert.That(TheResultIn(answered).GetProperty("queuedForTick").GetInt64(), Is.EqualTo(TheFirstTick));
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
            Assert.That(TheOnlyClaimIn(serving.Folder), Is.EqualTo(DispatchModule.MostCratesATick));
        });
    }

    // A request is external data, and a set the world would refuse a tick later is refused to the client that
    // asked for it, in the engine's own words: queuing it would answer "it landed" and then refuse it where
    // nobody is listening.
    [TestCase("testmod:no-such-knob", "whole", 1L, Tunables.NoSuchTunable)]
    [TestCase(TheModsTunable, "rate", 1L, Tunables.WrongType)]
    [TestCase(TheModsTunable, "whole", DispatchModule.MostCratesATick + 1L, Tunables.OutOfRange)]
    public void SetTunable_OfWhatTheWorldWouldRefuse_IsRefusedWithTheEnginesOwnReason(
        string tunable, string type, long value, string reason)
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(TheModsWorld(NoClaims)));

        var set = TheBinary(TheSetOf(tunable, type, value), out _, out var refused);
        var exitCode = StopAndWaitFor(serving);

        Assert.Multiple(() =>
        {
            Assert.That(set, Is.EqualTo(EngineError));
            Assert.That(refused, Does.Contain(reason));
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
            Assert.That(TheOrdersSubmittedIn(serving.Folder), Is.Zero, "a refused request submits nothing");
        });
    }

    // Where a submitted order landed is what a client needs to look at what it did: the tick that will apply
    // it, and the slot and sequence the run's refusals would name it by.
    [Test]
    public void SubmitCommand_OfTheModsCommandType_LandsInTheNextTick_WhichAppliesIt()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(TheModsWorld(
            TheClaimThat(ALaneTheModLeavesAlone, CratesTheOrderSends))));

        var submitted = TheBinary(
            TheSubmitOf(TheModsCommand, PayloadOf(ALaneTheModLeavesAlone, CratesTheOrderSends)),
            out var answered,
            out var refused);
        var stepped = TheBinary(["call", "world:step", "--runs", _runs.Path], out _, out var failed);
        var exitCode = StopAndWaitFor(serving);

        var landed = TheResultIn(answered);
        Assert.Multiple(() =>
        {
            Assert.That(submitted, Is.EqualTo(Ok), refused);
            Assert.That(stepped, Is.EqualTo(Ok), failed);
            Assert.That(landed.GetProperty("queuedForTick").GetInt64(), Is.EqualTo(TheFirstTick));
            Assert.That(landed.GetProperty("slot").GetInt32(), Is.EqualTo(TheFirstSlot));
            Assert.That(landed.GetProperty("sequence").GetInt64(), Is.EqualTo(TheFirstSequence));
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
            Assert.That(TheOnlyClaimIn(serving.Folder), Is.EqualTo(CratesTheOrderSends));
        });
    }

    // The same boundary a scenario file's orders are held to, at the one place a request can be answered:
    // a command type no module of this world registered, bytes that are not that type's input, and text that
    // is not bytes at all.
    [TestCase("testmod:no-such-order", "010000000400000000000000", TheModsCommand)]
    [TestCase(TheModsCommand, "0100", "does not read as the input")]
    [TestCase(TheModsCommand, "nonsense", "hexadecimal")]
    [TestCase("engine:reload-content", "0100000000000000EFBEADDEEFBEADDE", "only the host may submit")]
    public void SubmitCommand_OfWhatTheWorldCannotApply_IsRefused_AndNothingIsQueued(
        string type, string payload, string says)
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(TheModsWorld(NoClaims)));

        var submitted = TheBinary(TheSubmitOf(type, payload), out _, out var refused);
        var exitCode = StopAndWaitFor(serving);

        Assert.Multiple(() =>
        {
            Assert.That(submitted, Is.EqualTo(EngineError));
            Assert.That(refused, Does.Contain(says));
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
            Assert.That(TheOrdersSubmittedIn(serving.Folder), Is.Zero, "a refused request submits nothing");
        });
    }

    // Why both requests go through the command path at all: what a client ordered is in the run's recording,
    // so playing that recording back reaches the state the serve was left in. A request that changed the
    // world beside the path would leave the replay at another state.
    [Test]
    public void TheOrdersAClientSends_AreInTheRunsRecording_WhichPlaysBackToTheSameState()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(TheModsWorld(NoClaims)));
        var folder = serving.Folder;

        var set = TheBinary(
            TheSetOf(TheModsTunable, "whole", DispatchModule.MostCratesATick), out _, out var refusedTheSet);
        var submitted = TheBinary(
            TheSubmitOf(TheModsCommand, PayloadOf(ALaneTheModLeavesAlone, CratesTheOrderSends)),
            out _,
            out var refusedTheOrder);
        _ = TheBinary(["call", "world:step", "--runs", _runs.Path], out _, out _);
        _ = TheBinary(["call", "world:state-hash", "--runs", _runs.Path], out var hashed, out _);
        var exitCode = StopAndWaitFor(serving);

        var served = TheResultIn(hashed).GetProperty("stateHash").GetString();
        var playedBack = TheBinary(
            ["replay", Path.Combine(folder, "replay.erpl"), "--threads", OneThread, "--json"],
            out var played,
            out var failed);
        using var replayed = JsonDocument.Parse(played);
        Assert.Multiple(() =>
        {
            Assert.That(set, Is.EqualTo(Ok), refusedTheSet);
            Assert.That(submitted, Is.EqualTo(Ok), refusedTheOrder);
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
            Assert.That(TheOrdersSubmittedIn(folder), Is.EqualTo(2), "the set and the dispatch");
            Assert.That(playedBack, Is.EqualTo(Ok), failed);
            Assert.That(replayed.RootElement.GetProperty("pass").GetBoolean(), Is.True, played);
            Assert.That(replayed.RootElement.GetProperty("finalHash").GetString(), Is.EqualTo(served));
        });
    }

    // The stand-in mod's world, one tick long, because every order here is sent before it has run anything
    // and so lands in the first tick it runs. Its state is hashed every tick, so the hash a replay ends on is
    // the hash the serve was asked for.
    private static string TheModsWorld(string claims) =>
        $$"""
        {
          "formatVersion": 2,
          "name": "testmod:served-orders",
          "modules": [{ "id": "testmod:dispatch-desk", "version": "1.0.0" }],
          "seed": 7,
          "ticks": 1,
          "settings": { "checkpointInterval": 1 },
          "assertions": [{{claims}}]
        }
        """;

    private const string NoClaims = "";

    // What the mod's desk must hold in the first tick for the order that was sent to have taken effect.
    private static string TheClaimThat(int lane, long crates) => string.Create(
        CultureInfo.InvariantCulture,
        $$"""{ "select": "{{DispatchModule.Desk}}/{{lane}}/{{DispatchModule.CratesColumn}}", "expected": {{crates}}, "tick": {{TheFirstTick}} }""");

    private string[] TheSetOf(string tunable, string type, long value) =>
    [
        "call",
        "world:set-tunable",
        "--tunable",
        tunable,
        "--type",
        type,
        "--value",
        value.ToString(CultureInfo.InvariantCulture),
        "--runs",
        _runs.Path,
    ];

    private string[] TheSubmitOf(string type, string payload) =>
        ["call", "world:submit-command", "--command", type, "--payload", payload, "--runs", _runs.Path];

    // The mod's dispatch as the bytes its own byte format reads: the lane, then the crates.
    private static string PayloadOf(int lane, long crates)
    {
        Span<byte> payload = stackalloc byte[Dispatch.ByteCount];
        _ = BitConverter.TryWriteBytes(payload, lane);
        _ = BitConverter.TryWriteBytes(payload[sizeof(int)..], crates);
        return Convert.ToHexString(payload);
    }

    // The value the run's one claim was judged against. A claim with no value at all is the run ending before
    // the tick that would have judged it.
    private static long? TheOnlyClaimIn(string folder)
    {
        var claim = TheReportIn(folder).GetProperty("assertions").EnumerateArray().Single();
        var actual = claim.GetProperty("actual");
        return actual.ValueKind == JsonValueKind.Null ? null : actual.GetInt64();
    }

    private static int TheOrdersSubmittedIn(string folder) =>
        TheReportIn(folder).GetProperty("commands").GetProperty("submitted").GetInt32();

    private static JsonElement TheReportIn(string folder) =>
        JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, RunFiles.Report))).RootElement;

    private static JsonElement TheResultIn(string response)
    {
        using var answer = JsonDocument.Parse(response);
        return answer.RootElement.GetProperty("result").Clone();
    }

    private int StopAndWaitFor(Serving serving)
    {
        var stopped = TheBinary(["call", "host:stop", "--runs", _runs.Path], out _, out var error);
        Assert.That(stopped, Is.EqualTo(Ok), error);
        return serving.WaitForItToEnd();
    }

    private Serving StartServing(string scenario) => Serving.Start(
        ["serve", scenario, "--runs", _runs.Path, "--threads", OneThread],
        _runs,
        new FakeClock(Now),
        TheMod);

    private static int TheBinary(string[] args, out string output, out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(args, written, problems, new FakeClock(Now), TheMod);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }

    private static ModuleCatalog TheMod => new(() => new DispatchModule());
}
