// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;
using Economicon.Core;
using Economicon.Persistence;
using Economicon.Session;
using Economicon.Sim;
using IdleGame;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// What a save and a fingerprint of the two mods are worth: a save made with both of them is refused when
/// either is gone and names the mod that is, a save read back with both still there carries the run on
/// through the checkpoints the run that never stopped took, the fingerprint moves when the data mod's
/// content, a mod's version or the C# mod's build moves, and two peers whose mods differ never reach their
/// first tick (work/m7-idle-mods/goal.md, "Saves are honest" and "Fingerprints differ").
/// </summary>
public partial class IdleGameCodeModBuildTests
{
    /// <summary>
    /// What a run exits with when the save it was given needs content this load has not: design section 6,
    /// the load reads nothing and names every pack and name that is gone.
    /// </summary>
    private const int SaveContentMissing = 3;

    /// <summary>
    /// What a run exits with when the save it was given is not of this build's modules. The engine's own code
    /// for a save it cannot work with is 3 (docs/formats/save-file.md), and <c>econ run</c> answers a save it
    /// cannot read at all with the usage code instead; the refusal and what it names are what this fixture
    /// holds to, and the code that one earns is a follow-up of its own (progress.md, T6).
    /// </summary>
    private const int UsageError = 2;

    /// <summary>
    /// Where the run is cut in two: past the last order the shipped scenario sends, so the leg that carries
    /// on sends none of its own. A scenario names its orders by the ticks of a run that starts at nothing
    /// (ScenarioFile), so an order still to come cannot be written into the leg that would reach it.
    /// </summary>
    private const int TicksBeforeTheSave = 1600;
    private const int TicksAfterIt = 400;

    /// <summary>
    /// How far a bot plays a world of both mods before it is saved and played on tick by tick: far enough for
    /// the bot to have bought workshops of both mods' kinds and filled the C# mod's heap.
    /// </summary>
    private const int TicksBeforeAWorldIsSaved = 48;

    /// <summary>How many slots and how many ticks ahead a shared game of these peers would play at.</summary>
    private const int OneSlot = 1;
    private const int TurnDelay = 2;

    /// <summary>The save of the run cut in two, written once and read by every case that opens one.</summary>
    private string? _save;

    // The bug this catches: a save of a game the data mod helped build quietly restoring into a world the mod
    // is gone from. The mod adds one good, recipe, workshop kind and upgrade and takes one of each away, so
    // the stores either side have exactly the same shape and their rows stand for other content: a load that
    // finds nothing missing pours one good's stock and prices into another and plays on.
    [Test]
    public async Task Save_OfBothMods_ReadWithoutTheDataMod_IsRefused_NamingThatPack()
    {
        var save = await TheSaveOfBothModsAsync();

        var run = await TheRunOfAsync(TheScenarioWithout("../IdleGameMod/pack", null), save);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(SaveContentMissing), run.Output);
            Assert.That(run.StandardError, Does.Contain("idle.mod"), run.Output);
            Assert.That(run.StandardError, Does.Contain("Nothing was loaded"), run.Output);
        });
    }

    // The bug this catches: a save of a game the C# mod's own system kept state for, read into a world
    // without that module, restoring a world that has no store to put the mod's state in.
    [Test]
    public async Task Save_OfBothMods_ReadWithoutTheCodeMod_IsRefused_NamingTheModuleThatIsGone()
    {
        var save = await TheSaveOfBothModsAsync();

        var run = await TheRunOfAsync(TheScenarioWithout("pack", TheModsModule), save);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(UsageError), run.Output);
            Assert.That(run.StandardError, Does.Contain(TheModsModule), run.Output);
            Assert.That(
                run.StandardError,
                Does.Contain("is in the save and not in this world"),
                run.Output);
        });
    }

    // The bug this catches: a world of both mods that a save cannot put back as it stood - state of either
    // mod the snapshot misses, or content numbering the restore does not rewrite - so a player who closes
    // the game and opens it again plays on in a world nobody else reaches.
    [Test]
    public async Task Run_ContinuedFromASaveOfBothMods_TakesEveryCheckpointTheUnbrokenRunTook()
    {
        var unbroken = TheTrailOf(await TheBothModsRunAsync());
        var save = await TheSaveOfBothModsAsync();

        using var runs = ScratchFolder.Create();
        var leg = TheLegOf(TicksAfterIt, "carries-on", keepsItsOrders: false);
        var run = await EconRunAsync(leg, runs, "--load", save);

        Assert.That(run.ExitCode, Is.Zero, run.Output);
        var carriedOn = TheTrailOf(TheReportIn(TheOneRunFolder(runs)));
        TestContext.Out.WriteLine(
            $"the continued run took {carriedOn.Count} of the unbroken run's {unbroken.Count} checkpoints");
        Assert.Multiple(() =>
        {
            Assert.That(carriedOn, Is.Not.Empty, "the continued run took no checkpoint");
            Assert.That(carriedOn, Is.SubsetOf(unbroken), "the continued run left the unbroken run's trail");
            Assert.That(
                carriedOn.Keys.Min(),
                Is.EqualTo(TicksBeforeTheSave),
                "the continued run's first checkpoint is not the tick the save was taken at");
        });
    }

    // The bug this catches: a world of both mods whose save puts it back one tick short of where it stood -
    // state of either mod the snapshot rounds off, or content numbering the restore leaves as it found it -
    // which the checkpoints of a run cannot see, because a run started from a save takes none at its own last
    // tick (progress.md, T6).
    [Test]
    public void SaveOfAWorldOfBothMods_LoadedAndPlayedOn_ReachesTheHashOfAWorldThatNeverStopped()
    {
        using var unbroken = TheWorldOfBothModsPlayedTo(TicksBeforeAWorldIsSaved);
        using var continued = TheWorldOfBothModsRestoredFrom(TheSaveOf(unbroken));
        unbroken.World.Advance();
        continued.World.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(continued.World.Tick, Is.EqualTo(unbroken.World.Tick));
            Assert.That(continued.World.FinalStateHash(), Is.EqualTo(unbroken.World.FinalStateHash()));
            Assert.That(
                continued.World.Tick,
                Is.EqualTo(TicksBeforeAWorldIsSaved + 1),
                "the save did not stand where the world stood when it was taken");
        });
    }

    // The bug this catches: a fingerprint blind to what a data mod actually says, so a player whose mod files
    // differ from another's by a price or a cost curve is taken for a player running the same game.
    [Test]
    public async Task Fingerprint_OfTheThreePacks_Differs_WhenTheDataModsContentChanges()
    {
        var asCommitted = await TheFingerprintOfTheInstallAsync();

        var changed = await TheFingerprintAfterAsync(
            Path.Combine("IdleGameMod", "pack", "defs", "changes.json"),
            content => content.Replace("\"costBase\": 400", "\"costBase\": 401", StringComparison.Ordinal));

        Assert.Multiple(() =>
        {
            Assert.That(ValueOf(changed), Is.Not.EqualTo(ValueOf(asCommitted)), "the fingerprint did not move");
            Assert.That(
                ContentHashOf(changed),
                Is.Not.EqualTo(ContentHashOf(asCommitted)),
                "the part of the fingerprint that is the content itself did not move");
            Assert.That(PackVersionsOf(changed), Is.EqualTo(PackVersionsOf(asCommitted)), "only content changed");
        });
    }

    // The bug this catches: a fingerprint that ignores a pack's version, so a player on one release of a mod
    // and a player on the next are taken for players of the same game.
    [Test]
    public async Task Fingerprint_OfTheThreePacks_Differs_WhenTheDataModsVersionChanges()
    {
        var asCommitted = await TheFingerprintOfTheInstallAsync();

        var changed = await TheFingerprintAfterAsync(
            Path.Combine("IdleGameMod", "pack", "pack.json"),
            manifest => manifest.Replace(
                "\"version\": \"1.0.0\"", "\"version\": \"1.0.1\"", StringComparison.Ordinal));

        Assert.Multiple(() =>
        {
            Assert.That(ValueOf(changed), Is.Not.EqualTo(ValueOf(asCommitted)), "the fingerprint did not move");
            Assert.That(
                PackVersionsOf(changed),
                Is.Not.EqualTo(PackVersionsOf(asCommitted)),
                "the pack list kept the version the mod was published under before");
            Assert.That(
                PackVersionsOf(changed),
                Does.Contain("idle.mod 1.0.1"),
                "the pack list does not name the version the mod is published under now");
        });
    }

    // The bug this catches: a fingerprint that trusts a mod's version number over the code it actually runs,
    // so a save or a peer cannot tell one build of a C# mod from another built from the same sources - which
    // is the one difference a version number cannot carry.
    [Test]
    public async Task Save_OfBothMods_ReadOverARebuildOfTheCodeMod_SaysThatPacksCodeMoved()
    {
        var save = await TheSaveOfBothModsAsync();
        Mirror(await TheSecondBuildOfTheModAsync(), Path.Combine(_installed.Root, ModFolder, "rebuilt"));

        var run = await TheRunOfAsync(TheScenarioOverTheRebuild(), save, "--json");

        using var summary = JsonDocument.Parse(run.StandardOutput);
        var moved = summary.RootElement.GetProperty("codeChanged");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Output);
            Assert.That(
                moved.ValueKind,
                Is.Not.EqualTo(JsonValueKind.Null),
                "a rebuild of the same sources was taken for the build the save was made with");
            Assert.That(moved.GetProperty("recorded").GetString(), Does.Contain("idle.code"), run.Output);
            Assert.That(
                moved.GetProperty("here").GetString(),
                Is.Not.EqualTo(moved.GetProperty("recorded").GetString()));
        });
    }

    // The bug this catches: two players whose mods differ joining one game and drifting apart tick by tick,
    // which is the failure a lockstep session exists to make impossible.
    [Test]
    public void Peers_OfTheGameWithAndWithoutTheDataMod_AreRefusedBeforeTheirFirstTick_NamingThatPack()
    {
        using var withBoth = new ModdedWorld([TheGamesPack, TheDataModsPack, TheBuiltPack()]);
        using var withoutTheDataMod = new ModdedWorld([TheGamesPack, TheBuiltPack()]);
        var group = new PeerGroupBuilder([withBoth.World, withoutTheDataMod.World])
        {
            SlotCount = OneSlot,
            TurnDelay = TurnDelay,
            CommandTypes = CommandTypesOf(withBoth.World),
            Fingerprints = [withBoth.Fingerprint, withoutTheDataMod.Fingerprint],
        };

        var refused = Assert.Throws<SessionStartRefusedException>(() => group.Build());

        TestContext.Out.WriteLine(refused!.Message);
        Assert.Multiple(() =>
        {
            Assert.That(refused.Peer, Is.EqualTo(1));
            Assert.That(refused.Expected, Does.Contain("idle.mod"));
            Assert.That(refused.Message, Does.Contain("would not simulate the same game"));
        });
    }

    // The bug this catches: a peer without a code mod's module joining a game whose other peers have it, and
    // the group only noticing once a checkpoint of a store half of them have not is compared.
    [Test]
    public void Peers_OfTheGameWithAndWithoutTheCodeMod_AreRefusedBeforeTheirFirstTick_NamingItsStore()
    {
        using var withBoth = new ModdedWorld([TheGamesPack, TheDataModsPack, TheBuiltPack()]);
        using var withoutTheCodeMod = new ModdedWorld([TheGamesPack, TheDataModsPack]);
        var group = new PeerGroupBuilder([withBoth.World, withoutTheCodeMod.World])
        {
            SlotCount = OneSlot,
            TurnDelay = TurnDelay,
            CommandTypes = CommandTypesOf(withBoth.World),
            Fingerprints = [withBoth.Fingerprint, withoutTheCodeMod.Fingerprint],
        };

        var refused = Assert.Throws<ArgumentException>(() => group.Build());

        TestContext.Out.WriteLine(refused!.Message);
        Assert.That(refused.Message, Does.Contain("idle.code:heap"));
    }

    /// <summary>
    /// A world of the game and both mods a bot has played to <paramref name="ticks"/>, and no further: one
    /// with workshops, stock and coins in it, so a save of it has state of both mods to put back.
    /// </summary>
    private ModdedWorld TheWorldOfBothModsPlayedTo(int ticks)
    {
        var world = new ModdedWorld([TheGamesPack, TheDataModsPack, TheBuiltPack()]);
        var bot = new GreedyBot(world.World, world.Defs);
        world.Advance(ticks, () => bot.Play(), static () => { });
        return world;
    }

    /// <summary>That world written out as a save, the way a host writes one.</summary>
    private static byte[] TheSaveOf(ModdedWorld world)
    {
        using var written = new MemoryStream();
        SaveWriter.Write(
            written,
            new SaveContents
            {
                Snapshot = WorldSnapshot.Of(world.World),
                Modules = SavedModule.AllOf(world.World),
                Stores = SavedStoreVersion.AllOf(world.World),
            });
        return written.ToArray();
    }

    /// <summary>A world of the same three packs with that save read back into it.</summary>
    private ModdedWorld TheWorldOfBothModsRestoredFrom(byte[] save)
    {
        var world = new ModdedWorld([TheGamesPack, TheDataModsPack, TheBuiltPack()]);
        using var read = new MemoryStream(save);
        var load = new SaveLoad(read, world.World, new SaveReadLimits());
        Assert.That(load.ReadTheSave(), Is.Null, "the save names content this world has not");
        load.RestoreTheWorld();
        return world;
    }

    /// <summary>The command types a world's modules registered, as a session is handed them.</summary>
    private static NamespacedId[] CommandTypesOf(World world)
    {
        var types = new NamespacedId[world.CommandTypeCount];
        for (var order = 0; order < types.Length; order++)
        {
            types[order] = world.GetCommandType(order);
        }

        return types;
    }

    /// <summary>Every checkpoint a run took, as tick to hash: what two runs of one world are compared by.</summary>
    private static Dictionary<long, string> TheTrailOf(JsonElement report) =>
        report.GetProperty("hashTrail").EnumerateArray().ToDictionary(
            checkpoint => checkpoint.GetProperty("tick").GetInt64(),
            checkpoint => checkpoint.GetProperty("hash").GetString()!);

    private static string ValueOf(JsonElement fingerprint) => fingerprint.GetProperty("value").GetString()!;

    private static string ContentHashOf(JsonElement fingerprint) =>
        fingerprint.GetProperty("contentHash").GetString()!;

    /// <summary>The packs of a fingerprint as "id version", in the load order it names them in.</summary>
    private static string[] PackVersionsOf(JsonElement fingerprint) =>
    [
        .. fingerprint.GetProperty("packs").EnumerateArray()
            .Select(pack => $"{pack.GetProperty("id").GetString()} {pack.GetProperty("version").GetString()}"),
    ];

    /// <summary>
    /// A save of the shipped scenario played to the tick the run is cut at, written once: every case below
    /// reads the same file, as a player opening one save twice would.
    /// </summary>
    private async Task<string> TheSaveOfBothModsAsync()
    {
        if (_save is null)
        {
            using var runs = ScratchFolder.Create();
            var save = Path.Combine(_installed.Root, "halfway.esav");
            var leg = TheLegOf(TicksBeforeTheSave, "up-to-the-save", keepsItsOrders: true);
            var run = await EconRunAsync(leg, runs, "--save", save);
            Assert.That(run.ExitCode, Is.Zero, run.Output);
            _save = save;
        }

        return _save;
    }

    /// <summary>
    /// One leg of the shipped scenario: the committed file with its tick count replaced, its claims dropped
    /// (they are about the end of the whole run) and, for the leg that carries on, its orders dropped too -
    /// a save carries the orders it was already given, and the file names its own by the ticks of a run that
    /// starts at nothing.
    /// </summary>
    private string TheLegOf(int ticks, string name, bool keepsItsOrders)
    {
        var leg = TheShippedScenario();
        leg["ticks"] = ticks;
        leg["assertions"] = new JsonArray();
        if (!keepsItsOrders)
        {
            leg["commands"] = new JsonArray();
        }

        return TheScenarioWritten(leg, name);
    }

    /// <summary>
    /// The shipped scenario over the three packs with <paramref name="pack"/> and, where one is named,
    /// <paramref name="module"/> left out: what a player's game is when a mod is uninstalled. Five ticks and
    /// no orders or claims, because every run over one of these is refused before its first tick.
    /// </summary>
    private string TheScenarioWithout(string pack, string? module)
    {
        var without = TheShippedScenario();
        without["ticks"] = 5;
        without["commands"] = new JsonArray();
        without["assertions"] = new JsonArray();
        without["packs"] = Without(without["packs"]!.AsArray(), named => named.GetValue<string>(), pack);
        if (module is not null)
        {
            without["modules"] = Without(
                without["modules"]!.AsArray(), named => named["id"]!.GetValue<string>(), module);
        }

        return TheScenarioWritten(without, $"without-{pack.Replace('/', '-')}");
    }

    /// <summary>The shipped scenario with the second build of the mod in the C# mod's place.</summary>
    private string TheScenarioOverTheRebuild()
    {
        var over = TheShippedScenario();
        over["ticks"] = 5;
        over["commands"] = new JsonArray();
        over["assertions"] = new JsonArray();
        over["packs"] = new JsonArray(
            JsonValue.Create("rebuilt"),
            JsonValue.Create("../IdleGame/pack"),
            JsonValue.Create("../IdleGameMod/pack"));
        return TheScenarioWritten(over, "over-the-rebuild");
    }

    /// <summary><paramref name="named"/> without the entry <paramref name="naming"/> reads as the one named.</summary>
    private static JsonArray Without(JsonArray named, Func<JsonNode, string> naming, string left)
    {
        var kept = new JsonArray();
        foreach (var entry in named)
        {
            if (!string.Equals(naming(entry!), left, StringComparison.Ordinal))
            {
                kept.Add(JsonNode.Parse(entry!.ToJsonString()));
            }
        }

        return kept;
    }

    /// <summary>The committed scenario as a tree to edit, read fresh each time so no case sees another's.</summary>
    private JsonObject TheShippedScenario() =>
        JsonNode.Parse(File.ReadAllBytes(TheScenarioOfBothMods()))!.AsObject();

    /// <summary>
    /// <paramref name="scenario"/> written beside the shipped one, so the paths it names resolve against the
    /// same three pack folders.
    /// </summary>
    private string TheScenarioWritten(JsonObject scenario, string name)
    {
        var path = Path.Combine(_installed.Root, ModFolder, $"{name}.json");
        File.WriteAllText(path, scenario.ToJsonString());
        return path;
    }

    /// <summary>One run of a scenario over a save, in a runs folder of its own.</summary>
    private static async Task<CommandResult> TheRunOfAsync(string scenario, string save, params string[] more)
    {
        using var runs = ScratchFolder.Create();
        return await EconRunAsync(scenario, runs, ["--load", save, .. more]);
    }

    /// <summary>What a run over the three installed packs would be made with, as econ content reports it.</summary>
    private async Task<JsonElement> TheFingerprintOfTheInstallAsync()
    {
        TheScenarioOfBothMods();
        return await TheFingerprintOverAsync(TheInstalledPacks());
    }

    /// <summary>
    /// The same fingerprint over an install one file of which <paramref name="change"/> rewrote: a copy of
    /// the install, so the one every other case reads is left as the build laid it out.
    /// </summary>
    private async Task<JsonElement> TheFingerprintAfterAsync(string file, Func<string, string> change)
    {
        TheScenarioOfBothMods();
        using var changed = ScratchFolder.Create();
        foreach (var folder in new[] { "IdleGame", "IdleGameMod", ModFolder })
        {
            Mirror(
                Path.Combine(_installed.Root, folder, "pack"), Path.Combine(changed.Root, folder, "pack"));
        }

        var edited = Path.Combine(changed.Root, file);
        var before = File.ReadAllText(edited);
        var after = change(before);
        Assert.That(after, Is.Not.EqualTo(before), $"nothing in '{file}' was changed");
        File.WriteAllText(edited, after);

        return await TheFingerprintOverAsync(
        [
            Path.Combine(changed.Root, ModFolder, "pack"),
            Path.Combine(changed.Root, "IdleGame", "pack"),
            Path.Combine(changed.Root, "IdleGameMod", "pack"),
        ]);
    }

    private static async Task<JsonElement> TheFingerprintOverAsync(string[] packs)
    {
        var validate = await Command.RunAsync(
            Worktree.Root, BuildTimeout, "dotnet", [Econ, "content", "validate", .. packs, "--json"]);
        Assert.That(validate.ExitCode, Is.Zero, validate.Output);
        return JsonDocument.Parse(validate.StandardOutput).RootElement.GetProperty("fingerprint").Clone();
    }
}
