// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.Persistence;
using Economicon.Sim;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// A mod reaching recording and playback through the public API alone (goal.md, "A mod can use it"): the
/// scenario the mod ships is recorded and played back by the two verbs a host has, with the mod's module
/// handed in through the catalog as a host hands a mod's module in until the mod loader exists (M6). The
/// mod's own order that its own validation refuses is refused again at the same tick for the same reason,
/// and a replay the mod recorded is refused where the mod is missing or stands at another version.
/// </summary>
public class TestModReplayTests
{
    private const int Ok = 0;
    private const int UsageError = 2;

    private const string OneThread = "1";
    private const string EightThreads = "8";

    private const string ReplayFile = "replay.erpl";

    // A version of the mod's module no build of it has: what a replay recorded on another version of a mod
    // names, which is the case a mod author hits after shipping a new one.
    private static readonly ModuleVersion AnotherVersionOfTheMod = new(2, 0, 0);

    private static readonly DateTimeOffset Now = new(2026, 12, 12, 9, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;
    private ScenarioFolder _files = null!;

    [SetUp]
    public void MakeTheFolders()
    {
        _runs = RunsFolder.Create();
        _files = ScenarioFolder.Create();
    }

    [TearDown]
    public void RemoveTheFolders()
    {
        _runs.Dispose();
        _files.Dispose();
    }

    /// <summary>
    /// The mod's own scenario recorded on one thread count and played back on another: every checkpoint the
    /// recording took equal, and the playback ending on the hash the run ended on. A mod's state hashes are
    /// the engine's, so its stores travel through a replay as the engine's own do
    /// (.claude/rules/determinism.md, thread counts 1 and 8).
    /// </summary>
    [TestCase(OneThread, OneThread)]
    [TestCase(OneThread, EightThreads)]
    [TestCase(EightThreads, OneThread)]
    [TestCase(EightThreads, EightThreads)]
    public void Replay_OfTheModsRecording_OnEitherThreadCount_MatchesEveryCheckpoint(
        string recording, string playback)
    {
        var folder = TheRunOfTheModsScenario(recording);
        var trail = TheHashTrailIn(folder);

        var exitCode = ReplayTheModsRecording(folder, TheMod, playback, out var output, out var error, "--json");

        var summary = JsonDocument.Parse(output).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(summary.GetProperty("pass").GetBoolean(), Is.True);
            Assert.That(summary.GetProperty("checkpointsCompared").GetInt32(), Is.EqualTo(trail.Length));
            Assert.That(summary.GetProperty("finalHash").GetString(), Is.EqualTo(trail[^1]));
            Assert.That(summary.GetProperty("modules")[0].GetProperty("id").GetString(), Is.EqualTo(TheModsModule));
        });
    }

    /// <summary>
    /// The one order of the mod's scenario its own validation refuses, which asks for more crates than the
    /// lane has room for: refused in the run and refused again in the playback, at the same tick, from the
    /// same slot, for the mod's own reason. A tool comparing a run with its playback reads the refusals of
    /// both from what each verb prints.
    /// </summary>
    [Test]
    public void Replay_OfTheModsRecording_RefusesTheSameOrderForTheModsOwnReason()
    {
        var folder = TheRunOfTheModsScenario(OneThread);
        var refusedByTheRun = TheRefusalsIn(TheReportIn(folder));

        ReplayTheModsRecording(folder, TheMod, OneThread, out var output, out _, "--json");

        var summary = JsonDocument.Parse(output).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(refusedByTheRun, Has.Length.EqualTo(1), "the mod's scenario holds one order it refuses");
            Assert.That(refusedByTheRun[0].Reason, Is.EqualTo(DispatchModule.LaneFull));
            Assert.That(refusedByTheRun[0].Type, Is.EqualTo(DispatchModule.Dispatch.ToString()));
            Assert.That(summary.GetProperty("rejected").GetInt32(), Is.EqualTo(refusedByTheRun.Length));
            Assert.That(TheRefusalsIn(summary), Is.EqualTo(refusedByTheRun));
        });
    }

    /// <summary>
    /// A replay the mod recorded, played back by the catalog the econ binary runs with, which holds the
    /// engine's own modules and no mod's: refused before a tick of it runs, naming the mod's module and the
    /// version the replay records of it (design section 6).
    /// </summary>
    [Test]
    public void Replay_OfTheModsRecording_WithoutTheModInTheCatalog_SaysItHasNoneOfThatModule()
    {
        var folder = TheRunOfTheModsScenario(OneThread);

        var exitCode = ReplayTheModsRecording(
            folder, ModuleCatalog.OfTheEngine, OneThread, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain($"module '{TheModsModule}' version {TheModsVersion}"));
            Assert.That(error, Does.Contain($"no module '{TheModsModule}'"));
            Assert.That(output, Is.Empty);
        });
    }

    /// <summary>
    /// The same replay with another version of the mod's module recorded in it: refused naming both
    /// versions, because a module's version is part of what the run was, as the engine version is.
    /// </summary>
    [Test]
    public void Replay_OfAReplayRecordedByAnotherVersionOfTheMod_SaysBothVersionsOfIt()
    {
        var folder = TheRunOfTheModsScenario(OneThread);
        var path = _files.WriteBytes("another-version.erpl", WithTheModAtAnotherVersion(TheReplayIn(folder)));

        var exitCode = ReplayThe(path, TheMod, OneThread, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain($"module '{TheModsModule}' version {AnotherVersionOfTheMod}"));
            Assert.That(error, Does.Contain($"module '{TheModsModule}' version {TheModsVersion}"));
            Assert.That(output, Is.Empty);
        });
    }

    // The mod's module alone, as a host hands a mod's module in until the mod loader exists (M6).
    private static ModuleCatalog TheMod => new(() => new DispatchModule());

    private static string TheModsModule => new DispatchModule().Id.ToString();

    private static string TheModsVersion => new DispatchModule().Version.ToString();

    /// <summary>
    /// The scenario file the mod ships, where it travels beside the mod's assembly: a mod's own folder, so
    /// its files never land among the engine's.
    /// </summary>
    private static string TheScenarioTheModShips =>
        Path.Combine(AppContext.BaseDirectory, "testmod", "scenarios", "dispatch.json");

    private static Replay TheReplayIn(string folder)
    {
        using var file = File.OpenRead(Path.Combine(folder, ReplayFile));
        return Replay.ReadFrom(file, new ReplayReadLimits());
    }

    private static JsonElement TheReportIn(string folder) =>
        JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, "report.json"))).RootElement;

    private static string[] TheHashTrailIn(string folder) =>
        [
            .. TheReportIn(folder).GetProperty("hashTrail").EnumerateArray()
                .Select(checkpoint => checkpoint.GetProperty("hash").GetString()!),
        ];

    // The orders a run or a playback says its world refused, in the order it refused them.
    private static RefusedOrder[] TheRefusalsIn(JsonElement said) =>
        [
            .. said.GetProperty("rejectedCommands").EnumerateArray()
                .Select(refused => new RefusedOrder(
                    refused.GetProperty("tick").GetInt64(),
                    refused.GetProperty("slot").GetInt32(),
                    refused.GetProperty("sequence").GetInt64(),
                    refused.GetProperty("type").GetString()!,
                    refused.GetProperty("reason").GetString()!)),
        ];

    /// <summary>
    /// The replay again with another version of the mod's module recorded in it: every order of the
    /// recording recorded afresh and every checkpoint it took written as it was, so the version is the only
    /// difference.
    /// </summary>
    private static byte[] WithTheModAtAnotherVersion(Replay replay)
    {
        var modules = new ReplayModule[replay.Modules.Count];
        for (var order = 0; order < modules.Length; order++)
        {
            modules[order] = replay.Modules[order] with { Version = AnotherVersionOfTheMod };
        }

        using var changed = new MemoryStream();
        using (var writer = new ReplayWriter(
            changed, replay.WorldInputs, modules, TheCommandTypesOf(replay), commandLogCopy: null))
        {
            foreach (var order in TheOrdersOf(replay))
            {
                writer.CommandLog.Record(
                    new Command(order.Type, order.PlayerSlot, order.TargetTick, order.Sequence, order.Payload));
            }

            writer.Flush();
            foreach (var checkpoint in replay.Checkpoints)
            {
                writer.Checkpoint(checkpoint.Tick, checkpoint.Hash);
            }
        }

        return changed.ToArray();
    }

    private static RecordedOrder[] TheOrdersOf(Replay replay)
    {
        var reader = new CommandLogReader(replay.CommandLog.Span);
        var orders = new List<RecordedOrder>();
        while (reader.TryReadNext(out var command))
        {
            orders.Add(new RecordedOrder(
                command.Type,
                command.PlayerSlot,
                command.TargetTick,
                command.Sequence,
                command.Payload.ToArray()));
        }

        return [.. orders];
    }

    private static NamespacedId[] TheCommandTypesOf(Replay replay) =>
        [.. new CommandLogReader(replay.CommandLog.Span).CommandTypes];

    private static int ReplayTheModsRecording(
        string folder,
        ModuleCatalog catalog,
        string threads,
        out string output,
        out string error,
        params string[] options) =>
        ReplayThe(Path.Combine(folder, ReplayFile), catalog, threads, out output, out error, options);

    private static int ReplayThe(
        string path,
        ModuleCatalog catalog,
        string threads,
        out string output,
        out string error,
        params string[] options)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(
            ["replay", path, "--threads", threads, .. options],
            written,
            problems,
            new FakeClock(Now),
            catalog);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }

    private string TheRunOfTheModsScenario(string threads)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Program.Run(
            ["run", TheScenarioTheModShips, "--runs", _runs.Path, "--threads", threads],
            output,
            error,
            new FakeClock(Now),
            TheMod);
        Assert.That(
            (exitCode, error.ToString()),
            Is.EqualTo((Ok, string.Empty)),
            "the recording a playback is held to has to be a run that happened");
        return _runs.Runs()[0];
    }

    private readonly record struct RecordedOrder(
        NamespacedId Type, int PlayerSlot, long TargetTick, long Sequence, byte[] Payload);

    private readonly record struct RefusedOrder(
        long Tick, int Slot, long Sequence, string Type, string Reason);
}
