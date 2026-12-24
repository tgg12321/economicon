// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.Sim;
using Economicon.Testing;
using IdleGame;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The two mods run together, from the scenario file the C# mod ships: the game's pack, the data mod and the
/// built C# mod in one world. The scenario's own claims hold, the run ends on one hash whatever the host's
/// thread count is and whether it is played or replayed, a bot plays a hundred thousand ticks of that world
/// with the rules checked every tick without it ever going backwards, and a warmed tick of it allocates
/// nothing (work/m7-idle-mods/goal.md, "Together" and "Performance").
/// </summary>
public partial class IdleGameCodeModBuildTests
{
    /// <summary>The data mod, which changes the game's numbers and adds content with no code at all.</summary>
    private static string TheDataModsPack => Path.Combine(Worktree.Root, "samples", "IdleGameMod", "pack");

    /// <summary>
    /// The scenario the mod ships beside its pack and its readme, naming all three packs by paths relative to
    /// itself, so the file that runs here is the file the mod's folder holds. Beside the pack rather than in
    /// a scenarios/ folder: the engine publishes every <c>samples/*/scenarios/*.json</c> beside its binary and
    /// names no sample folder while doing it, and a scenario naming a pack the mod kit only lays out at build
    /// time cannot be run from there (progress.md, T5).
    /// </summary>
    private const string ScenarioFile = "both-mods.json";

    /// <summary>The three packs in the order the loader puts them in: the game, then its two mods by ID.</summary>
    private static readonly string[] TheGameAndBothMods = ["idle", "idle.code", "idle.mod"];

    /// <summary>The thread counts one run's hash has to be the same at (.claude/rules/determinism.md).</summary>
    private static readonly string[] OneTwoEightAndThirtyTwoThreads = ["1", "2", "8", "32"];

    /// <summary>
    /// How many ticks the bot plays of that world. The number the goal names: long enough for the greedy
    /// bot to start the run over several times and for every curve of both mods to be climbed.
    /// </summary>
    private const int SoakTicks = 100_000;

    /// <summary>
    /// How much scrap the heap holds and how much has been taken out of it, as the mod's store keeps them:
    /// the two columns of its one row, in the order <c>idle.code:heap/0/0</c> and <c>/0/1</c> read them.
    /// </summary>
    private const int ScrapInTheHeapColumn = 0;
    private const int ScrapTakenOutColumn = 1;

    /// <summary>The row of the restarts store the game's one restart holds, which no mod here adds to.</summary>
    private const int TheOnlyRestart = 0;

    /// <summary>
    /// The install the runs below read, made on the first case that asks for one: a build that failed is
    /// reported by the case that builds, so nothing here is laid out before it is needed.
    /// </summary>
    private readonly ScratchFolder _installed = ScratchFolder.Create();

    private bool _modsAreInstalled;

    [OneTimeTearDown]
    public void RemoveTheInstalledMods() => _installed.Dispose();

    // The bug this catches: the two mods loading alone but not together - a def of one that the other's
    // change leaves dangling, a module pair the world cannot be built from, a claim of the game's that a
    // changed number breaks - which the single-mod runs beside this one cannot see.
    [Test]
    public async Task Run_OfTheScenarioTheModShips_PlaysTheGameTheDataModAndTheCodeModTogether()
    {
        var report = await TheBothModsRunAsync();

        var invariants = report.GetProperty("invariants");
        Assert.Multiple(() =>
        {
            Assert.That(report.GetProperty("pass").GetBoolean(), Is.True, TheClaimsThatFailedIn(report));
            Assert.That(report.GetProperty("commands").GetProperty("rejected").GetInt32(), Is.Zero);
            Assert.That(report.GetProperty("ruleFailures").GetProperty("total").GetInt32(), Is.Zero);
            Assert.That(invariants.GetProperty("interval").GetInt32(), Is.EqualTo(1), "a rule went unchecked");
            Assert.That(
                invariants.GetProperty("checks").GetInt32(),
                Is.EqualTo(report.GetProperty("scenario").GetProperty("ticks").GetInt32()));
            Assert.That(TheHashTrailIn(report), Is.Not.Empty, "the run took no checkpoint");
        });
    }

    // The bug this catches: a mod the content check takes beside the game but not beside the other mod - a
    // dependency either one got wrong, a change of the data mod's over a def the code mod's pack adds.
    [Test]
    public async Task ContentCheck_OfTheThreeInstalledPacks_LoadsTheGameAndThenBothMods()
    {
        TheScenarioOfBothMods();
        var validate = await Command.RunAsync(
            Worktree.Root,
            BuildTimeout,
            "dotnet",
            [Econ, "content", "validate", .. TheInstalledPacks(), "--json"]);

        using var report = JsonDocument.Parse(validate.StandardOutput);
        Assert.Multiple(() =>
        {
            Assert.That(validate.ExitCode, Is.Zero, validate.Output);
            Assert.That(report.RootElement.GetProperty("defsChecked").GetBoolean(), Is.True, validate.Output);
            Assert.That(PackIdsIn(report), Is.EqualTo(TheGameAndBothMods), validate.Output);
        });
    }

    // The bug this catches: a tick of either mod whose split work reads a result the chunk count decides - a
    // reduction combined out of chunk order, a per-worker buffer that leaks into state - which a run made and
    // played on one thread count never shows.
    [Test]
    public async Task Run_OfTheScenarioTheModShips_EndsOnOneHash_AtOneTwoEightAndThirtyTwoThreads()
    {
        var hashes = new List<string>();
        foreach (var threads in OneTwoEightAndThirtyTwoThreads)
        {
            hashes.Add(TheHashTrailIn(await TheBothModsRunAsync(threads))[^1]);
        }

        TestContext.Out.WriteLine($"both mods end on {hashes[0]}");
        Assert.That(hashes, Is.All.EqualTo(hashes[0]));
    }

    // The bug this catches: state of either mod that a replay cannot rebuild from the commands alone - a
    // value read off the clock, a draw not keyed by the seed - so a saved run of a modded game plays back
    // into a world nobody else reaches.
    [Test]
    public async Task Replay_OfTheRunOfThatScenario_EndsOnTheHashTheRunEndedOn()
    {
        using var runs = ScratchFolder.Create();
        var scenario = TheScenarioOfBothMods();
        var run = await EconRunAsync(scenario, runs);
        Assert.That(run.ExitCode, Is.Zero, run.Output);
        var folder = TheOneRunFolder(runs);
        var ranTo = TheHashTrailIn(TheReportIn(folder))[^1];

        var replay = await Command.RunAsync(
            Worktree.Root,
            BuildTimeout,
            "dotnet",
            [
                Econ, "replay", Path.Combine(folder, "replay.erpl"), "--json",

                // Played back on a thread count the recording was not made on: the scenario fixes its own at
                // two, so a checkpoint the split work decided would differ here rather than agree by luck.
                "--threads", "8",
                .. TheInstalledPacks().SelectMany(pack => new[] { "--pack", pack }),
            ]);

        using var played = JsonDocument.Parse(replay.StandardOutput);
        Assert.Multiple(() =>
        {
            Assert.That(replay.ExitCode, Is.Zero, replay.Output);
            Assert.That(played.RootElement.GetProperty("pass").GetBoolean(), Is.True, replay.Output);
            Assert.That(played.RootElement.GetProperty("finalHash").GetString(), Is.EqualTo(ranTo));
        });
    }

    // The bug this catches: either mod holding up over a few hundred ticks and not over a run's worth of them
    // - a count that overflows, a curve that stops climbing, a rule the game breaks only once a bot has built
    // everything - and the mod's own heap going backwards, which is state a player would watch undo itself.
    [Test]
    public void Bot_PlayingAHundredThousandTicksOfThatWorld_NeverLetsItGoBackwards()
    {
        using var game = new ModdedWorld([TheGamesPack, TheDataModsPack, TheBuiltPack()]);
        var bot = new GreedyBot(game.World, game.Defs);
        var forward = new TheRunsProgress(game.World);

        game.Advance(SoakTicks, () => bot.Play(), forward.Watch);

        TestContext.Out.WriteLine(
            FormattableString.Invariant(
                $"{SoakTicks} ticks: {forward.Salvaged} units salvaged, {forward.Restarts} restarts, {game.Refusals} commands refused"));
        Assert.Multiple(() =>
        {
            Assert.That(forward.WentBackwardsAtTick, Is.Null, "the run went backwards");
            Assert.That(forward.Salvaged, Is.EqualTo(SoakTicks * ScrapEachTick));
            Assert.That(forward.Restarts, Is.Positive, "the bot never got far enough to start the run over");
        });
    }

    // The bug this catches: a mod's tick that allocates only beside another mod's content - a row count the
    // data mod grows past a buffer sized for the game's own, a span copied because a def list is longer -
    // which is a garbage collection in a player's frame for installing two mods rather than one.
    [Test]
    public void WarmedTick_OfAWorldOfTheGameAndBothMods_AllocatesNothing()
    {
        using var world = new ModdedWorld([TheGamesPack, TheDataModsPack, TheBuiltPack()]);

        var bytes = Allocation.Measure(WarmUpTicks, MeasuredTicks, _ => world.World.Advance());

        Assert.That(bytes, Is.Zero);
    }

    /// <summary>The report of a run of the shipped scenario, at <paramref name="threads"/> worker threads.</summary>
    private async Task<JsonElement> TheBothModsRunAsync(string? threads = null)
    {
        using var runs = ScratchFolder.Create();
        string[] more = threads is null ? [] : ["--threads", threads];
        var run = await EconRunAsync(TheScenarioOfBothMods(), runs, more);
        Assert.That(run.ExitCode, Is.Zero, run.Output);
        return TheReportIn(TheOneRunFolder(runs));
    }

    /// <summary>The three packs as the scenario's own paths resolve them, in the order it names them.</summary>
    private string[] TheInstalledPacks() =>
    [
        Path.Combine(_installed.Root, ModFolder, "pack"),
        Path.Combine(_installed.Root, "IdleGame", "pack"),
        Path.Combine(_installed.Root, "IdleGameMod", "pack"),
    ];

    /// <summary>Every claim of the run that did not hold, as what it selected and what it found.</summary>
    private static string TheClaimsThatFailedIn(JsonElement report) =>
        string.Join(
            "; ",
            report.GetProperty("assertions").EnumerateArray()
                .Where(claim => !claim.GetProperty("pass").GetBoolean())
                .Select(claim =>
                    $"{claim.GetProperty("select").GetString()} = {claim.GetProperty("actual")}, " +
                    $"claimed {claim.GetProperty("expected")}"));

    private static JsonElement TheReportIn(string folder) =>
        JsonDocument
            .Parse(File.ReadAllBytes(Path.Combine(folder, "report.json")))
            .RootElement;

    /// <summary>The hash of every checkpoint the run took, in the order it took them.</summary>
    private static string[] TheHashTrailIn(JsonElement report) =>
    [
        .. report.GetProperty("hashTrail").EnumerateArray()
            .Select(checkpoint => checkpoint.GetProperty("hash").GetString()!),
    ];

    /// <summary>
    /// The shipped scenario, in a folder laid out as a player's install is: the three packs side by side
    /// under the folder names they are committed under, the C# mod's as the build laid it out. The scenario
    /// file itself is copied byte for byte, so the paths it resolves are its own and not this fixture's.
    /// </summary>
    private string TheScenarioOfBothMods()
    {
        if (!_modsAreInstalled)
        {
            _modsAreInstalled = true;
            Mirror(TheGamesPack, Path.Combine(_installed.Root, "IdleGame", "pack"));
            Mirror(TheDataModsPack, Path.Combine(_installed.Root, "IdleGameMod", "pack"));
            Mirror(TheBuiltPack(), Path.Combine(_installed.Root, ModFolder, "pack"));
            File.Copy(
                Path.Combine(Worktree.Root, "samples", ModFolder, ScenarioFile),
                Path.Combine(_installed.Root, ModFolder, ScenarioFile));
        }

        return Path.Combine(_installed.Root, ModFolder, ScenarioFile);
    }

    private static void Mirror(string from, string to)
    {
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            var copy = Path.Combine(to, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }
    }

    /// <summary>
    /// What a run of both mods has got through, watched at the end of every tick: the units the C# mod has
    /// ever salvaged - those standing in its heap and those taken out of it - and the times the game has been
    /// started over. Neither can fall in a run that moves forward, and the tick either first did, if one
    /// ever did, is what the soak reports.
    /// </summary>
    private sealed class TheRunsProgress(World world)
    {
        private readonly TableStore _heap = (TableStore)world.GetStore(new NamespacedId("idle.code:heap"));

        private readonly TableStore _restarts = (TableStore)world.GetStore(IdleModule.Restarted);

        internal long Salvaged { get; private set; }

        internal long Restarts { get; private set; }

        internal long? WentBackwardsAtTick { get; private set; }

        internal void Watch()
        {
            var salvaged = _heap.Read<long>(ScrapInTheHeapColumn)[0] + _heap.Read<long>(ScrapTakenOutColumn)[0];
            var restarts = _restarts.Read<long>(IdleModule.TimesTaken)[TheOnlyRestart];
            if (salvaged < Salvaged || restarts < Restarts)
            {
                WentBackwardsAtTick ??= world.Tick;
            }

            Salvaged = salvaged;
            Restarts = restarts;
        }
    }
}
