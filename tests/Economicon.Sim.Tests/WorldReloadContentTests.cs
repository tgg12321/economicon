// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Sim.Tests;

/// <summary>
/// The engine's reload-content command, which is the only thing that puts another database in a running
/// world's use: a reload staged and submitted for tick T is what the systems of tick T read, the database it
/// replaces is never changed, and a reload the engine refuses leaves the content in use alone.
/// </summary>
// The first-submit proof reads this thread's allocated bytes, so nothing else may run beside the fixture.
[NonParallelizable]
public class WorldReloadContentTests
{
    private const string ModuleId = "test:content";
    private const string Reader = "test:content-reader";

    /// <summary>The count the sample pack's own file writes on its first thing.</summary>
    private const long LoadedCount = 1;

    private const long PatchedCount = 9;

    // Both read once, as a host on the tick thread reads them: building the command type's ID per submit
    // allocates, and so does a method group converted to a delegate where it is used.
    private static readonly NamespacedId ReloadCommand = new(ContentReloads.CommandType);
    private static readonly CommandPayloadWriter<ContentReload> WriteReload = ContentReload.Write;

    [Test]
    public void Advance_WithAReloadCommand_IsWhatTheSystemsOfTheTargetTickRead()
    {
        using var patch = ThingCountPack.Writing(PatchedCount);
        var loaded = SampleContent.Fingerprinted(BasePack.Folder);
        var prepared = SampleContent.Fingerprinted(BasePack.Folder, patch.Folder);
        var firstThingAsLoaded = FirstThingOf(loaded.Defs);
        var counts = new List<long>();
        using var host = new WorldHost { Defs = loaded.Defs };
        var world = host.Build([Reading(counts)]);

        world.Advance();
        Reload(world, tick: 1, world.StageReload(prepared.Defs, prepared.Fingerprint));
        Trail.AdvanceTicks(world, ticks: 2);

        Assert.Multiple(() =>
        {
            Assert.That(counts, Is.EqualTo(new[] { LoadedCount, PatchedCount, PatchedCount }));
            Assert.That(world.Defs, Is.SameAs(prepared.Defs));
            Assert.That(world.Reloads, Is.EqualTo(1));
            Assert.That(
                world.LastReload,
                Is.EqualTo(new AppliedReload(Tick: 1, Number: 1, prepared.Fingerprint.Value)));

            // The database the reload replaced is still the one it was loaded as: a world that shares it with
            // other worlds hands them the same def objects, unchanged, after its own reload.
            Assert.That(FirstThingOf(loaded.Defs), Is.SameAs(firstThingAsLoaded));
            Assert.That(firstThingAsLoaded.Count, Is.EqualTo(LoadedCount));
        });
    }

    /// <summary>
    /// What a replay of a recorded reload runs into: the command is in the log, but nothing prepared a
    /// candidate for this world, so the engine refuses it and the world ticks on with the content it loaded.
    /// </summary>
    [Test]
    public void Advance_WithAReloadCommandNothingWasStagedFor_LeavesTheLoadedContentInUse()
    {
        var loaded = SampleContent.Fingerprinted(BasePack.Folder);
        var counts = new List<long>();
        var seen = new List<(long Tick, CommandRejected Rejection)>();
        using var host = new WorldHost { Defs = loaded.Defs };
        var world = host.Build([Reading(counts), new RejectionsModule(seen)]);

        Reload(world, tick: 0, new ContentReload(Number: 1, loaded.Fingerprint.Value));
        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(counts, Is.EqualTo(new[] { LoadedCount }));
            Assert.That(world.Defs, Is.SameAs(loaded.Defs));
            Assert.That(world.Reloads, Is.Zero);
            Assert.That(world.LastReload, Is.Null);
            Assert.That(
                seen.ConvertAll(static entry => entry.Rejection.ReasonKey),
                Is.EqualTo(new[] { new NamespacedId(ContentReloads.NoCandidate).Key }));
        });
    }

    /// <summary>
    /// A reload naming content this world never staged is refused too, so a command meant for another world
    /// of the same host, or for a candidate already applied, cannot swap this one's database.
    /// </summary>
    [Test]
    public void Advance_WithAReloadNamingAnotherFingerprint_LeavesTheLoadedContentInUse()
    {
        using var patch = ThingCountPack.Writing(PatchedCount);
        var loaded = SampleContent.Fingerprinted(BasePack.Folder);
        var prepared = SampleContent.Fingerprinted(BasePack.Folder, patch.Folder);
        var counts = new List<long>();
        using var host = new WorldHost { Defs = loaded.Defs };
        var world = host.Build([Reading(counts)]);

        var staged = world.StageReload(prepared.Defs, prepared.Fingerprint);
        Reload(world, tick: 0, staged with { Fingerprint = loaded.Fingerprint.Value });
        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(counts, Is.EqualTo(new[] { LoadedCount }));
            Assert.That(world.Defs, Is.SameAs(loaded.Defs));
        });
    }

    /// <summary>
    /// Staging again replaces what was staged, as a newer edit supersedes an older candidate: the command the
    /// first staging gave out no longer applies, and the one the second gave out puts its database in use.
    /// </summary>
    [Test]
    public void Advance_WithAReloadStagingSupersededByANewerOne_AppliesOnlyTheNewerOne()
    {
        using var first = ThingCountPack.Writing(PatchedCount);
        using var second = ThingCountPack.Writing(PatchedCount + 1);
        var loaded = SampleContent.Fingerprinted(BasePack.Folder);
        var older = SampleContent.Fingerprinted(BasePack.Folder, first.Folder);
        var newer = SampleContent.Fingerprinted(BasePack.Folder, second.Folder);
        var counts = new List<long>();
        using var host = new WorldHost { Defs = loaded.Defs };
        var world = host.Build([Reading(counts)]);

        var superseded = world.StageReload(older.Defs, older.Fingerprint);
        var staged = world.StageReload(newer.Defs, newer.Fingerprint);
        Reload(world, tick: 0, superseded);
        world.Advance();
        Reload(world, tick: 1, staged);
        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(counts, Is.EqualTo(new[] { LoadedCount, PatchedCount + 1 }));
            Assert.That(world.Defs, Is.SameAs(newer.Defs));
            Assert.That(world.Reloads, Is.EqualTo(1));
        });
    }

    /// <summary>
    /// A reload applies once: the same command submitted again, as a log read twice would hold it, finds
    /// nothing staged and is refused rather than swapping the database a second time.
    /// </summary>
    [Test]
    public void Advance_WithOneReloadCommandSubmittedTwice_AppliesItOnlyOnce()
    {
        using var patch = ThingCountPack.Writing(PatchedCount);
        var loaded = SampleContent.Fingerprinted(BasePack.Folder);
        var prepared = SampleContent.Fingerprinted(BasePack.Folder, patch.Folder);
        var counts = new List<long>();
        using var host = new WorldHost { Defs = loaded.Defs };
        var world = host.Build([Reading(counts)]);

        var staged = world.StageReload(prepared.Defs, prepared.Fingerprint);
        Reload(world, tick: 0, staged);
        world.Advance();
        Reload(world, tick: 1, staged);
        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(counts, Is.EqualTo(new[] { PatchedCount, PatchedCount }));
            Assert.That(world.Reloads, Is.EqualTo(1));
            Assert.That(world.LastReload!.Value.Tick, Is.Zero);
        });
    }

    /// <summary>
    /// A pack cannot take the engine's reload type over and decide what reloading content means: the engine
    /// registers it for every world, so a module naming that ID fails the load as any second registration
    /// does.
    /// </summary>
    [Test]
    public void Build_WithAModuleRegisteringTheEnginesReloadType_FailsNamingThatIdAndBothModules()
    {
        using var host = new WorldHost();
        var builder = host.Builder([new RegisteringModule("test:claims", module =>
        {
            var action = module.AddAction(
                new ActionDeclaration<Posting>(new NamespacedId("test:reload"), new TouchingAction()));
            module.AddCommandType(new NamespacedId(ContentReloads.CommandType), action, Posting.Read);
        })]);

        var refusal = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(
            refusal!.Message,
            Does.Contain(ContentReloads.CommandType).And.Contain("test:claims").And.Contain(ContentReloads.Module));
    }

    private static RegisteringModule Reading(List<long> counts) => new(
        ModuleId,
        builder => builder.AddSystem(new SystemDeclaration(
            new NamespacedId(Reader),
            SystemPhase.Update,
            new ContextSystem((in SystemContext context) => counts.Add(FirstThingOf(context.Defs).Count)))));

    private static ThingDef FirstThingOf(DefDatabase defs) =>
        defs.Get<ThingDef>(SampleContent.SlotOf(defs, BasePack.FirstThing));

    /// <summary>
    /// Submitting the reload command is all a host does on the tick thread when content has changed, and a
    /// tick thread allocates nothing. Each world owns its command payload writer, so the writer is sized when
    /// the world is built: measuring the reload under load found a world's first typed submit growing a
    /// 256-byte buffer into existence, 280 bytes on the tick thread (work/m3-hot-reload/progress.md, T4).
    /// The very first submit of a whole process costs 160 bytes of one-time runtime setup whatever the world,
    /// so this spends them on a world of its own first and then measures a world built fresh after them.
    /// </summary>
    [Test]
    public void Submit_TheFirstCommandOfANewWorld_AllocatesNothing()
    {
        var loaded = SampleContent.Fingerprinted(BasePack.Folder);
        using var warmingHost = new WorldHost { Defs = loaded.Defs };
        var warming = warmingHost.Build([]);
        warming.Submit(
            ReloadCommand,
            playerSlot: 0,
            targetTick: 0,
            sequence: 0,
            warming.StageReload(loaded.Defs, loaded.Fingerprint),
            WriteReload);

        using var host = new WorldHost { Defs = loaded.Defs };
        var world = host.Build([]);
        var staged = world.StageReload(loaded.Defs, loaded.Fingerprint);

        var before = GC.GetAllocatedBytesForCurrentThread();
        world.Submit(ReloadCommand, playerSlot: 0, targetTick: 0, sequence: 0, staged, WriteReload);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.That(allocated, Is.Zero);
    }

    private static void Reload(World world, long tick, ContentReload reload) => world.Submit(
        new NamespacedId(ContentReloads.CommandType),
        playerSlot: 0,
        targetTick: tick,
        sequence: 0,
        reload,
        ContentReload.Write);
}
