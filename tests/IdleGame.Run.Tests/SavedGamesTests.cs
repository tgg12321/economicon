// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Net;
using Economicon.Session;
using Economicon.Sim;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace IdleGame.Run.Tests;

/// <summary>
/// Saving a game while it plays: the world is copied on its own thread at a tick boundary and the bytes are
/// written on a thread of their own, so neither the tick nor the frame ever waits for a disk.
/// </summary>
[TestFixture]
public class SavedGamesTests
{
    private string _folder = string.Empty;

    [SetUp]
    public void MakeAFolderOfItsOwn() =>
        _folder = Path.Combine(Path.GetTempPath(), $"economicon-idle-saving-{Guid.NewGuid():N}");

    [TearDown]
    public void RemoveWhatTheTestLeft()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
        else if (File.Exists(_folder))
        {
            File.Delete(_folder);
        }
    }

    /// <summary>
    /// A save asked for by hand reaches the slot it named, carrying the tick the world stood at when the
    /// copy was taken, and is a whole save a listing reads.
    /// </summary>
    [Test]
    public void AskForASave_OfASlot_WritesTheGameToThatSlotAtTheTickTheCopyWasTakenAt()
    {
        using var game = APlayingGame();
        game.Advance(ticks: 3);

        game.Saves.AskForASave(2);
        game.Advance(ticks: 1);
        game.WaitForTheSavesAskedFor();

        var listed = game.Slots.List()[2];
        Assert.Multiple(() =>
        {
            Assert.That(game.Saves.Failure, Is.Null);
            Assert.That(game.Saves.Written, Is.EqualTo(1));
            Assert.That(listed.Tick, Is.EqualTo(4), "the save was not taken at the tick the copy was made at");
            Assert.That(listed.Refused, Is.Null);
        });
    }

    /// <summary>
    /// Nothing is written at a tick boundary nobody asked for a save at, however long the game plays: a run
    /// writes the saves it was asked for and no others.
    /// </summary>
    [Test]
    public void Advance_WithNoSaveAskedFor_WritesNothing()
    {
        using var game = APlayingGame();

        game.Advance(ticks: 5);
        game.WaitForTheSavesAskedFor();

        Assert.Multiple(() =>
        {
            Assert.That(game.Saves.Written, Is.Zero);
            Assert.That(game.Slots.List().Select(slot => slot.Tick), Is.All.Null);
        });
    }

    /// <summary>
    /// The game saves itself once its own interval has passed on the wall clock, and not before. The clock
    /// is read on the thread that draws and never inside the simulation, so what the world runs stays the
    /// same on every machine (work/m7-idle-game/goal.md, *Decisions already made*).
    /// </summary>
    [Test]
    public void AskIfItIsTime_OnlyOnceTheIntervalHasPassed_AsksForASaveInTheTimersSlot()
    {
        var clock = new StandingClock();
        using var game = APlayingGame(clock, Autosave);

        var atTheStart = game.Saves.AskIfItIsTime();
        clock.Timestamp += Autosave.Ticks * clock.TimestampFrequency / TimeSpan.TicksPerSecond - 1;
        var justBeforeIt = game.Saves.AskIfItIsTime();
        clock.Timestamp += 2;
        var afterIt = game.Saves.AskIfItIsTime();
        game.Advance(ticks: 1);
        game.WaitForTheSavesAskedFor();

        Assert.Multiple(() =>
        {
            Assert.That(atTheStart, Is.False, "a game saved itself the moment it opened");
            Assert.That(justBeforeIt, Is.False);
            Assert.That(afterIt, Is.True);
            Assert.That(game.Slots.List()[SaveSlots.TimerSlot].Tick, Is.EqualTo(1));
        });
    }

    /// <summary>
    /// A game whose timer is switched off never saves itself, however long it is left playing: a run an
    /// agent drives writes only the saves it asked for.
    /// </summary>
    [Test]
    public void AskIfItIsTime_WithTheTimerSwitchedOff_NeverAsksForASave()
    {
        var clock = new StandingClock();
        using var game = APlayingGame(clock, SavedGames.NoTimer);

        clock.Timestamp += TimeSpan.FromHours(1).Ticks;
        var asked = game.Saves.AskIfItIsTime();
        game.Advance(ticks: 1);
        game.WaitForTheSavesAskedFor();

        Assert.Multiple(() =>
        {
            Assert.That(asked, Is.False);
            Assert.That(game.Saves.Written, Is.Zero);
        });
    }

    /// <summary>
    /// The timer never takes the place of a save a player asked for: the save that was asked for is the one
    /// taken, and the timer waits for the interval to come round again.
    /// </summary>
    [Test]
    public void AskIfItIsTime_WithASaveAlreadyAskedFor_LeavesThatSaveTheOneTaken()
    {
        var clock = new StandingClock();
        using var game = APlayingGame(clock, Autosave);
        game.Saves.AskForASave(3);

        clock.Timestamp += TimeSpan.FromHours(1).Ticks;
        var asked = game.Saves.AskIfItIsTime();
        game.Advance(ticks: 1);
        game.WaitForTheSavesAskedFor();

        var listed = game.Slots.List();
        Assert.Multiple(() =>
        {
            Assert.That(asked, Is.False);
            Assert.That(listed[3].Tick, Is.EqualTo(1), "the save asked for by hand was not written");
            Assert.That(listed[SaveSlots.TimerSlot].Tick, Is.Null, "the timer wrote over it");
        });
    }

    /// <summary>
    /// A save that could not be written is kept and reported rather than lost: it fails on the thread that
    /// writes it, where nothing above would see it, and the game plays on.
    /// </summary>
    [Test]
    public void AskForASave_WhenTheSaveCannotBeWritten_KeepsWhatItThrewAndPlaysOn()
    {
        File.WriteAllBytes(_folder, [0]);
        using var game = APlayingGame();

        game.Saves.AskForASave(1);
        game.Advance(ticks: 2);
        game.WaitForTheSavesAskedFor();

        Assert.Multiple(() =>
        {
            Assert.That(game.Saves.Failure, Is.Not.Null);
            Assert.That(game.Saves.Written, Is.Zero);
        });
    }

    /// <summary>
    /// Asking whether it is time to save allocates nothing: it happens on the frame path, where a garbage
    /// collection is a hitch (.claude/rules/performance.md).
    /// </summary>
    [Test]
    [NonParallelizable]
    public void AskIfItIsTime_OnTheFramePath_AllocatesNoBytes()
    {
        using var game = APlayingGame(new StandingClock(), TimeSpan.FromHours(1));

        var bytes = Allocation.Measure(warmUpRuns: 32, measuredRuns: 32, _ => game.Saves.AskIfItIsTime());

        Assert.That(bytes, Is.Zero);
    }

    /// <summary>The interval the tests of the timer use, which is the game's own.</summary>
    private static readonly TimeSpan Autosave = TimeSpan.FromSeconds(60);

    private APlayingGameOfItsOwn APlayingGame(TimeProvider? clock = null, TimeSpan? autosave = null) =>
        new(_folder, clock ?? new StandingClock(), autosave ?? SavedGames.NoTimer);

    /// <summary>A clock that stands still until a test moves it, counting in the units .NET ticks count in.</summary>
    private sealed class StandingClock : TimeProvider
    {
        public long Timestamp { get; set; }

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => this.Timestamp;
    }

    // A world of no modules with a session over it and its saving beside it, advanced a tick at a time the
    // way the host's own simulation thread advances it: TryAdvance, then the tick boundary where a save is
    // taken. No host and no window, so the saving is tested where no GPU is.
    private sealed class APlayingGameOfItsOwn : IDisposable
    {
        private readonly JobScheduler _jobs = new(1);
        private readonly PlaySession _session;

        public APlayingGameOfItsOwn(string folder, TimeProvider clock, TimeSpan autosave)
        {
            var world = new WorldBuilder([])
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
            var network = new LoopbackNetwork(
                1, PlaySessionBuilder.DefaultMessageByteLimit, LoopbackNetwork.DefaultInboxByteCapacity);
            _session = new PlaySessionBuilder(world, network.PeerAt(0)) { SlotCount = 1, TurnDelay = 1, CommandTypes = [] }.Build();
            this.Slots = new SaveSlots(folder);
            this.Saves = new SavedGames(world, _session, this.Slots, content: null, clock, autosave);
        }

        public SaveSlots Slots { get; }

        public SavedGames Saves { get; }

        /// <summary>Runs ticks the way the host's simulation thread runs them.</summary>
        public void Advance(int ticks)
        {
            for (var tick = 0; tick < ticks; tick++)
            {
                Assert.That(_session.TryAdvance(), Is.True, "the session could not run a tick");
                this.Saves.TakeWhatWasAskedFor();
            }
        }

        /// <summary>Waits for the saves already asked for, which is what a program does before it exits.</summary>
        public void WaitForTheSavesAskedFor() => this.Saves.WaitForTheSavesAskedFor();

        public void Dispose()
        {
            this.Saves.Dispose();
            _jobs.Dispose();
        }
    }
}
