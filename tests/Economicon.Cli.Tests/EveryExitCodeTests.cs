// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Platform;
using NUnit.Framework;
using static Economicon.Platform.Tests.SdlEnvironment;

namespace Economicon.Cli.Tests;

/// <summary>
/// Every exit code every verb of <c>econ</c> declares, beside an input that reaches it. The table below is
/// the one place to read to learn what a code means and how to provoke it: each row names the verb, the code
/// and the input in its test name and then runs that input for real, and two more tests hold the table and
/// <see cref="Verbs.All"/> to each other, so a code a verb gains or loses cannot leave the table behind.
/// Verbs with their own deep tests of what each code says are covered there; this file is about the codes
/// themselves being reachable and complete (work/m2-tooling-acceptance/goal.md, T8).
/// </summary>
public class EveryExitCodeTests
{
    private const string OneThread = "1";
    private const string BaselineFileName = "baselines.jsonl";

    // SDL fills its GPU driver hint from the environment variable of the same name, and no backend of its own
    // answers to this name, so asking for it is how a start-up is left with no device.
    private const string GpuDriverVariable = "SDL_GPU_DRIVER";
    private const string NoBackendHasThisName = "no-such-driver";

    // A setting of the engine's own that a screenless binary declares, which the settings rows work on.
    private const string TheScaleSetting = "economicon:interface-scale";

    // The width and height of the pictures the comparison rows are given.
    private const int APictureSide = 4;

    // The offsets a recording and its playback are made with: the same world twice, or two worlds that drift.
    private const long TheOffsetThatWasRecorded = 0;
    private const long AnotherOffset = 1;

    // The seeds the two runs a bisect compares are played at: their worlds differ from the first tick on.
    private const int TheSeedThatHolds = 1;
    private const int TheSeedThatBreaks = 2;

    // The tick those two worlds part ways on, which is as far as a bisect re-simulates them.
    private const int TheTickThePairPartsOn = 0;

    // The ticks the module that throws is built to throw on: none at all, or one a second pass reaches.
    private const int NeverThrows = -1;
    private const int ThrowsOnTheFourthTick = 3;

    private static readonly DateTimeOffset Now = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);

    // The engine's own audio pack, which ships beside the binary: it holds the bus a sound that names none
    // plays on, so a sound def loads at all.
    private static string TheEnginesAudioPack =>
        Path.Combine(AppContext.BaseDirectory, "packs", "economicon.audio");

    // One sound def asking for a file nothing in the load order holds, which is a content fault.
    private const string AnAudioDefNamingAFileNoPackHolds = """
        [{"type":"engine:sound","id":"sounds:gone","file":"gone.wav","volume":1,"pitch":1,"loops":false}]
        """;

    /// <summary>Every row of the table whose verb answers in well under a second.</summary>
    public static IEnumerable<TestCaseData> QuickReaches() =>
        TheReaches().Where(static reach => !reach.Slow).Select(AsACase);

    /// <summary>The rows whose verb hashes the whole engine, which takes minutes.</summary>
    public static IEnumerable<TestCaseData> LongReaches() =>
        TheReaches().Where(static reach => reach.Slow).Select(AsACase);

    [TestCaseSource(nameof(QuickReaches))]
    public void TheInput_ReachesTheExitCode(string verb, int code, string input, Func<int> run) =>
        Assert.That(run(), Is.EqualTo(code), $"econ {verb}, given {input}");

    [TestCaseSource(nameof(LongReaches))]
    [Category("Slow")]
    public void TheLongInput_ReachesTheExitCode(string verb, int code, string input, Func<int> run) =>
        Assert.That(run(), Is.EqualTo(code), $"econ {verb}, given {input}");

    /// <summary>
    /// The table and the binary say the same thing about which codes exist: no code a verb declares is left
    /// without an input that reaches it, and no row claims a code its verb does not declare.
    /// </summary>
    [Test]
    public void EveryCodeAVerbDeclares_HasARowThatReachesIt_AndNoRowReachesACodeNoVerbDeclares() =>
        Assert.That(ThePairsOfTheTable(), Is.EqualTo(ThePairsOfTheBinary()));

    private static IEnumerable<(string Verb, int Code, string Input, Func<int> Run, bool Slow)> TheReaches()
    {
        yield return Reaches("bench", ExitCode.Ok, "a suite whose scenario stayed inside its budget", static () =>
        {
            using var baselines = BaselinesFolder.Create();
            var path = baselines.FilePath(BaselineFileName);
            BaselineFile.ReadFrom(path).Record(
                TestBench.Machine, "test:one", new ScenarioBaseline(50_000, 50_000, 50_000));
            return TestBench.Run(
                ["bench", "test", "--baselines", path],
                static clock => [TestBench.FiftyMicrosecondTicks(clock, "test:one")]).ExitCode;
        });

        yield return Reaches("bench", ExitCode.ScenarioFailed, "a scenario whose ticks ran over its budget", static () =>
        {
            using var baselines = BaselinesFolder.Create();
            return TestBench.Run(
                ["bench", "test", "--baselines", baselines.FilePath(BaselineFileName)],
                static clock => [TestBench.ScenarioOf(clock, "test:slow", static _ => 3_000)]).ExitCode;
        });

        yield return Reaches("bench", ExitCode.UsageError, "no suite to run", static () => TestBench.Run(
            ["bench"], static clock => [TestBench.FiftyMicrosecondTicks(clock, "test:one")]).ExitCode);

        yield return Reaches("bench", ExitCode.EngineError, "a scenario that threw while it ran", static () =>
        {
            using var baselines = BaselinesFolder.Create();
            return TestBench.Run(
                ["bench", "test", "--baselines", baselines.FilePath(BaselineFileName)],
                static _ =>
                [
                    new BenchmarkScenario(
                        "test:throws",
                        TestBench.WarmUpTicks,
                        TestBench.MeasuredTicks,
                        TestBench.Budget,
                        static _ => throw new InvalidOperationException("cannot run the scenario")),
                ]).ExitCode;
        });

        yield return Reaches("audio", ExitCode.Ok, "a pack set whose sounds all load", static () =>
        {
            using var packs = PackFolder.Create();
            return TheBinary(["audio", packs.Pack("base", PackFolder.Manifest("base")), "--json"]);
        });

        yield return Reaches("audio", ExitCode.ContentFaults, "a sound whose file no pack holds", static () =>
        {
            using var packs = PackFolder.Create();
            return TheBinary(["audio", TheEnginesAudioPack, packs.Pack(
                "sounds",
                PackFolder.Manifest("sounds"),
                ("defs/audio.json", AnAudioDefNamingAFileNoPackHolds)), "--json"]);
        });

        yield return Reaches(
            "audio", ExitCode.UsageError, "no pack whose sounds to load", static () => TheBinary(["audio"]));

        yield return Reaches("audio", ExitCode.EngineError, "an archive another process holds open", static () =>
        {
            using var packs = PackFolder.Create();
            var archive = packs.Zip("mod", PackFolder.Manifest("mod"));
            using var held = new FileStream(archive, FileMode.Open, FileAccess.Read, FileShare.None);
            return TheBinary(["audio", archive, "--json"]);
        });

        yield return Reaches("bisect", ExitCode.Ok, "two recordings of the same run", static () =>
        {
            using var first = RunsFolder.Create();
            using var second = RunsFolder.Create();
            using var scenarios = ScenarioFolder.Create();
            var catalog = TheDriftingCatalog(TheOffsetThatWasRecorded);
            var scenario = scenarios.Write(TheDriftingScenario);
            return TheBinary(
                ["bisect", ARunOf(scenario, first, catalog), ARunOf(scenario, second, catalog), "--threads", OneThread],
                catalog);
        });

        yield return Reaches("bisect", ExitCode.DifferencesFound, "two runs of two seeds", static () =>
        {
            using var first = RunsFolder.Create();
            using var second = RunsFolder.Create();
            using var scenarios = ScenarioFolder.Create();
            var catalog = ThePairsCatalog(NeverThrows);
            return TheBinary(
                [
                    "bisect",
                    ARunOf(scenarios.Write(TheSeededScenario(TheSeedThatHolds)), first, catalog),
                    ARunOf(scenarios.Write(TheSeededScenario(TheSeedThatBreaks)), second, catalog),
                    "--threads",
                    OneThread,
                ],
                catalog);
        });

        yield return Reaches(
            "bisect", ExitCode.UsageError, "no runs to compare", static () => TheBinary(["bisect"]));

        yield return Reaches(
            "bisect",
            ExitCode.EngineError,
            "two runs whose system throws as they are re-simulated",
            static () =>
            {
                using var first = RunsFolder.Create();
                using var second = RunsFolder.Create();
                using var scenarios = ScenarioFolder.Create();
                return TheBinary(
                    [
                        "bisect",
                        ARunOf(scenarios.Write(TheSeededScenario(TheSeedThatHolds)), first, ThePairsCatalog(NeverThrows)),
                        ARunOf(
                            scenarios.Write(TheSeededScenario(TheSeedThatBreaks)),
                            second,
                            ThePairsCatalog(NeverThrows)),
                        "--threads",
                        OneThread,
                    ],
                    ThePairsCatalog(TheTickThePairPartsOn));
            });

        yield return Reaches(
            "call", ExitCode.Ok, "no method, which lists the methods", static () => TheBinary(["call"]));

        yield return Reaches(
            "call",
            ExitCode.UsageError,
            "an option no call takes",
            static () => TheBinary(["call", "world:tick", "--not-an-option"]));

        yield return Reaches("call", ExitCode.EngineError, "a runs folder holding no serve", static () =>
        {
            using var runs = RunsFolder.Create();
            return TheBinary(["call", "world:tick", "--runs", runs.Path]);
        });

        yield return Reaches("compare-pictures", ExitCode.Ok, "a picture compared with its own likeness", static () =>
        {
            using var pictures = PicturesFolder.Create();
            return TheBinary(
                ["compare-pictures", APlainPicture(pictures, "stored.png", 12), APlainPicture(pictures, "drawn.png", 12)]);
        });

        yield return Reaches(
            "compare-pictures",
            ExitCode.DifferencesFound,
            "two pictures of different shades",
            static () =>
            {
                using var pictures = PicturesFolder.Create();
                return TheBinary(
                    [
                        "compare-pictures",
                        APlainPicture(pictures, "stored.png", 12),
                        APlainPicture(pictures, "drawn.png", 200),
                    ]);
            });

        yield return Reaches(
            "compare-pictures",
            ExitCode.UsageError,
            "no pictures to compare",
            static () => TheBinary(["compare-pictures"]));

        yield return Reaches(
            "compare-pictures",
            ExitCode.EngineError,
            "a reference picture that is not there",
            static () =>
            {
                using var pictures = PicturesFolder.Create();
                return TheBinary(
                    ["compare-pictures", pictures.Under("gone.png"), APlainPicture(pictures, "drawn.png", 12)]);
            });

        yield return Reaches("content", ExitCode.Ok, "a pack set with no fault in it", static () =>
        {
            using var packs = PackFolder.Create();
            return TheBinary(["content", "validate", packs.Pack("base", PackFolder.Manifest("base")), "--json"]);
        });

        yield return Reaches("content", ExitCode.ContentFaults, "a pack path that is not there", static () =>
        {
            using var packs = PackFolder.Create();
            return TheBinary(["content", "validate", packs.PathOf("gone"), "--json"]);
        });

        yield return Reaches(
            "content",
            ExitCode.UsageError,
            "no pack to validate",
            static () => TheBinary(["content", "validate"]));

        yield return Reaches("content", ExitCode.EngineError, "an archive another process holds open", static () =>
        {
            using var packs = PackFolder.Create();
            var archive = packs.Zip("mod", PackFolder.Manifest("mod"));
            using var held = new FileStream(archive, FileMode.Open, FileAccess.Read, FileShare.None);
            return TheBinary(["content", "validate", archive, "--json"]);
        });

        yield return Reaches("content", ExitCode.NothingOfThatName, "an ID the loaded set has no def of", static () =>
        {
            using var packs = PackFolder.Create();
            var pack = packs.Pack("base", PackFolder.Manifest("base"));
            return TheBinary(["content", "def", "--id", "sample:nobody", pack, "--json"]);
        });

        yield return Reaches("diag", ExitCode.Ok, "a runs folder to write its report into", static () =>
        {
            using var runs = RunsFolder.Create();
            return TheBinary(["diag", "--runs", runs.Path, "--threads", OneThread]);
        });

        yield return Reaches(
            "diag", ExitCode.UsageError, "an option it does not have", static () => TheBinary(["diag", "--jsno"]));

        yield return Reaches("diff", ExitCode.Ok, "one world compared with itself", static () =>
        {
            using var runs = RunsFolder.Create();
            using var scenarios = ScenarioFolder.Create();
            var world = ASnapshotOf(TheOffsetThatWasRecorded, runs, scenarios);
            return TheBinary(["diff", world, world], TheDriftingCatalog(TheOffsetThatWasRecorded));
        });

        yield return Reaches("diff", ExitCode.DifferencesFound, "two worlds that are not the same", static () =>
        {
            using var runs = RunsFolder.Create();
            using var other = RunsFolder.Create();
            using var scenarios = ScenarioFolder.Create();
            return TheBinary(
                [
                    "diff",
                    ASnapshotOf(TheOffsetThatWasRecorded, runs, scenarios),
                    ASnapshotOf(AnotherOffset, other, scenarios),
                ],
                TheDriftingCatalog(TheOffsetThatWasRecorded));
        });

        yield return Reaches(
            "diff", ExitCode.UsageError, "no worlds to compare", static () => TheBinary(["diff"]));

        yield return Reaches("diff", ExitCode.EngineError, "a world file that is not there", static () =>
        {
            using var runs = RunsFolder.Create();
            using var scenarios = ScenarioFolder.Create();
            return TheBinary(
                ["diff", ASnapshotOf(TheOffsetThatWasRecorded, runs, scenarios), scenarios.PathOf("gone.snapshot")],
                TheDriftingCatalog(TheOffsetThatWasRecorded));
        });

        yield return Reaches(
            "hash-trail",
            ExitCode.Ok,
            "the engine trail and a file to write it to",
            static () =>
            {
                using var folder = TrailFolder.Create();
                return TheBinary(["hash-trail", "engine", "--out", folder.Trail]);
            },
            Slow: true);

        yield return Reaches(
            "hash-trail", ExitCode.UsageError, "no trail to write", static () => TheBinary(["hash-trail"]));

        yield return Reaches("hash-trail", ExitCode.EngineError, "a path under no folder", static () =>
        {
            using var folder = TrailFolder.Create();
            return TheBinary(
                ["hash-trail", "engine", "--out", Path.Combine(folder.Path, "no-such-folder", "trail.txt")]);
        });

        yield return Reaches("help", ExitCode.Ok, "nothing after its name", static () => TheBinary(["help"]));

        yield return Reaches(
            "help", ExitCode.UsageError, "an option it does not have", static () => TheBinary(["help", "--verbose"]));

        yield return Reaches("info", ExitCode.Ok, "nothing after its name", static () => TheBinary(["info"]));

        yield return Reaches(
            "info", ExitCode.UsageError, "an option it does not have", static () => TheBinary(["info", "--jsno"]));

        // The one way a machine whose SDL works can be made to give no graphics device at all: SDL's own
        // variable names a driver no backend has, and a driver named there stands alone with nothing behind
        // it to fall back to (GpuStart.OrderFor). Nothing else in this suite creates a GPU device, so the
        // variable is this row's for as long as it runs.
        yield return Reaches(
            "info",
            ExitCode.EngineError,
            "--gpu where SDL's own variable names a driver no backend has",
            static () =>
            {
                var driverFromTheShell = SdlEnvironmentVariable(GpuDriverVariable);
                try
                {
                    SetSdlEnvironmentVariable(GpuDriverVariable, NoBackendHasThisName);
                    return TheBinary(["info", "--gpu", "--json"]);
                }
                finally
                {
                    SetSdlEnvironmentVariable(GpuDriverVariable, driverFromTheShell);
                }
            });

        yield return Reaches("inspect", ExitCode.Ok, "a world file to summarise", static () =>
        {
            using var runs = RunsFolder.Create();
            using var scenarios = ScenarioFolder.Create();
            return TheBinary(
                ["inspect", ASnapshotOf(TheOffsetThatWasRecorded, runs, scenarios)],
                TheDriftingCatalog(TheOffsetThatWasRecorded));
        });

        yield return Reaches(
            "inspect",
            ExitCode.NothingInTheSnapshot,
            "a query naming a store the world has not got",
            static () =>
            {
                using var runs = RunsFolder.Create();
                using var scenarios = ScenarioFolder.Create();
                return TheBinary(
                    ["inspect", ASnapshotOf(TheOffsetThatWasRecorded, runs, scenarios), "nosuch:store/0/0"],
                    TheDriftingCatalog(TheOffsetThatWasRecorded));
            });

        yield return Reaches(
            "inspect", ExitCode.UsageError, "no world file to look at", static () => TheBinary(["inspect"]));

        yield return Reaches("inspect", ExitCode.EngineError, "a world file that is not there", static () =>
        {
            using var scenarios = ScenarioFolder.Create();
            return TheBinary(["inspect", scenarios.PathOf("gone.snapshot")]);
        });

        yield return Reaches("report", ExitCode.Ok, "a folder no run has crashed in", static () =>
        {
            using var reports = CrashReportsFolder.Create();
            return TheBinary(["report", "list", "--reports", reports.Path, "--json"]);
        });

        yield return Reaches(
            "report", ExitCode.UsageError, "neither a listing nor a report to read", static () =>
                TheBinary(["report"]));

        yield return Reaches(
            "report", ExitCode.NothingOfThatName, "the id of a report the folder has not", static () =>
            {
                using var reports = CrashReportsFolder.Create();
                return TheBinary(
                    ["report", "read", "crash-20261201-000000-0a1b2c", "--reports", reports.Path]);
            });

        // A folder where the manifest should be: a refusal every system gives the same way, as the crash
        // smoke's own "nowhere to write a report" is (CrashSmokeTests).
        yield return Reaches("report", ExitCode.EngineError, "a manifest nothing can open", static () =>
        {
            using var reports = CrashReportsFolder.Create();
            var report = reports.Report("crash-20261201-000000-0a1b2c");
            Directory.CreateDirectory(Path.Combine(report, "crash.json"));
            return TheBinary(["report", "read", "crash-20261201-000000-0a1b2c", "--reports", reports.Path]);
        });

        yield return Reaches("replay", ExitCode.Ok, "the recording its own run left", static () =>
        {
            using var runs = RunsFolder.Create();
            using var scenarios = ScenarioFolder.Create();
            var catalog = TheDriftingCatalog(TheOffsetThatWasRecorded);
            var folder = ARunOf(scenarios.Write(TheDriftingScenario), runs, catalog);
            return TheBinary(["replay", Path.Combine(folder, RunFiles.Replay), "--threads", OneThread], catalog);
        });

        yield return Reaches(
            "replay",
            ExitCode.ScenarioFailed,
            "a recording whose world drifts when it is played again",
            static () =>
            {
                using var runs = RunsFolder.Create();
                using var scenarios = ScenarioFolder.Create();
                var folder = ARunOf(
                    scenarios.Write(TheDriftingScenario), runs, TheDriftingCatalog(TheOffsetThatWasRecorded));
                return TheBinary(
                    ["replay", Path.Combine(folder, RunFiles.Replay), "--threads", OneThread],
                    TheDriftingCatalog(AnotherOffset));
            });

        yield return Reaches(
            "replay", ExitCode.UsageError, "no recording to play back", static () => TheBinary(["replay"]));

        yield return Reaches(
            "replay",
            ExitCode.EngineError,
            "a recording whose system throws when it is played again",
            static () =>
            {
                using var runs = RunsFolder.Create();
                using var scenarios = ScenarioFolder.Create();
                var folder = ARunOf(
                    scenarios.Write(TheThrowingScenario),
                    runs,
                    new ModuleCatalog(() => new ThrowingModule(NeverThrows)));
                return TheBinary(
                    ["replay", Path.Combine(folder, RunFiles.Replay), "--threads", OneThread],
                    new ModuleCatalog(() => new ThrowingModule(ThrowsOnTheFourthTick)));
            });

        yield return Reaches(
            "rules", ExitCode.Ok, "the sample rules to print", static () => TheBinary(["rules", "samples", "--json"]));

        yield return Reaches(
            "rules", ExitCode.UsageError, "no samples to print", static () => TheBinary(["rules"]));

        yield return Reaches("run", ExitCode.Ok, "a scenario every claim of which holds", static () =>
        {
            using var runs = RunsFolder.Create();
            using var scenarios = ScenarioFolder.Create();
            return TheBinary(
                ["run", scenarios.Write(TheDriftingScenario), "--runs", runs.Path, "--threads", OneThread],
                TheDriftingCatalog(TheOffsetThatWasRecorded));
        });

        yield return Reaches("run", ExitCode.ScenarioFailed, "a scenario whose claim cannot hold", static () =>
        {
            using var runs = RunsFolder.Create();
            using var scenarios = ScenarioFolder.Create();
            return TheBinary(
                ["run", scenarios.Write(TheClaimingScenario), "--runs", runs.Path, "--threads", OneThread],
                TheDriftingCatalog(AnotherOffset));
        });

        yield return Reaches(
            "run", ExitCode.UsageError, "no scenario to run", static () => TheBinary(["run"]));

        yield return Reaches("run", ExitCode.EngineError, "a scenario whose system throws", static () =>
        {
            using var runs = RunsFolder.Create();
            using var scenarios = ScenarioFolder.Create();
            return TheBinary(
                ["run", scenarios.Write(TheThrowingScenario), "--runs", runs.Path, "--threads", OneThread],
                new ModuleCatalog(() => new ThrowingModule(ThrowsOnTheFourthTick)));
        });

        yield return Reaches("serve", ExitCode.Ok, "a world a client stepped and then stopped", static () =>
            TheServeOf(TheDriftingScenario, TheDriftingCatalog(TheOffsetThatWasRecorded)));

        yield return Reaches(
            "serve",
            ExitCode.ScenarioFailed,
            "a world whose claim did not hold by the time it stopped",
            static () => TheServeOf(TheClaimingScenario, TheDriftingCatalog(AnotherOffset)));

        yield return Reaches(
            "serve", ExitCode.UsageError, "no scenario to serve", static () => TheBinary(["serve"]));

        yield return Reaches(
            "serve",
            ExitCode.EngineError,
            "a world whose system threw on the tick a client asked for",
            static () => TheServeOf(TheThrowingScenario, new ModuleCatalog(() => new ThrowingModule(0))));

        yield return Reaches("settings", ExitCode.Ok, "a setting of the engine's own set to a value it takes", static () =>
        {
            using var folder = SettingsFolder.Create();
            return TheBinary(
                ["settings", "set", "--id", TheScaleSetting, "--value", "150", "--folder", folder.Path]);
        });

        yield return Reaches(
            "settings",
            ExitCode.UsageError,
            "a scale outside the range it was declared with",
            static () =>
            {
                using var folder = SettingsFolder.Create();
                return TheBinary(
                    ["settings", "set", "--id", TheScaleSetting, "--value", "9999", "--folder", folder.Path]);
            });

        // A folder that is really a file: the save cannot create it, which the write thread reports as the
        // engine's own failure and not as anything wrong with the command line.
        yield return Reaches("settings", ExitCode.EngineError, "a settings folder that cannot be written", static () =>
        {
            using var folder = SettingsFolder.Create();
            var inTheWay = folder.FilePath(SettingsFile.Name);
            File.WriteAllText(inTheWay, string.Empty);
            return TheBinary(
                ["settings", "set", "--id", TheScaleSetting, "--value", "150", "--folder", inTheWay]);
        });

        yield return Reaches(
            "settings",
            ExitCode.NothingOfThatName,
            "a setting nothing in this binary declares",
            static () =>
            {
                using var folder = SettingsFolder.Create();
                return TheBinary(["settings", "read", "--id", "economicon:no-such-setting", "--folder", folder.Path]);
            });

        yield return Reaches("new-game", ExitCode.Ok, "a game folder that is not there yet", static () =>
        {
            using var folder = NewGameFolder.Create();
            return TheBinary(["new-game", folder.Game, "--json"]);
        });

        yield return Reaches("new-game", ExitCode.UsageError, "a game folder that already holds files", static () =>
        {
            using var folder = NewGameFolder.Create();
            Directory.CreateDirectory(folder.Game);
            File.WriteAllText(Path.Combine(folder.Game, "notes.txt"), string.Empty);
            return TheBinary(["new-game", folder.Game]);
        });

        // A game folder whose own folder is really a file: nothing about the command line is wrong and the
        // folder holds nothing, so making it is what cannot be done.
        yield return Reaches("new-game", ExitCode.EngineError, "a game folder that cannot be made", static () =>
        {
            using var folder = NewGameFolder.Create();
            var inTheWay = folder.PathOf("in-the-way");
            File.WriteAllText(inTheWay, string.Empty);
            return TheBinary(["new-game", Path.Combine(inTheWay, "game")]);
        });

        yield return Reaches("sweep", ExitCode.Ok, "a range of seeds every world of which holds", static () =>
        {
            using var runs = RunsFolder.Create();
            using var scenarios = ScenarioFolder.Create();
            return TheBinary(
                ["sweep", scenarios.Write(TheDriftingScenario), "--seeds", "1..2", "--runs", runs.Path, "--threads", OneThread],
                TheDriftingCatalog(TheOffsetThatWasRecorded));
        });

        yield return Reaches("sweep", ExitCode.ScenarioFailed, "a range one world of which fails a claim", static () =>
        {
            using var runs = RunsFolder.Create();
            using var scenarios = ScenarioFolder.Create();
            return TheBinary(
                ["sweep", scenarios.Write(TheSeedScenario), "--seeds", "1..2", "--runs", runs.Path, "--threads", OneThread],
                new ModuleCatalog(() => new SeedWorldModule()));
        });

        yield return Reaches(
            "sweep", ExitCode.UsageError, "no seeds to sweep", static () => TheBinary(["sweep"]));

        yield return Reaches("sweep", ExitCode.EngineError, "a range one world of which throws", static () =>
        {
            using var runs = RunsFolder.Create();
            using var scenarios = ScenarioFolder.Create();
            return TheBinary(
                ["sweep", scenarios.Write(TheSeedScenario), "--seeds", "1..3", "--runs", runs.Path, "--threads", OneThread],
                new ModuleCatalog(() => new SeedWorldModule(breaksOnSeed: 3)));
        });
    }

    private static (string Verb, int Code, string Input, Func<int> Run, bool Slow) Reaches(
        string verb, int code, string input, Func<int> run, bool Slow = false) => (verb, code, input, run, Slow);

    private static TestCaseData AsACase((string Verb, int Code, string Input, Func<int> Run, bool Slow) reach) =>
        new(reach.Verb, reach.Code, reach.Input, reach.Run);

    private static string[] ThePairsOfTheTable() =>
        [.. TheReaches().Select(static reach => $"{reach.Verb} {reach.Code}").Order(StringComparer.Ordinal)];

    private static string[] ThePairsOfTheBinary() =>
    [
        .. Verbs.All
            .SelectMany(static verb => verb.ExitCodes.Select(exit => $"{verb.Name} {exit.Code}"))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal),
    ];

    // A tiny picture of one shade, which is all a comparison needs to reach its codes.
    private static string APlainPicture(PicturesFolder pictures, string name, byte shade)
    {
        var path = pictures.Under(name);
        var pixels = new byte[APictureSide * APictureSide * 4];
        Array.Fill(pixels, shade);
        using var file = File.Create(path);
        new PngEncoder().WriteRgba(file, APictureSide, APictureSide, pixels);
        return path;
    }

    private static ModuleCatalog TheDriftingCatalog(long offset) => new(() => new DriftingModule(offset));

    // The modules the two runs a bisect compares are built from, with the tick the second one throws on.
    private static ModuleCatalog ThePairsCatalog(int throwsAt) =>
        new(() => new SeedWorldModule(), () => new ThrowingModule(throwsAt));

    private static int TheBinary(string[] arguments) => TheBinary(arguments, ModuleCatalog.OfTheEngine);

    private static int TheBinary(string[] arguments, ModuleCatalog catalog)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        return Program.Run(arguments, output, error, new FakeClock(Now), catalog);
    }

    // The folder a run of this scenario left, which is what a bisect, a replay or an inspect is given.
    private static string ARunOf(string scenario, RunsFolder runs, ModuleCatalog catalog, params string[] more)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Program.Run(
            ["run", scenario, "--runs", runs.Path, "--threads", OneThread, .. more],
            output,
            error,
            new FakeClock(Now),
            catalog);
        Assert.That(
            (exitCode, error.ToString()),
            Is.EqualTo((ExitCode.Ok, string.Empty)),
            "the run a verb is given here has to be one that happened");
        return runs.Runs()[0];
    }

    // The world a run ended with, written out for econ diff and econ inspect to answer on.
    private static string ASnapshotOf(long offset, RunsFolder runs, ScenarioFolder scenarios) => Path.Combine(
        ARunOf(scenarios.Write(TheDriftingScenario), runs, TheDriftingCatalog(offset), "--snapshot"),
        RunFiles.Snapshot);

    // A serve a client steps once and then stops, which is the only way a serve leaves anything but a usage
    // error: whatever the tick did, the code comes from the run the serve finishes.
    private static int TheServeOf(string scenario, ModuleCatalog catalog)
    {
        using var runs = RunsFolder.Create();
        using var scenarios = ScenarioFolder.Create();
        using var serving = Serving.Start(
            ["serve", scenarios.Write(scenario), "--runs", runs.Path, "--threads", OneThread],
            runs,
            new FakeClock(Now),
            catalog);
        using (var client = ControlCaller.ConnectTo(serving.Folder))
        {
            _ = client.Call("world:step");
            _ = client.Call("host:stop", id: 2);
        }

        return serving.WaitForItToEnd();
    }

    // A world whose one store holds the tick and an offset: the same inputs give the same world, unless the
    // catalog hands out another offset, and then it drifts at the first tick.
    private static string TheDriftingScenario => $$"""
        {
          "formatVersion": 2,
          "name": "test:exit-codes",
          "modules": [{ "id": "{{DriftingModule.Named}}", "version": "1.0.0" }],
          "seed": 7,
          "ticks": 4,
          "settings": { "checkpointInterval": 1 },
          "assertions": []
        }
        """;

    // The same world with a claim on that store that holds for the offset it was recorded with alone.
    private static string TheClaimingScenario => $$"""
        {
          "formatVersion": 2,
          "name": "test:exit-codes-claim",
          "modules": [{ "id": "{{DriftingModule.Named}}", "version": "1.0.0" }],
          "seed": 7,
          "ticks": 4,
          "settings": { "checkpointInterval": 1 },
          "assertions": [{ "select": "{{DriftingModule.Drift}}/0/0", "expected": 3 }]
        }
        """;

    // A world told apart by its seed, with a claim that holds for one seed of a sweep and no other.
    private static string TheSeedScenario => $$"""
        {
          "formatVersion": 2,
          "name": "test:exit-codes-seeds",
          "modules": [{ "id": "{{SeedWorldModule.Named}}", "version": "1.0.0" }],
          "seed": 99,
          "ticks": 3,
          "settings": { "checkpointInterval": 1 },
          "assertions": [{ "select": "{{SeedWorldModule.Seed}}/0/0", "expected": 1 }]
        }
        """;

    // The seed-told-apart world with no claim, at the seed it is given: two runs of it at two seeds part
    // ways at the first tick and each still plays its own recording back, which is the pair a bisect wants.
    // Its second module throws on no tick as the pair is recorded, and on the first as the pair is searched.
    private static string TheSeededScenario(int seed) => $$"""
        {
          "formatVersion": 2,
          "name": "test:exit-codes-bisect",
          "modules": [
            { "id": "{{SeedWorldModule.Named}}", "version": "1.0.0" },
            { "id": "{{ThrowingModule.Named}}", "version": "1.0.0" }
          ],
          "seed": {{seed}},
          "ticks": 3,
          "settings": { "checkpointInterval": 1 },
          "assertions": []
        }
        """;

    // A world whose one system throws on the tick the module was built with, and a checkpoint every tick so
    // a playback of it compares the ticks before that one.
    private static string TheThrowingScenario => $$"""
        {
          "formatVersion": 2,
          "name": "test:exit-codes-throws",
          "modules": [{ "id": "{{ThrowingModule.Named}}", "version": "1.0.0" }],
          "seed": 7,
          "ticks": 6,
          "settings": { "checkpointInterval": 1 },
          "assertions": []
        }
        """;
}
