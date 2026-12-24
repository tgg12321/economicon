// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Persistence;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace IdleGame.Run.Tests;

/// <summary>
/// The slots a game is saved in: where they live on each system, what a browser reads off them without
/// restoring anything, and that a slot never holds half a save however a write ended.
/// </summary>
[TestFixture]
public class SaveSlotsTests
{
    private string _folder = string.Empty;

    [SetUp]
    public void MakeAFolderOfItsOwn() =>
        _folder = Path.Combine(Path.GetTempPath(), $"economicon-idle-slots-{Guid.NewGuid():N}");

    [TearDown]
    public void RemoveTheFolder()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    /// <summary>
    /// Saves live where the system keeps a program's own data, under the engine's name and the game's. One
    /// call and no test of which system this is: .NET maps it to the place each one keeps such data - the
    /// local application data folder on Windows, the data folder the desktop specification names on Linux
    /// (<c>XDG_DATA_HOME</c>, or <c>~/.local/share</c>), and Application Support on macOS.
    /// </summary>
    [Test]
    public void DefaultFolder_IsWhereTheSystemKeepsAProgramsOwnData()
    {
        var folder = SaveSlots.DefaultFolder;

        Assert.Multiple(() =>
        {
            Assert.That(
                folder,
                Does.StartWith(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)));
            Assert.That(folder, Does.Contain("Economicon"));
            Assert.That(folder, Does.Contain("IdleGame"));
        });
    }

    /// <summary>Every slot of a folder nothing was ever saved in holds nothing, and none of it is a refusal.</summary>
    [Test]
    public void List_OfAFolderWithNoSaves_HoldsEverySlotHoldingNothing()
    {
        var slots = new SaveSlots(_folder);

        var listed = slots.List();

        Assert.Multiple(() =>
        {
            Assert.That(listed, Has.Length.EqualTo(SaveSlots.SlotCount));
            Assert.That(listed.Select(slot => slot.Slot), Is.EqualTo(Enumerable.Range(0, SaveSlots.SlotCount)).AsCollection);
            Assert.That(listed.Select(slot => slot.Tick), Is.All.Null);
            Assert.That(listed.Select(slot => slot.Refused), Is.All.Null);
            Assert.That(listed.Select(slot => slot.Bytes), Is.All.Zero);
        });
    }

    /// <summary>
    /// A save written to a slot is listed with the tick the game was at and when the file was written, read
    /// off the head of the file with no world built and nothing restored.
    /// </summary>
    [Test]
    public void Write_ToASlot_ListsItWithItsTickAndWhenItWasWritten()
    {
        var slots = new SaveSlots(_folder);
        var before = DateTimeOffset.UtcNow.AddSeconds(-1);

        slots.Write(2, ASaveOfAWorldAt(TheSavedTick));

        var listed = slots.List()[2];
        Assert.Multiple(() =>
        {
            Assert.That(listed.Slot, Is.EqualTo(2));
            Assert.That(listed.Tick, Is.EqualTo(TheSavedTick));
            Assert.That(listed.Refused, Is.Null);
            Assert.That(listed.Bytes, Is.Positive);
            Assert.That(listed.WrittenAt, Is.GreaterThanOrEqualTo(before));
        });
    }

    /// <summary>
    /// A write that failed part way leaves the save already in that slot exactly as it was. This is the
    /// promise a program killed while it saves rests on: the bytes go to a file of their own and the slot's
    /// own file is only ever replaced whole.
    /// </summary>
    [Test]
    public void Write_ThatFailsPartWay_LeavesThePreviousSaveInThatSlotWhole()
    {
        var slots = new SaveSlots(_folder);
        slots.Write(0, ASaveOfAWorldAt(TheSavedTick));
        var whole = File.ReadAllBytes(slots.FileOf(0));

        Assert.Throws<IOException>(() => slots.Write(0, AWriteThatStopsPartWay));

        Assert.Multiple(() =>
        {
            Assert.That(File.ReadAllBytes(slots.FileOf(0)), Is.EqualTo(whole).AsCollection);
            Assert.That(slots.List()[0].Tick, Is.EqualTo(TheSavedTick), "the slot no longer loads");
        });
    }

    /// <summary>
    /// The half-written file a killed program leaves behind is not a slot and is not listed as one: a slot
    /// is its own file and nothing else in the folder is read as a save.
    /// </summary>
    [Test]
    public void List_WithAHalfWrittenFileLeftBehind_StillHoldsEverySlotHoldingNothing()
    {
        var slots = new SaveSlots(_folder);
        slots.Write(1, ASaveOfAWorldAt(TheSavedTick));
        File.WriteAllBytes(slots.FileOf(1) + SaveSlots.WhileItIsWritten, [1, 2, 3]);

        var listed = slots.List();

        Assert.Multiple(() =>
        {
            Assert.That(listed, Has.Length.EqualTo(SaveSlots.SlotCount));
            Assert.That(listed[1].Tick, Is.EqualTo(TheSavedTick));
            Assert.That(listed[0].Tick, Is.Null);
        });
    }

    /// <summary>
    /// Bytes that are not a save of this game are refused with a message naming the slot and what is wrong,
    /// and every other slot is still listed: one damaged file never costs a player the rest of his saves.
    /// </summary>
    [Test]
    public void List_OfASlotHoldingBytesThatAreNotASave_RefusesItNamingTheSlot()
    {
        var slots = new SaveSlots(_folder);
        slots.Write(3, ASaveOfAWorldAt(TheSavedTick));
        File.WriteAllBytes(slots.FileOf(0), [.. Enumerable.Repeat((byte)0xAB, 64)]);

        var listed = slots.List();

        Assert.Multiple(() =>
        {
            Assert.That(listed[0].Refused, Does.Contain("Slot 0"), "the refusal does not name the slot");
            Assert.That(listed[0].Tick, Is.Null);
            Assert.That(listed[0].Bytes, Is.Positive, "a file is there, so its size is known");
            Assert.That(listed[3].Tick, Is.EqualTo(TheSavedTick), "a damaged slot cost another its save");
        });
    }

    /// <summary>A slot holding a whole save loads, and the world it loaded into stands at the saved tick.</summary>
    [Test]
    public void Load_OfASlotHoldingAWholeSave_RestoresItAndRefusesNothing()
    {
        var slots = new SaveSlots(_folder);
        slots.Write(1, ASaveOfAWorldAt(TheSavedTick));
        using var into = AWorld();

        var refused = slots.Load(1, into.World, out _);

        Assert.Multiple(() =>
        {
            Assert.That(refused, Is.Null);
            Assert.That(into.World.Tick, Is.EqualTo(TheSavedTick));
        });
    }

    /// <summary>
    /// A save cut short is refused on load with a message naming the slot and what is wrong, rather than
    /// being read as a short world. The world it was loading into is left as it was, so the game plays on.
    /// </summary>
    [Test]
    public void Load_OfASlotHoldingATruncatedSave_IsRefusedNamingTheSlot()
    {
        var slots = new SaveSlots(_folder);
        slots.Write(0, ASaveOfAWorldAt(TheSavedTick));
        var whole = File.ReadAllBytes(slots.FileOf(0));
        File.WriteAllBytes(slots.FileOf(0), whole[..(whole.Length / 2)]);
        using var into = AWorld();

        var refused = slots.Load(0, into.World, out _);

        Assert.That(refused, Is.Not.Null.And.Contains("Slot 0"));
    }

    /// <summary>
    /// A save of another game is refused on load with a message naming the slot: the modules a save names
    /// are checked against the ones the world was built from before any store is written.
    /// </summary>
    [Test]
    public void Load_OfASlotHoldingAForeignSave_IsRefusedNamingTheSlot()
    {
        var slots = new SaveSlots(_folder);
        slots.Write(2, ASaveOfAWorldAt(TheSavedTick));
        using var into = AWorld(new AnotherGamesModule());

        var refused = slots.Load(2, into.World, out _);

        Assert.That(refused, Is.Not.Null.And.Contains("Slot 2"));
    }

    /// <summary>A slot holding nothing is refused on load with a message naming the slot.</summary>
    [Test]
    public void Load_OfASlotHoldingNothing_IsRefusedNamingTheSlot()
    {
        var slots = new SaveSlots(_folder);
        using var into = AWorld();

        var refused = slots.Load(3, into.World, out _);

        Assert.That(refused, Is.Not.Null.And.Contains("Slot 3"));
    }

    /// <summary>The tick a test's saves are taken at, which is what a listing must read back.</summary>
    private const long TheSavedTick = 0;

    // A write that puts some bytes down and then fails, which is a save interrupted at its worst moment.
    private static void AWriteThatStopsPartWay(Stream into)
    {
        into.Write([1, 2, 3, 4, 5, 6, 7, 8]);
        throw new IOException("the disk went away");
    }

    // A real save of a world with no modules at all: a slot's listing is read off the head of the file and
    // never builds a world, so the smallest world the engine makes proves what a slot lists.
    private static Action<Stream> ASaveOfAWorldAt(long tick)
    {
        using var saved = AWorld();
        var contents = new SaveContents
        {
            Snapshot = WorldSnapshot.Of(saved.World),
            Modules = SavedModule.AllOf(saved.World),
            Stores = SavedStoreVersion.AllOf(saved.World),
        };
        Assert.That(contents.Snapshot.Tick, Is.EqualTo(tick), "the world is not at the tick the test saves at");
        return into => SaveWriter.Write(into, contents);
    }

    // The smallest world the engine builds, of whatever modules a test names: a save of one world of no
    // modules loads into another, and one built of a module besides is the foreign save a load refuses.
    private static AWorldOfItsOwn AWorld(params IModule[] modules) => new(modules);

    // A module of some other game, which is all a save needs to be foreign: the modules a save names are
    // what a load checks the world against, and this one names a module the saved world never held.
    private sealed class AnotherGamesModule : IModule
    {
        public NamespacedId Id => new("other:game");

        public ModuleVersion Version => new(1, 0, 0);

        public IReadOnlyList<NamespacedId> DependsOn => [];

        public void Register(ModuleBuilder builder)
        {
        }
    }

    private sealed class AWorldOfItsOwn : IDisposable
    {
        private readonly JobScheduler _jobs = new(1);

        public AWorldOfItsOwn(IModule[] modules) =>
            this.World = new WorldBuilder(modules)
            {
                Seed = new WorldSeed(1),
                Time = TimeProvider.System,
                Log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information),
                Metrics = new MetricSampler(capacity: 1),
                Profiler = new Profiler(TimeProvider.System, capacity: 1),
                Jobs = _jobs,
                ChunkSize = 16,
                MaximumLiveEntityIds = 1,
                TimedTickCapacity = 1,
            }.Build();

        public World World { get; }

        public void Dispose() => _jobs.Dispose();
    }
}
