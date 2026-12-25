// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Testing;
using IdleGame.Run;
using NUnit.Framework;

namespace IdleGame.Rendering.Tests;

/// <summary>
/// Picking a saved game up again: the run reads its slot's own file and the wall clock, works the missed
/// ticks out from the two, and runs them off the thread that draws while the frames go on being drawn. The
/// cap bounds what a long absence costs at load, a clock standing before the save's own time carries nothing
/// on, and a catch-up stopped part way leaves a game that can be saved and picked up again.
/// </summary>
/// <remarks>
/// Each test opens a GPU device, so the fixture runs on its own. Every one of them makes a save of its own
/// and then sets that file's last-write time, which is how a game that was really put down for a while is
/// reached without touching the clock of the machine the test runs on.
/// </remarks>
[TestFixture]
[NonParallelizable]
public class CarryingOnFromASaveTests
{
    /// <summary>How many ticks the game is played before its save is written, so the save holds a game.</summary>
    private const long TicksBeforeTheSave = 4;

    /// <summary>The slot every test writes its save into and carries its game on from.</summary>
    private const int TheSavedSlot = 1;

    /// <summary>The slot a stopped catch-up is saved into, so the save it was carried on from still stands.</summary>
    private const int TheStoppedSlot = 2;

    /// <summary>
    /// How long a run may draw before a test gives up on its catch-up. Far past the tenths of a second a
    /// catch-up of these sizes takes, and there only so that a catch-up that never ends fails rather than
    /// hanging a gate.
    /// </summary>
    private static readonly TimeSpan LongestCatchUp = TimeSpan.FromSeconds(20);

    private SavesOfItsOwn _saves = new();

    [SetUp]
    public void MakeSavesOfItsOwn() => _saves = new SavesOfItsOwn();

    [TearDown]
    public void RemoveTheSaves() => _saves.Dispose();

    /// <summary>
    /// A game put down a few seconds ago runs the ticks of those seconds and no others, and says how many it
    /// missed, ran and has left where an agent reads it.
    /// </summary>
    [Test]
    public void CarryOn_FromASaveWrittenSecondsAgo_RunsTheTicksOfThoseSecondsAndSaysSo()
    {
        var savedTick = ASavedGame();
        PutTheSaveDownFor(TimeSpan.FromSeconds(5));

        using var game = ARunCarryingItOn(TimeAway.DefaultCapSeconds);
        CatchUpOf(game);

        var away = game.Away();
        Assert.Multiple(() =>
        {
            Assert.That(away.Slot, Is.EqualTo(TheSavedSlot));
            Assert.That(away.Refused, Is.Null);

            // Opening a window and a GPU device takes its own time between the save and the clock being
            // read, so the absence is five seconds and a little: the arithmetic itself is exact in
            // TimeAwayTests, and what this holds to is that the run ran the ticks it worked out.
            Assert.That(away.TicksMissed, Is.InRange(100, 160));
            Assert.That(away.TicksRun, Is.EqualTo(away.TicksMissed));
            Assert.That(away.TicksLeft, Is.Zero);
            Assert.That(away.Stopped, Is.False);
            Assert.That(away.Slices, Is.EqualTo(1), "a hundred ticks or so is one slice");
            Assert.That(game.Tick, Is.GreaterThanOrEqualTo(savedTick + away.TicksRun));
        });
    }

    /// <summary>
    /// An absence longer than the cap runs the cap's ticks and no more, however long the game was really put
    /// down for: what a player waits at load is bounded by the cap and not by his holiday.
    /// </summary>
    [Test]
    public void CarryOn_FromASaveWrittenLongerAgoThanTheCap_RunsTheCapsTicksAndNoMore()
    {
        ASavedGame();
        PutTheSaveDownFor(TimeSpan.FromHours(1));

        using var game = ARunCarryingItOn(capSeconds: 5);
        CatchUpOf(game);

        var away = game.Away();
        Assert.Multiple(() =>
        {
            Assert.That(away.AwaySeconds, Is.GreaterThan(3000), "the clock still says how long it really was");
            Assert.That(away.TicksMissed, Is.EqualTo(5 * TimeAway.TicksPerSecond));
            Assert.That(away.TicksRun, Is.EqualTo(5 * TimeAway.TicksPerSecond));
            Assert.That(away.TicksLeft, Is.Zero);
        });
    }

    /// <summary>
    /// A clock standing before the save's own time carries nothing on. A player who put his clock back would
    /// otherwise be owed a negative absence, and no catch-up runs at all here.
    /// </summary>
    [Test]
    public void CarryOn_FromASaveWrittenAfterTheClockSaysItIsNow_RunsNothing()
    {
        ASavedGame();
        PutTheSaveDownFor(TimeSpan.FromHours(-1));

        using var game = ARunCarryingItOn(TimeAway.DefaultCapSeconds);
        game.Frame();

        var away = game.Away();
        Assert.Multiple(() =>
        {
            Assert.That(game.CatchingUpStill, Is.False, "nothing was missed, so nothing is being caught up");
            Assert.That(away.TicksMissed, Is.Zero);
            Assert.That(away.TicksRun, Is.Zero);
            Assert.That(away.AwaySeconds, Is.Zero);
        });
    }

    /// <summary>
    /// A catch-up asked to stop runs the slice it had asked for to its end and no further slice, so the ticks
    /// it never ran stay owed and the world is left standing on a whole tick.
    /// </summary>
    [Test]
    public void StopCatchingUp_PartWayThrough_LeavesTheTicksItNeverRanOwed()
    {
        var savedTick = ASavedGame();
        PutTheSaveDownFor(TimeSpan.FromSeconds(120));

        using var game = ARunCarryingItOn(TimeAway.DefaultCapSeconds);
        StopTheCatchUpOnceItHasRunASlice(game);

        var away = game.Away();
        Assert.Multiple(() =>
        {
            Assert.That(away.Stopped, Is.True);
            Assert.That(away.TicksRun, Is.GreaterThan(0).And.LessThan(away.TicksMissed));
            Assert.That(away.TicksLeft, Is.EqualTo(away.TicksMissed - away.TicksRun));
            Assert.That(
                away.TicksRun % CatchingUp.TicksPerSlice,
                Is.Zero,
                "a stop leaves whole slices of whole ticks run, never part of one");
            Assert.That(game.Tick, Is.GreaterThanOrEqualTo(savedTick + away.TicksRun));
        });
    }

    /// <summary>
    /// A game whose catch-up was stopped is a game like any other: it saves, and a run that loads that save
    /// stands where the stopped one stood and plays on from there.
    /// </summary>
    [Test]
    public void StopCatchingUp_ThenSaveAndLoadThatSlot_PicksTheGameUpWhereItStopped()
    {
        ASavedGame();
        PutTheSaveDownFor(TimeSpan.FromSeconds(120));
        long stoppedAt;
        using (var stopped = ARunCarryingItOn(TimeAway.DefaultCapSeconds))
        {
            StopTheCatchUpOnceItHasRunASlice(stopped);
            stoppedAt = SaveTo(stopped, TheStoppedSlot);
        }

        // No cap, so nothing of the time away is carried on again: what is tested here is that the stopped
        // game loads and stands where it stopped, not that it catches up a second time.
        using var carried = IdleGameRun.Open(ALine(capSeconds: 0) with { LoadSlot = TheStoppedSlot }, Content);
        carried.Frame();

        Assert.Multiple(() =>
        {
            Assert.That(carried.Away().Refused, Is.Null);
            Assert.That(carried.Tick, Is.GreaterThanOrEqualTo(stoppedAt));
            Assert.That(stoppedAt, Is.GreaterThan(TicksBeforeTheSave), "the stopped game had caught up some");
        });
    }

    /// <summary>
    /// A slot with nothing in it is refused with a message naming it, and the run plays on as a new game
    /// rather than failing: a save is untrusted input wherever it came from (design section 8).
    /// </summary>
    [Test]
    public void CarryOn_FromASlotHoldingNothing_IsRefusedNamingTheSlotAndPlaysOnAsANewGame()
    {
        using var game = IdleGameRun.Open(ALine(TimeAway.DefaultCapSeconds) with { LoadSlot = 3 }, Content);
        game.Frame();

        var away = game.Away();
        Assert.Multiple(() =>
        {
            Assert.That(away.Refused, Is.Not.Null.And.Contains("Slot 3"));
            Assert.That(away.TicksMissed, Is.Zero, "there was no file, so there was no time away to read");
            Assert.That(game.CatchingUpStill, Is.False);
        });
    }

    /// <summary>
    /// The equality the whole feature rests on: a game carried on for the ticks it missed stands in the same
    /// state as the same game played those ticks live, hash for hash. The catch-up runs them as fast as the
    /// machine can and the live run at the game's own twenty a second, so if the catch-up took any shortcut,
    /// ran a tick twice or lost the session the save was taken in, these two hashes would differ.
    /// </summary>
    /// <remarks>
    /// Slow: the live side really plays the ticks at the game's own rate, which is seconds of wall clock.
    /// Both runs are asked for the hash through the simulation's own control, which answers between ticks and
    /// says which tick it answered for, so the two are compared at the same tick and not at whatever tick
    /// each happened to reach.
    /// </remarks>
    [Test]
    [Category("Slow")]
    public void CarryOn_ForTheTicksItMissed_ReachesTheHashOfTheSameGamePlayedLive()
    {
        ASavedGame();
        PutTheSaveDownFor(TimeSpan.FromSeconds(2));

        // One at a time: only one window and GPU device may exist in a process, so the caught-up run is
        // opened, read and closed before the live one is opened on the same slot.
        long tick;
        ulong hash;
        long ran;
        int slices;
        using (var caughtUp = ARunCarryingItOn(TimeAway.DefaultCapSeconds))
        {
            CatchUpOf(caughtUp);
            (tick, hash) = TheNextStateHashOf(caughtUp);
            (ran, slices) = (caughtUp.Away().TicksRun, caughtUp.Away().Slices);
        }

        // The same slot again with no cap, so this run carries nothing on and plays the missed ticks at the
        // game's own rate instead, which is what "live" means here.
        using var live = IdleGameRun.Open(ALine(capSeconds: 0) with { LoadSlot = TheSavedSlot }, Content);
        var played = TheStateHashAt(live, tick);

        TestContext.Out.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"caught up {ran} ticks in {slices} slices to tick {tick}: {hash:x16} against {played:x16} played live"));
        Assert.That(hash, Is.EqualTo(played));
    }

    /// <summary>
    /// A frame drawn while the game is catching up allocates nothing on the thread that draws. The catch-up
    /// asks for its slices from that thread, once a frame, so a slice that allocated would make a garbage
    /// collection in the middle of a catch-up of tens of thousands of ticks
    /// (.claude/rules/performance.md, *Nothing allocates per tick or per frame*).
    /// </summary>
    [Test]
    public void Frame_WhileTheGameCatchesUp_AllocatesNoBytesOnTheThreadThatDraws()
    {
        ASavedGame();
        PutTheSaveDownFor(TimeSpan.FromSeconds(600));
        using var game = ARunCarryingItOn(TimeAway.DefaultCapSeconds);
        WarmedFrame.Warm(game);

        var bytes = Allocation.Measure(warmUpRuns: 32, measuredRuns: 64, _ => game.Frame());

        Assert.Multiple(() =>
        {
            Assert.That(bytes, Is.Zero);

            // What was measured, so frames drawn after the catch-up had ended can never be read as frames
            // drawn while it ran: the ten minutes put down above are far more ticks than these frames ask for.
            Assert.That(game.CatchingUpStill, Is.True, "the catch-up ended before the frames were measured");
            Assert.That(game.TicksCaughtUp, Is.GreaterThan(0), "no measured frame ran a slice");
        });
    }

    /// <summary>Where the game's pack is read from, which is the one beside the test's own binaries.</summary>
    private static string Content => IdleGameRun.BesideTheProgram;

    // A small hidden window, the test's own save folder and no timer of the game's own: what every run here
    // is opened with. Small because what the window's size changes is how much is drawn, and these tests are
    // about the ticks, not the picture.
    private IdleGameArguments ALine(int capSeconds) =>
        new(IdleGameArguments.FewestTicks, IdleGameArguments.DefaultSeed, Width: 64, Height: 64,
            Report: null, _saves.Folder, AutosaveSeconds: 0, SaveSlot: null, LoadSlot: null, capSeconds,
            PlayerFolder: _saves.Player);

    private IdleGameRun ARunCarryingItOn(int capSeconds) =>
        IdleGameRun.Open(ALine(capSeconds) with { LoadSlot = TheSavedSlot }, Content);

    // A game played a few ticks and saved by hand, which is what the tests here carry on from. Gives the
    // tick the save was taken at.
    private long ASavedGame()
    {
        using var game = IdleGameRun.Open(
            ALine(TimeAway.DefaultCapSeconds) with { Ticks = TicksBeforeTheSave }, Content);
        while (!game.HasPlayed(TicksBeforeTheSave))
        {
            game.Frame();
        }

        return SaveTo(game, TheSavedSlot);
    }

    // Asks for a save of one slot and draws on until it has been written, as the program's own loop does:
    // the copy is taken on the world's thread at a tick boundary and the bytes are written on a thread of
    // their own, so a run that stopped the moment it asked would stop before either had happened. Gives the
    // tick the save was taken at.
    private static long SaveTo(IdleGameRun game, int slot)
    {
        var written = game.SavesWritten;
        var waited = System.Diagnostics.Stopwatch.StartNew();
        game.AskForASave(slot);
        while (game.SavesWritten == written && waited.Elapsed < LongestCatchUp)
        {
            game.Frame();
        }

        game.WaitForTheSavesAskedFor();
        return game.Saves().Slots[slot].Tick
            ?? throw new InvalidOperationException(
                string.Create(CultureInfo.InvariantCulture, $"slot {slot} holds no save"));
    }

    // Puts the save's own file back in time, which is a game really put down for that long: the run reads
    // the file's last-write time and the wall clock, and neither is this test's to fake.
    private void PutTheSaveDownFor(TimeSpan away) =>
        File.SetLastWriteTimeUtc(
            new SaveSlots(_saves.Folder).FileOf(TheSavedSlot), DateTime.UtcNow - away);

    // Draws frame after frame until the game has caught up on every tick it missed, as the program's own
    // loop does. The wait bounds a catch-up that never ends rather than hanging a gate.
    private static void CatchUpOf(IdleGameRun game)
    {
        var waited = System.Diagnostics.Stopwatch.StartNew();
        while (game.CatchingUpStill && waited.Elapsed < LongestCatchUp)
        {
            game.Frame();
        }

        Assert.That(game.CatchingUpStill, Is.False, "the catch-up never ended");
    }

    // Stops the catch-up as soon as it has a slice behind it, and draws on until the slice it had asked for
    // has finished, which is where the world stands on a whole tick with nothing outstanding.
    private static void StopTheCatchUpOnceItHasRunASlice(IdleGameRun game)
    {
        var waited = System.Diagnostics.Stopwatch.StartNew();
        while (game.TicksCaughtUp == 0 && waited.Elapsed < LongestCatchUp)
        {
            game.Frame();
        }

        game.StopCatchingUp();
        CatchUpOf(game);
    }

    // The hash of the state the run stands in at its next tick boundary, and the tick it was taken at. The
    // simulation answers it between ticks, so nothing here reads a store a tick is changing.
    private static (long Tick, ulong Hash) TheNextStateHashOf(IdleGameRun game)
    {
        var waited = System.Diagnostics.Stopwatch.StartNew();
        game.AskForTheStateHash();
        while (waited.Elapsed < LongestCatchUp)
        {
            game.Frame();
            if (game.TryReadTheStateHash(out var tick, out var hash))
            {
                return (tick, hash);
            }
        }

        throw new InvalidOperationException("the simulation answered no state hash");
    }

    // The hash of the state the run stands in at one named tick, asked for again after every answer so that
    // every tick the game passes through is offered. The game plays at twenty ticks a second and the frames
    // come far faster, so no tick goes by unasked.
    private static ulong TheStateHashAt(IdleGameRun game, long wanted)
    {
        var waited = System.Diagnostics.Stopwatch.StartNew();
        while (waited.Elapsed < LongestCatchUp)
        {
            var (tick, hash) = TheNextStateHashOf(game);
            if (tick == wanted)
            {
                return hash;
            }

            Assert.That(tick, Is.LessThan(wanted), "the game ran past the tick the hash was wanted at");
        }

        throw new InvalidOperationException("the game never reached the tick the hash was wanted at");
    }
}
