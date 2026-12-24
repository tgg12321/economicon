// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The world the built mod makes: the game's pack and the mod's run together, the mod's own store is written
/// every tick and answered by <c>econ inspect</c>, the mod's own command moves that store and an impossible
/// use of it is refused changing nothing, and a warmed tick of the two together allocates nothing
/// (work/m7-idle-mods/goal.md, "C# mod"; .claude/rules/performance.md).
/// </summary>
public partial class IdleGameCodeModBuildTests
{
    /// <summary>The mod's store and the two columns it keeps, as the mod's module registers them.</summary>
    private const string Heap = "idle.code:heap";
    private const string ScrapInTheHeap = $"{Heap}/0/0";
    private const string ScrapTakenOut = $"{Heap}/0/1";

    /// <summary>
    /// How much scrap the mod's system puts in the heap each tick, as <c>SalvageModule.ScrapEachTick</c>
    /// says. The mod is built outside this solution, so no test here can name that constant: the number is
    /// written again, and a change to one side fails the cases below.
    /// </summary>
    private const long ScrapEachTick = 3;

    /// <summary>The modules a world of the two packs is built from: the game's own, then the mod's.</summary>
    private const string TheGamesModule = "idle:game";
    private const string TheModsModule = "idle.code:salvage";

    /// <summary>The mod's own command, and why it refuses an order the heap cannot fill.</summary>
    private const string TakeScrap = "idle.code:take-scrap";
    private const string NotInTheHeap = "idle.code:not-in-the-heap";

    /// <summary>Ten units of scrap and a million of it, as the byte format writes a payload of one count.</summary>
    private const string TenUnits = "0a00000000000000";
    private const string AMillionUnits = "40420f0000000000";

    // How many ticks the runs below take, and which tick the scripted command is sent after. The heap holds
    // at least fifteen units by then, so ten is an order it can fill and a million is one no run of this
    // length can, whichever way round the tick runs its salvaging and its commands.
    private const int Ticks = 10;
    private const int AfterTick = 5;

    // A tick of this world is a handful of long additions over a few rows; a hundred of them settle any
    // one-off cost the first warmed tick still carries.
    private const int WarmUpTicks = 100;
    private const int MeasuredTicks = 100;

    /// <summary>
    /// How many workshops a world of these runs may hold at once: the game founds a handful of its own and
    /// these runs buy none, so this is room to spare. A run that names none gets one entity and the game's
    /// own founding fails on its first tick.
    /// </summary>
    private const int Workshops = 512;

    // The bug this catches: a mod whose pack loads but whose module registers nothing a tick runs, so the
    // state it is supposed to keep never changes - which a content check cannot see at all.
    [Test]
    public async Task Run_OfTheGamesPackAndTheMod_WritesTheModsStoreEveryTick()
    {
        var shortRun = await TheHeapAfterAsync(7);
        var longRun = await TheHeapAfterAsync(13);

        Assert.Multiple(() =>
        {
            Assert.That(shortRun, Is.EqualTo(7 * ScrapEachTick));
            Assert.That(longRun, Is.EqualTo(13 * ScrapEachTick));
        });
    }

    // The bug this catches: a command type a mod's module registers that no run can actually send - a payload
    // the engine cannot read, an action that never reaches the store, a store the action may not write.
    [Test]
    public async Task Command_OfTheModsOwn_TakesTheScrapItAsksForOutOfTheHeap()
    {
        var report = await TheRunAsync(Ticks, TenUnits, taken: 10);

        var commands = report.GetProperty("commands");
        Assert.Multiple(() =>
        {
            Assert.That(commands.GetProperty("rejected").GetInt32(), Is.Zero);
            Assert.That(commands.GetProperty("applied").GetInt32(), Is.EqualTo(1));
            Assert.That(ClaimedValue(report, ScrapInTheHeap), Is.EqualTo((Ticks * ScrapEachTick) - 10));
            Assert.That(ClaimedValue(report, ScrapTakenOut), Is.EqualTo(10));
        });
    }

    // The bug this catches: a mod's action that writes before it checks, so an order the world cannot fill
    // still moves its state - and a player or a peer of a lockstep game sees a world nobody else does.
    [Test]
    public async Task Command_AskingForMoreScrapThanTheHeapHolds_IsRefused_AndChangesNothing()
    {
        var report = await TheRunAsync(Ticks, AMillionUnits, taken: 0);

        var commands = report.GetProperty("commands");
        Assert.Multiple(() =>
        {
            Assert.That(commands.GetProperty("applied").GetInt32(), Is.Zero);
            Assert.That(commands.GetProperty("rejected").GetInt32(), Is.EqualTo(1));
            Assert.That(TheRefusals(report), Is.EqualTo(new[] { (TakeScrap, NotInTheHeap) }));
            Assert.That(ClaimedValue(report, ScrapInTheHeap), Is.EqualTo(Ticks * ScrapEachTick));
            Assert.That(ClaimedValue(report, ScrapTakenOut), Is.Zero);
        });
    }

    // The bug this catches: a mod whose tick allocates - a span copied, a boxed value, a list grown - which
    // is a garbage collection in a game's frame and the one cost a mod can impose on every player of it.
    [Test]
    public void WarmedTick_OfAWorldOfTheGameAndTheMod_AllocatesNothing()
    {
        using var world = new ModdedWorld([TheGamesPack, TheBuiltPack()]);

        var bytes = Allocation.Measure(WarmUpTicks, MeasuredTicks, _ => world.World.Advance());

        Assert.That(bytes, Is.Zero);
    }

    /// <summary>What the heap holds after a run of <paramref name="ticks"/> ticks, as econ inspect answers it.</summary>
    private async Task<long> TheHeapAfterAsync(int ticks)
    {
        using var runs = ScratchFolder.Create();
        var scenario = runs.Write($"ticks-{ticks}.json", TheScenario(ticks, command: null, taken: 0));
        var run = await EconRunAsync(scenario, runs, "--snapshot");
        Assert.That(run.ExitCode, Is.Zero, run.Output);

        var snapshot = Path.Combine(TheOneRunFolder(runs), "world.snapshot");
        var inspect = await Command.RunAsync(
            Worktree.Root,
            BuildTimeout,
            "dotnet",
            [
                Econ, "inspect", snapshot, ScrapInTheHeap, "--json",

                // The mod's store is a store of the mod's module, and that module comes off the mod's own
                // pack: a snapshot of a modded world is read in a world of the packs it was built from.
                "--pack", TheGamesPack, "--pack", TheBuiltPack(),
            ]);
        Assert.That(inspect.ExitCode, Is.Zero, inspect.Output);
        using var answer = JsonDocument.Parse(inspect.StandardOutput);
        return answer.RootElement.GetProperty("value").GetInt64();
    }

    /// <summary>
    /// The report of a run that sends the mod's command with <paramref name="payload"/> and claims the heap
    /// ends with <paramref name="taken"/> units out of it.
    /// </summary>
    private async Task<JsonElement> TheRunAsync(int ticks, string payload, long taken)
    {
        using var runs = ScratchFolder.Create();
        var scenario = runs.Write($"command-{payload}.json", TheScenario(ticks, payload, taken));
        var run = await EconRunAsync(scenario, runs);
        Assert.That(run.ExitCode, Is.Zero, run.Output);
        return JsonDocument
            .Parse(File.ReadAllBytes(Path.Combine(TheOneRunFolder(runs), "report.json")))
            .RootElement;
    }

    private static Task<CommandResult> EconRunAsync(string scenario, ScratchFolder runs, params string[] more) =>
        Command.RunAsync(
            Worktree.Root,
            BuildTimeout,
            "dotnet",
            [Econ, "run", scenario, "--runs", runs.Root, "--json", .. more]);

    private static string TheOneRunFolder(ScratchFolder runs) =>
        Directory.EnumerateDirectories(runs.Root).Single();

    /// <summary>What the run's claims found at <paramref name="select"/>, which every claim here holds.</summary>
    private static long ClaimedValue(JsonElement report, string select) =>
        report.GetProperty("assertions").EnumerateArray()
            .Single(claim => string.Equals(claim.GetProperty("select").GetString(), select, StringComparison.Ordinal))
            .GetProperty("actual").GetInt64();

    /// <summary>Every command the run refused, as the type asked for and the reason it was refused.</summary>
    private static (string Type, string Reason)[] TheRefusals(JsonElement report) =>
    [
        .. report.GetProperty("rejectedCommands").EnumerateArray()
            .Select(refused => (
                refused.GetProperty("type").GetString()!, refused.GetProperty("reason").GetString()!)),
    ];

    /// <summary>
    /// A scenario over the game's pack and the built mod, built from the two modules both packs bring, with
    /// the claims each case reads and the one command it sends where it sends one.
    /// </summary>
    private string TheScenario(int ticks, string? command, long taken) =>
        $$"""
        {
          "formatVersion": 3,
          "name": "idle:play-the-code-mod",
          "modules": [
            { "id": "{{TheGamesModule}}", "version": "1.0.0" },
            { "id": "{{TheModsModule}}", "version": "1.0.0" }
          ],
          "packs": ["{{Slashed(TheGamesPack)}}", "{{Slashed(TheBuiltPack())}}"],
          "seed": 7,
          "ticks": {{ticks}},
          "slots": 1,
          "settings": { "maximumEntities": {{Workshops}} },
          "commands": [
        {{(command is null
            ? string.Empty
            : $$"""    { "slot": 0, "afterTick": {{AfterTick}}, "type": "{{TakeScrap}}", "payload": "{{command}}" }""")}}
          ],
          "assertions": [
            { "select": "{{ScrapInTheHeap}}", "expected": {{(ticks * ScrapEachTick) - taken}} },
            { "select": "{{ScrapTakenOut}}", "expected": {{taken}} }
          ]
        }
        """;

    private static string Slashed(string path) => path.Replace('\\', '/');
}
