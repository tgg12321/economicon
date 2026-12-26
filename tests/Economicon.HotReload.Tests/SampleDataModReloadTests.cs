// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;
using Economicon.Testing;

using NUnit.Framework;

using SampleBasePack;

namespace Economicon.HotReload.Tests;

/// <summary>
/// The whole path a reload takes, over real copies of the packs the engine ships: an editor saves a def file,
/// the watcher reports it, a candidate prepares off the tick loop, and the reload command swaps what the
/// running world's systems read at the next tick boundary. Waits on the file system, so it runs in the full
/// check rather than between TDD steps.
/// </summary>
[Category("Slow")]
public class SampleDataModReloadTests
{
    private const string BasePackFolder = "base";
    private const string ModFolder = "mod";
    private const string ModPack = "sample.mod";
    private const string ChangesFile = "defs/changes.json";

    // The count the mod's file patches onto the base pack's first thing, and what the test edits it to.
    private const string PatchedCount = "\"count\": 9";
    private const string EditedCount = "\"count\": 11";

    // The same field saved with a value of the wrong type, as a typo in an editor leaves it.
    private const string BrokenCount = "\"count\": \"nine\"";

    // The formula the mod's file patches onto that same thing's output, and what the test edits it to: the
    // other kind of field a modder changes, written as a rule rather than a value.
    private const string PatchedOutput = "self.rate * 3.0 + sqrt(self.rate)";
    private const string EditedOutput = "self.rate * 4.0 + sqrt(self.rate)";

    // The counts the world's system reads: the mod's patched value, then the value the test saved.
    private static readonly long[] PatchedThenEdited = [9, 11];

    // What the same system reads across three ticks when the edit in between never became a candidate.
    private static readonly long[] PatchedThroughout = [9, 9, 9];

    // Far longer than a save or a small load takes on a busy PC, and only reached when nothing is watching.
    private static readonly TimeSpan GiveUpAfter = TimeSpan.FromSeconds(30);

    // Where SpinUntil's predicate leaves what it took: a local cannot be assigned from inside a lambda's out.
    private PackEdit _edit;
    private ReloadAttempt? _attempt;

    [Test]
    public void Advance_AfterAnEditorSavedADefFileOfAMod_ReadsTheSavedValueFromThatTickOn()
    {
        using var folder = WatchFolder.Create();
        folder.CopyFrom(BasePackFolder, BasePack.Folder);
        folder.CopyFrom(ModFolder, ModPackFolder);
        var counts = new List<long>();
        var loaded = TheContentOf(folder);
        // The modules a host runs these packs with, so the load's rules bind to the state they name, and
        // the test's own reader beside them.
        using var host = new TickingWorld(
            loaded.Defs, loaded.Rules, new SampleModule(), new EngineDefsModule(), new WatchingModule(counts));
        using var watch = PackWatch.Over(ModPack, folder.PathOf(ModFolder), TimeProvider.System);
        var preparation = PreparationOver(folder);
        WaitUntilTheWatcherIsLive(folder, watch);
        host.World.Advance();

        folder.SaveAtomically(ChangesFile.Insert(0, $"{ModFolder}/"), TheChangesFileWriting(EditedCount));
        preparation.Begin(WaitForAnEdit(watch), peers: 1);
        var candidate = WaitForACandidate(preparation);
        var staged = host.World.StageReload(candidate.Defs, candidate.Fingerprint);
        host.World.Submit(
            new NamespacedId(ContentReloads.CommandType),
            playerSlot: 0,
            targetTick: host.World.Tick,
            sequence: 0,
            staged,
            ContentReload.Write);
        host.World.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(counts, Is.EqualTo(PatchedThenEdited), "the saved value was not in use at the swap");
            Assert.That(host.World.Reloads, Is.EqualTo(1));
            Assert.That(host.World.LastReload!.Value.Fingerprint, Is.EqualTo(candidate.Fingerprint.Value));
            Assert.That(
                loaded.Defs.Get<ThingDef>(SlotOfTheFirstThing(loaded.Defs)).Count,
                Is.EqualTo(9),
                "the database the world started on was mutated");
        });
    }

    /// <summary>
    /// The save an editor makes while the world runs can be broken, and then nothing swaps: the attempt
    /// carries the loader's faults, the host has nothing to stage, and the world goes on ticking on the
    /// content it loaded rather than stopping or reading half an edit.
    /// </summary>
    [Test]
    public void Advance_AfterAnEditorSavedABrokenDefFileOfAMod_KeepsTheLoadedContentInUseAndTicksOn()
    {
        using var folder = WatchFolder.Create();
        folder.CopyFrom(BasePackFolder, BasePack.Folder);
        folder.CopyFrom(ModFolder, ModPackFolder);
        var counts = new List<long>();
        var loaded = TheContentOf(folder);
        using var host = new TickingWorld(
            loaded.Defs, loaded.Rules, new SampleModule(), new EngineDefsModule(), new WatchingModule(counts));
        using var watch = PackWatch.Over(ModPack, folder.PathOf(ModFolder), TimeProvider.System);
        var preparation = PreparationOver(folder);
        WaitUntilTheWatcherIsLive(folder, watch);
        host.World.Advance();

        folder.SaveAtomically(ChangesFile.Insert(0, $"{ModFolder}/"), TheChangesFileWriting(BrokenCount));
        preparation.Begin(WaitForAnEdit(watch), peers: 1);
        var attempt = WaitForAnAttempt(preparation);
        host.World.Advance();
        host.World.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(attempt.Result, Is.EqualTo(ReloadAttemptResult.Failed));
            Assert.That(attempt.Candidate, Is.Null);
            Assert.That(attempt.Errors, Is.Not.Empty, "a failed load named no fault to report");
            Assert.That(counts, Is.EqualTo(PatchedThroughout), "the world read something other than its own content");
            Assert.That(host.World.Reloads, Is.Zero);
            Assert.That(host.World.LastReload, Is.Null);
        });
    }

    /// <summary>
    /// The other field a modder edits in the same file: a rule rather than a value. A world's systems take
    /// the compiled rules they evaluate once, while they register, so a database swap would leave the old
    /// formula running; the reload is refused by name instead of being reported as applied (T9).
    /// </summary>
    [Test]
    public void Advance_AfterAnEditorSavedARuleOfAMod_RefusesTheReloadAndKeepsTheLoadedContentInUse()
    {
        using var folder = WatchFolder.Create();
        folder.CopyFrom(BasePackFolder, BasePack.Folder);
        folder.CopyFrom(ModFolder, ModPackFolder);
        var counts = new List<long>();
        var loaded = TheContentOf(folder);
        using var host = new TickingWorld(
            loaded.Defs, loaded.Rules, new SampleModule(), new EngineDefsModule(), new WatchingModule(counts));
        using var watch = PackWatch.Over(ModPack, folder.PathOf(ModFolder), TimeProvider.System);
        var preparation = PreparationOver(folder);
        WaitUntilTheWatcherIsLive(folder, watch);
        host.World.Advance();

        folder.SaveAtomically(
            ChangesFile.Insert(0, $"{ModFolder}/"), TheChangesFileWith(PatchedOutput, EditedOutput));
        preparation.Begin(WaitForAnEdit(watch), peers: 1);
        var attempt = WaitForAnAttempt(preparation);
        host.World.Advance();
        host.World.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(attempt.Result, Is.EqualTo(ReloadAttemptResult.Refused));
            Assert.That(attempt.Candidate, Is.Null, "a refused reload still carried a candidate to stage");
            Assert.That(
                attempt.Refusals.Select(refusal => refusal.Reason.ToString()),
                Is.EqualTo(new[] { ContentReloads.RulesChanged }));
            Assert.That(attempt.Refusals[0].Ids, Is.EqualTo(ImmutableArray.Create("sample:thing-001.output")));
            Assert.That(counts, Is.EqualTo(PatchedThroughout), "the world read something other than its own content");
            Assert.That(host.World.Reloads, Is.Zero);
            Assert.That(host.World.LastReload, Is.Null);
        });
    }

    /// <summary>The pack folder of a mod that carries no code, as the build copies it beside the tests.</summary>
    private static string ModPackFolder =>
        Path.Combine(AppContext.BaseDirectory, "samplepacks", "SampleDataMod", "pack");

    private static int SlotOfTheFirstThing(DefDatabase defs) =>
        defs.TryGetSlot(BasePack.FirstThing, out var slot) ? slot : -1;

    private static string TheChangesFileWriting(string count) => TheChangesFileWith(PatchedCount, count);

    /// <summary>The mod's file as an editor leaves it after one of its patched values is rewritten.</summary>
    private static string TheChangesFileWith(string was, string now)
    {
        var path = Path.Combine(ModPackFolder, "defs", "changes.json");
        var text = File.ReadAllText(path);
        Assert.That(text, Does.Contain(was), $"the mod's file no longer patches '{was}'");
        return text.Replace(was, now, StringComparison.Ordinal);
    }

    // What a host loads when it starts: both pack folders, through the loader an initial load uses.
    private static (DefDatabase Defs, CompiledRules Rules) TheContentOf(WatchFolder folder)
    {
        IModule[] modules = [new SampleModule(), new EngineDefsModule()];
        using var packs = PackSet.Open(FoldersOf(folder));
        var load = ContentLoad.Of(
            packs, ModuleDefTypes.Of(modules), ModuleRuleValues.Of(modules), WorldSettingsDef.Check);

        Assert.That(load.Ok, Is.True, string.Join("; ", load.Errors));
        return (load.Database!, load.Rules);
    }

    private static ReloadPreparation PreparationOver(WatchFolder folder)
    {
        IModule[] modules = [new SampleModule(), new EngineDefsModule()];
        var inUse = TheContentOf(folder);
        return ReloadPreparation.Of(
            FoldersOf(folder),
            [],
            ModuleDefTypes.Of(modules),
            ModuleRuleValues.Of(modules),
            modules,
            inUse.Defs,
            inUse.Rules,
            WorldSettingsDef.Check);
    }

    private static ImmutableArray<string> FoldersOf(WatchFolder folder) =>
        [folder.PathOf(BasePackFolder), folder.PathOf(ModFolder)];

    /// <summary>
    /// Writes one file and waits for its edit, so the save under test cannot race the file system starting to
    /// watch.
    /// </summary>
    private void WaitUntilTheWatcherIsLive(WatchFolder folder, PackWatch watch)
    {
        folder.Write($"{ModFolder}/watching.txt", string.Empty);
        WaitForAnEdit(watch);
    }

    private PackEdit WaitForAnEdit(PackWatch watch)
    {
        if (!SpinWait.SpinUntil(() => watch.TryTakeEdit(out _edit), GiveUpAfter))
        {
            throw new TimeoutException("The watcher reported no edit for the save the test made.");
        }

        return _edit;
    }

    private ReloadAttempt WaitForAnAttempt(ReloadPreparation preparation)
    {
        if (!SpinWait.SpinUntil(() => preparation.TryTakeAttempt(out _attempt), GiveUpAfter))
        {
            throw new TimeoutException("The preparation reported no attempt for the save the test made.");
        }

        return _attempt!;
    }

    private ReloadCandidate WaitForACandidate(ReloadPreparation preparation)
    {
        var attempt = WaitForAnAttempt(preparation);

        Assert.That(
            attempt.Result, Is.EqualTo(ReloadAttemptResult.Prepared), string.Join("; ", attempt.Errors));
        return attempt.Candidate!;
    }
}
