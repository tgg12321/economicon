// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using System.Text.Json;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Session;
using Economicon.Sim;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// The tunables of a running world as the in-game tools reach them (work/m5-devtools-console/goal.md,
/// <i>Tunables</i>): every tunable its modules registered listed with its type, its range and what it is set
/// to, and a set typed into the console that goes in as the world's own tunable command, lands in the next
/// tick, is written into the run's command log and plays back to the state the run was left in.
/// </summary>
public class TunablesFromTheToolsTests
{
    private const int Ok = 0;

    private const string OneThread = "1";

    // The tick an order typed before the world has run anything lands in: the first tick it runs.
    private const long TheFirstTick = 0;

    // A rate's numbers are the raw values a Fixed64 is stored as, which is the form a set gives one in.
    private static readonly long RawOne = Fixed64.One.Raw;

    private static readonly DateTimeOffset Now = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    /// <summary>
    /// What a tunables panel is drawn from: each tunable with the name its module gave it, the word a set
    /// names its kind of value by, the range a set is held to and what the world has it at now, in the order
    /// their IDs sort in whatever order their modules registered them.
    /// </summary>
    [Test]
    public void Tunables_OfAWorldOfBothKinds_AnswerEachWithItsTypeRangeAndValue_InIdOrder()
    {
        using var scenarios = ScenarioFolder.Create();
        using var jobs = new JobScheduler(threadCount: 1);
        using var error = new StringWriter();
        using var run = TheTunedRun(scenarios, jobs);
        using var served = new ServedWorld(run, error);
        using var console = new DeveloperConsole(served.Registry);

        using var answered = JsonDocument.Parse(TheAnswerTo(console, "world:tunables"));

        var listed = answered.RootElement.GetProperty("tunables").EnumerateArray().ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(answered.RootElement.GetProperty("total").GetInt32(), Is.EqualTo(2));
            Assert.That(listed, Has.Length.EqualTo(2));
            Assert.That(
                TheTunableIn(listed[0]),
                Is.EqualTo((
                    TunedPackModule.Count,
                    "whole",
                    TunedPackModule.FewestCounted,
                    TunedPackModule.MostCounted,
                    TunedPackModule.CountedByDefault)));
            Assert.That(
                TheTunableIn(listed[1]),
                Is.EqualTo((TunedPackModule.Rate, "rate", 0L, RawOne, RawOne)));
        });
        run.Finish();
    }

    /// <summary>
    /// The one thing a tunable is for: what the sim does next. The stand-in mod's system reads its tunable
    /// in the tick it runs, so a set that reached the world beside the command path would leave the lane at
    /// the tunable's default.
    /// </summary>
    [Test]
    public void SetTunable_TypedIntoTheConsole_IsAppliedByTheNextTick()
    {
        using var scenarios = ScenarioFolder.Create();
        using var jobs = new JobScheduler(threadCount: 1);
        using var error = new StringWriter();
        using var run = TheModsRun(scenarios, jobs);
        using var served = new ServedWorld(run, error);
        using var console = new DeveloperConsole(served.Registry);

        using var landed = JsonDocument.Parse(
            TheAnswerTo(console, TheSetOf(DispatchModule.MostCratesATick)));
        _ = TheAnswerTo(console, "world:step");

        using var desk = JsonDocument.Parse(
            TheAnswerTo(console, $"{DispatchModule.Crates} {DispatchModule.LaneTheModFills}"));
        Assert.Multiple(() =>
        {
            Assert.That(
                landed.RootElement.GetProperty("queuedForTick").GetInt64(), Is.EqualTo(TheFirstTick));
            Assert.That(
                desk.RootElement.GetProperty("crates").GetInt64(),
                Is.EqualTo(DispatchModule.MostCratesATick));
        });
        run.Finish();
    }

    /// <summary>
    /// A set the tools made is in the run's command log as the engine's own tunable command carrying the
    /// value that was set, which is what a replay reads it back out of.
    /// </summary>
    [Test]
    public void SetTunable_TypedIntoTheConsole_IsInTheRunsCommandLogWithTheValueThatWasSet()
    {
        using var scenarios = ScenarioFolder.Create();
        using var jobs = new JobScheduler(threadCount: 1);
        using var error = new StringWriter();
        string folder;
        using (var run = TheModsRun(scenarios, jobs))
        using (var served = new ServedWorld(run, error))
        using (var console = new DeveloperConsole(served.Registry))
        {
            folder = run.Folder.Path;
            _ = TheAnswerTo(console, TheSetOf(DispatchModule.MostCratesATick));
            _ = TheAnswerTo(console, "world:step");
            run.Finish();
        }

        var logged = File.ReadAllBytes(Path.Combine(folder, RunFiles.Commands));

        Assert.That(
            logged.AsSpan().IndexOf(TheSetBytesOf(DispatchModule.MostCratesATick)),
            Is.GreaterThanOrEqualTo(0),
            "the command log holds the set the console made");
    }

    /// <summary>
    /// Why a set goes through the command path at all: playing the run's recording back reaches the state
    /// the tools left the world in, at the tick they left it at. A set that changed the world beside the
    /// path would leave the playback at another state.
    /// </summary>
    [Test]
    public void TheSetTheConsoleMade_PlaysBackToTheSameHashAtTheSameTick()
    {
        using var scenarios = ScenarioFolder.Create();
        using var jobs = new JobScheduler(threadCount: 1);
        using var error = new StringWriter();
        string folder;
        string? hash;
        long tick;
        using (var run = TheModsRun(scenarios, jobs))
        using (var served = new ServedWorld(run, error))
        using (var console = new DeveloperConsole(served.Registry))
        {
            folder = run.Folder.Path;
            _ = TheAnswerTo(console, TheSetOf(DispatchModule.MostCratesATick));
            _ = TheAnswerTo(console, "world:step");
            using var hashed = JsonDocument.Parse(TheAnswerTo(console, "world:state-hash"));
            hash = hashed.RootElement.GetProperty("stateHash").GetString();
            tick = hashed.RootElement.GetProperty("tick").GetInt64();
            run.Finish();
        }

        var playedBack = TheBinary(
            ["replay", Path.Combine(folder, RunFiles.Replay), "--threads", OneThread, "--json"],
            out var played,
            out var failed);

        using var replayed = JsonDocument.Parse(played);
        Assert.Multiple(() =>
        {
            Assert.That(playedBack, Is.EqualTo(Ok), failed);
            Assert.That(replayed.RootElement.GetProperty("pass").GetBoolean(), Is.True, played);
            Assert.That(replayed.RootElement.GetProperty("finalHash").GetString(), Is.EqualTo(hash));
            Assert.That(replayed.RootElement.GetProperty("ticks").GetInt64(), Is.EqualTo(tick));
        });
    }

    /// <summary>
    /// A line a developer typed is read before anything is submitted: a value outside the tunable's range
    /// and a tunable no module of the world registered are each refused in the engine's own words, and the
    /// run's log holds no command for either.
    /// </summary>
    [TestCase("testmod:no-such-knob", "whole", 1L, Tunables.NoSuchTunable)]
    [TestCase("testmod:crates-a-tick", "whole", DispatchModule.MostCratesATick + 1L, Tunables.OutOfRange)]
    public void SetTunable_TypedIntoTheConsole_OfWhatTheWorldWouldRefuse_IsRefused_AndSubmitsNothing(
        string tunable, string type, long value, string reason)
    {
        using var scenarios = ScenarioFolder.Create();
        using var jobs = new JobScheduler(threadCount: 1);
        using var error = new StringWriter();
        string folder;
        bool set;
        string? refused;
        using (var run = TheModsRun(scenarios, jobs))
        using (var served = new ServedWorld(run, error))
        using (var console = new DeveloperConsole(served.Registry))
        {
            folder = run.Folder.Path;
            set = console.Run(
                string.Create(
                    CultureInfo.InvariantCulture, $"world:set-tunable {tunable} {type} {value}"));
            refused = console.RefusedBecause;
            run.Finish();
        }

        Assert.Multiple(() =>
        {
            Assert.That(set, Is.False);
            Assert.That(refused, Does.Contain(reason));
            Assert.That(TheOrdersSubmittedIn(folder), Is.Zero, "a refused line submits nothing");
        });
    }

    // The set of the stand-in mod's tunable as a developer types it into the console.
    private static string TheSetOf(long crates) => string.Create(
        CultureInfo.InvariantCulture, $"world:set-tunable {DispatchModule.CratesATick} whole {crates}");

    // The bytes that set is as the engine's own tunable command: the tunable's key, the kind of value and
    // the value itself.
    private static byte[] TheSetBytesOf(long crates)
    {
        var written = new ByteWriter(SetTunable.ByteCount);
        SetTunable.Write(written, SetTunable.Of(DispatchModule.CratesATick, crates));
        return written.Written.ToArray();
    }

    private static (string Id, string? Type, long Minimum, long Maximum, long Value) TheTunableIn(
        JsonElement tunable) =>
        (tunable.GetProperty("id").GetString() ?? string.Empty,
            tunable.GetProperty("type").GetString(),
            tunable.GetProperty("minimum").GetInt64(),
            tunable.GetProperty("maximum").GetInt64(),
            tunable.GetProperty("value").GetInt64());

    private static int TheOrdersSubmittedIn(string folder) =>
        JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, RunFiles.Report)))
            .RootElement.GetProperty("commands").GetProperty("submitted").GetInt32();

    private static string TheAnswerTo(DeveloperConsole console, string line)
    {
        Assert.That(console.Run(line), Is.True, console.RefusedBecause);
        return Encoding.UTF8.GetString(console.Answer);
    }

    private static int TheBinary(string[] args, out string output, out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(
            args, written, problems, new FakeClock(Now), new ModuleCatalog(() => new DispatchModule()));
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }

    // A run of the stand-in mod's dispatch desk, whose tunable decides what its system sends down a lane.
    private ScenarioRun TheModsRun(ScenarioFolder scenarios, JobScheduler jobs) =>
        TheRunOf(scenarios.Write(TheModsWorld), new ModuleCatalog(() => new DispatchModule()), jobs);

    // A run of a world whose whole content is one tunable of each kind.
    private ScenarioRun TheTunedRun(ScenarioFolder scenarios, JobScheduler jobs) =>
        TheRunOf(scenarios.Write(TheTunedWorld), new ModuleCatalog(() => new TunedPackModule()), jobs);

    private ScenarioRun TheRunOf(string scenario, ModuleCatalog catalog, JobScheduler jobs) =>
        ScenarioRun.Start(
            ScenarioFile.ReadFrom(scenario),
            catalog,
            RunFolder.New(_runs.Path, TimeProvider.System),
            TimeProvider.System,
            jobs,
            writesTrace: false,
            capturesHitches: false);

    private const string TheModsWorld = """
        {
          "formatVersion": 2,
          "name": "testmod:tools-tunables",
          "modules": [
            { "id": "testmod:dispatch-desk", "version": "1.0.0" }
          ],
          "seed": 13,
          "ticks": 1,
          "settings": { "checkpointInterval": 1, "maximumEntities": 16 },
          "assertions": []
        }
        """;

    private const string TheTunedWorld = """
        {
          "formatVersion": 2,
          "name": "tuning:tools-tunables",
          "modules": [
            { "id": "tuning:pack", "version": "1.0.0" }
          ],
          "seed": 13,
          "ticks": 1,
          "settings": { "checkpointInterval": 1, "maximumEntities": 16 },
          "assertions": []
        }
        """;
}
