// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Testing;
using Economicon.UI;
using IdleGame.Presentation;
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
    /// A window the pack's own panel fits in, so the frames really lay the screen out and a click by widget
    /// ID reaches the button rather than being refused as covered. The panel is 420 by 620 pixels
    /// (samples/IdleGameScreens/defs/screens.json).
    /// </summary>
    /// <summary>How many digits a number is written with, which is how many glyphs a frame has to warm.</summary>
    private const int TheDigits = 10;

    private const int PanelWidth = 480;

    private const int PanelHeight = 700;

    /// <summary>
    /// How long a test that watches a catch-up puts the save down for: an hour, which the default cap runs
    /// whole, at seventy-two thousand ticks in three hundred and sixty slices. Far more slices than the
    /// frames below draw, so the catch-up is still running while they watch it and click its stop button.
    /// </summary>
    private static readonly TimeSpan LongEnoughToWatch = TimeSpan.FromHours(1);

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
    /// Slow: the save really is put down for seconds of wall clock before either run opens it. Both worlds
    /// are stopped where they are compared rather than asked for a hash while they run on, so the comparison
    /// cannot miss its tick however busy the PC is (work/m7-idle-game/plan.json, T12): the caught-up run is
    /// held at the boundary its catch-up left it on, and the live run, which carries nothing on and so runs
    /// these ticks as the game's own plain ticks, is held at its save and stepped to that same tick. What a
    /// tick does is no business of the schedule that asks for it, so holding the live side changes none of
    /// the state being compared; that it took no catch-up of its own is asserted here.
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
            (tick, hash) = TheWorldHeldStill.HashWhereItStands(caughtUp);
            (ran, slices) = (caughtUp.Away().TicksRun, caughtUp.Away().Slices);
        }

        // The same slot again with no cap, so this run carries nothing on: the ticks between the save and
        // the compared tick are plain ticks of the game here, run through no catch-up at all, which is what
        // "live" means. They are asked for as one step of a world held still, so the tick they end on is
        // exactly the tick the caught-up run was hashed at.
        using var live = IdleGameRun.Open(ALine(capSeconds: 0) with { LoadSlot = TheSavedSlot }, Content);
        var played = TheWorldHeldStill.HashAt(live, tick);

        TestContext.Out.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"caught up {ran} ticks in {slices} slices to tick {tick}: {hash:x16} against {played:x16} played live"));
        Assert.Multiple(() =>
        {
            Assert.That(live.Away().TicksMissed, Is.Zero, "the live run carried a catch-up on of its own");
            Assert.That(live.Tick, Is.EqualTo(tick), "the live run was not left on the tick it was compared at");
            Assert.That(hash, Is.EqualTo(played));
        });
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
        PutTheSaveDownFor(LongEnoughToWatch);
        using var game = ARunCarryingItOn(TimeAway.DefaultCapSeconds);
        WarmedFrame.Warm(game);

        // The screen this run opens on says how far the catch-up has got, so its digits are warmed with the
        // rest of the frame: the first frame that wants a glyph the atlas does not hold carries it to the
        // GPU, which is one-off work per character (work/m7-idle-game/progress.md, T13).
        DrawUntilEveryDigitHasBeenDrawn(game);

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

    /// <summary>
    /// The player's own way of stopping a catch-up: a click on the stop button of the screen the game opens
    /// on, aimed by the widget ID the pack's layout gave it. The press reaches the catch-up through the
    /// game's own binding, the world is left standing on a whole tick, and the run reports the ticks it
    /// missed, ran and has left (work/m7-idle-game/plan.json, T13).
    /// </summary>
    [Test]
    public void Click_OfTheStopButtonByItsId_StopsTheCatchUpAndLeavesTheTicksItNeverRanOwed()
    {
        ASavedGame();
        PutTheSaveDownFor(LongEnoughToWatch);
        using var game = ARunCarryingItOnInAWindowTheScreenFitsIn();
        DrawUntilASliceHasRun(game);

        var refusal = game.Screens.Click("idle.screens:stop-carrying-on", game.Frames);
        CatchUpOf(game);

        var away = game.Away();
        Assert.Multiple(() =>
        {
            Assert.That(refusal, Is.EqualTo(InputRefusal.None), "the pointer could not reach the button");
            Assert.That(away.Stopped, Is.True, "the click did not reach the catch-up");
            Assert.That(away.TicksRun, Is.GreaterThan(0).And.LessThan(away.TicksMissed));
            Assert.That(away.TicksLeft, Is.EqualTo(away.TicksMissed - away.TicksRun));
            Assert.That(
                away.TicksRun % CatchingUp.TicksPerSlice,
                Is.Zero,
                "a stop leaves whole slices of whole ticks run, never part of one");
        });
    }

    /// <summary>
    /// A new game was away no time at all, so the line about carrying on and the button that ends it are not
    /// on its screen at all: the layout shows both only while the game is really catching up, so there is
    /// nothing to read and nothing to press (goal.md of work/idle-game-polish, <i>Done when</i>).
    /// </summary>
    [Test]
    public void Screen_OfANewGame_ShowsNeitherTheCarryingOnLineNorItsStopButton()
    {
        using var game = IdleGameRun.Open(ALineShowingThePanel(TimeAway.DefaultCapSeconds), Content);
        WarmedFrame.Warm(game);

        var refusal = game.Screens.Click("idle.screens:stop-carrying-on", game.Frames);
        game.Frame();

        Assert.Multiple(() =>
        {
            Assert.That(IsShownOn(game, "idle.screens:carrying-on"), Is.False);
            Assert.That(IsShownOn(game, "idle.screens:stop-carrying-on"), Is.False);
            Assert.That(
                refusal,
                Is.EqualTo(InputRefusal.Hidden),
                "a widget the reading hides takes no click, and says which reason it was");
            Assert.That(game.Away().TicksMissed, Is.Zero, "a new game was away no time at all");
            Assert.That(game.StopRequested, Is.False, "the press stopped the run");
        });
    }

    /// <summary>
    /// A game picked up from a save shows both while it is still catching up: that is the one state the line
    /// and its button apply in, and the player reads how far it has got and may end it.
    /// </summary>
    [Test]
    public void Screen_OfAGameStillCatchingUp_ShowsTheCarryingOnLineAndItsStopButton()
    {
        ASavedGame();
        PutTheSaveDownFor(LongEnoughToWatch);
        using var game = ARunCarryingItOnInAWindowTheScreenFitsIn();
        DrawUntilASliceHasRun(game);

        Assert.Multiple(() =>
        {
            Assert.That(game.CatchingUpStill, Is.True, "the catch-up ended before the screen was read");
            Assert.That(IsShownOn(game, "idle.screens:carrying-on"), Is.True);
            Assert.That(IsShownOn(game, "idle.screens:stop-carrying-on"), Is.True);
            Assert.That(
                game.Screens.Click("idle.screens:stop-carrying-on", game.Frames),
                Is.EqualTo(InputRefusal.None),
                "the button the reading shows takes a click");
        });
    }

    /// <summary>
    /// Once the game has carried the whole time away on there is nothing left to carry on, so the line and
    /// its button leave the screen and a press can no longer reach it. A run that ran every tick it missed
    /// must not report itself as cut short (.claude/rules/visibility.md).
    /// </summary>
    [Test]
    public void Screen_AfterTheWholeTimeAwayWasCarriedOn_TakesTheCarryingOnLineAndItsStopButtonOffAgain()
    {
        ASavedGame();
        PutTheSaveDownFor(TimeSpan.FromSeconds(5));
        using var game = IdleGameRun.Open(
            ALineShowingThePanel(TimeAway.DefaultCapSeconds) with { LoadSlot = TheSavedSlot }, Content);
        CatchUpOf(game);
        WarmedFrame.Warm(game);

        var refusal = game.Screens.Click("idle.screens:stop-carrying-on", game.Frames);
        game.Frame();

        var away = game.Away();
        Assert.Multiple(() =>
        {
            Assert.That(IsShownOn(game, "idle.screens:carrying-on"), Is.False);
            Assert.That(IsShownOn(game, "idle.screens:stop-carrying-on"), Is.False);
            Assert.That(refusal, Is.EqualTo(InputRefusal.Hidden));
            Assert.That(away.TicksRun, Is.EqualTo(away.TicksMissed), "the catch-up had not finished");
            Assert.That(away.Stopped, Is.False, "a finished catch-up reported itself as stopped");
        });
    }

    /// <summary>
    /// How far the catch-up has got is readable while it runs, not only out of the report a finished run
    /// prints: the screen the game opens on says it in the pack's own wording, and the run's report says the
    /// same ticks, so an agent watching without a window sees a catch-up advance
    /// (.claude/rules/visibility.md).
    /// </summary>
    [Test]
    [Category("Slow")]
    public void CatchUp_WhileItIsStillRunning_SaysHowFarItHasGotOnTheScreenAndInTheReport()
    {
        ASavedGame();
        PutTheSaveDownFor(LongEnoughToWatch);
        using var game = ARunCarryingItOnInAWindowTheScreenFitsIn();
        DrawUntilASliceHasRun(game);

        // Drawn until the screen says a second of the time away has been carried on, which is twenty ticks:
        // the frames are drawn far faster than the slices finish, so the first frames of a catch-up say nil.
        DrawUntil(game, () => SecondsCarriedOnShown(game) > 0);

        var report = game.Report();
        Assert.Multiple(() =>
        {
            Assert.That(game.CatchingUpStill, Is.True, "the catch-up ended before it was read");
            Assert.That(
                TheScreenOf(report, "idle.screens:carrying-on"),
                Does.StartWith("Carrying on from where you left off: "),
                "the pack's wording did not reach the screen");
            Assert.That(
                SecondsCarriedOnShown(game),
                Is.EqualTo(report.Away.TicksRun / TimeAway.TicksPerSecond),
                "the screen and the report disagree about how far the catch-up has got");
            Assert.That(report.Away.TicksLeft, Is.GreaterThan(0), "the report says nothing is left to run");
        });
    }

    /// <summary>
    /// A warmed frame showing the screen the game opens on while it carries the time away on allocates
    /// nothing on the thread that draws: the catch-up writes its progress into the screen's own numbers once
    /// a frame, and a garbage collection in the middle of one is a hitch
    /// (.claude/rules/performance.md, <i>Nothing allocates per tick or per frame</i>).
    /// </summary>
    [Test]
    public void Frame_ShowingHowFarTheCatchUpHasGot_AllocatesNoBytesOnTheFrameThread()
    {
        ASavedGame();
        PutTheSaveDownFor(LongEnoughToWatch);
        using var game = ARunCarryingItOnInAWindowTheScreenFitsIn();
        WarmedFrame.Warm(game);
        DrawUntilEveryDigitHasBeenDrawn(game);

        var bytes = Allocation.Measure(warmUpRuns: 32, measuredRuns: 64, _ => game.Frame());

        var shown = game.Report().Screen;
        Assert.Multiple(() =>
        {
            Assert.That(bytes, Is.Zero);

            // What was measured, so frames that drew no screen or ran no slice can never be read as frames
            // that allocated nothing.
            Assert.That(shown.Screen, Is.EqualTo(IdleGameArguments.DefaultScreen));
            Assert.That(shown.GlyphsDrawn, Is.Positive, "the measured frames drew no text");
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

    // The same line in a window the pack's own panel fits in, which is what the tests that read and click
    // the screen need: a widget laid out past the window's edge refuses a pointer.
    private IdleGameArguments ALineShowingThePanel(int capSeconds) =>
        ALine(capSeconds) with { Width = PanelWidth, Height = PanelHeight };

    private IdleGameRun ARunCarryingItOnInAWindowTheScreenFitsIn() =>
        IdleGameRun.Open(
            ALineShowingThePanel(TimeAway.DefaultCapSeconds) with { LoadSlot = TheSavedSlot }, Content);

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
        DrawUntilASliceHasRun(game);
        game.StopCatchingUp();
        CatchUpOf(game);
    }

    // Draws frame after frame until the screen has said every digit at least once. The first frame that
    // wants a glyph the atlas does not hold yet carries that glyph to the GPU, which is one-off work per
    // character and not work a frame does again (Economicon.UI, GlyphSupply); a frame measured before the
    // digits were there would count that warming as its own. The seconds the screen says climb in tens, so
    // every digit comes round inside the first hundred of them.
    private static void DrawUntilEveryDigitHasBeenDrawn(IdleGameRun game)
    {
        var digits = new SortedSet<char>();
        DrawUntil(game, () =>
        {
            digits.UnionWith(game.Readings.SecondsCaughtUp.ToString(CultureInfo.InvariantCulture));
            return digits.Count == TheDigits;
        });
    }

    // Draws frame after frame until the catch-up has a slice behind it, which is where it has something to
    // show and something left to stop.
    private static void DrawUntilASliceHasRun(IdleGameRun game) =>
        DrawUntil(game, () => game.TicksCaughtUp > 0);

    // Draws frame after frame until the game says what the test is waiting for. The wait bounds a game that
    // never reaches it rather than hanging a gate.
    private static void DrawUntil(IdleGameRun game, Func<bool> reached)
    {
        var waited = System.Diagnostics.Stopwatch.StartNew();
        while (!reached() && waited.Elapsed < LongestCatchUp)
        {
            game.Frame();
        }

        Assert.That(reached(), Is.True, $"the game did not reach it in {LongestCatchUp}");
    }

    // How many seconds of the time away the screen says have been carried on, read out of the widget tree
    // the run reports: what the test is about is the number a player sees, not the one the run counts.
    private static long SecondsCarriedOnShown(IdleGameRun game)
    {
        var said = TheScreenOf(game.Report(), "idle.screens:carrying-on");
        var from = said.IndexOf(": ", StringComparison.Ordinal) + 2;
        var to = said.IndexOf(" of ", StringComparison.Ordinal);
        return long.Parse(said[from..to], CultureInfo.InvariantCulture);
    }

    // Whether the screen the run reports is showing the widget of that ID at all, read out of the same tree
    // an agent reads: a widget a reading hides is in the tree and reads as not shown, so an agent can tell a
    // widget the game chose to hide from one no pack declares.
    private static bool IsShownOn(IdleGameRun game, string id)
    {
        ArgumentNullException.ThrowIfNull(game);
        using var json = JsonDocument.Parse(game.Report().ToJson());
        foreach (var widget in json.RootElement
            .GetProperty("screen").GetProperty("tree").GetProperty("widgets").EnumerateArray())
        {
            if (string.Equals(widget.GetProperty("id").GetString(), id, StringComparison.Ordinal))
            {
                return widget.GetProperty("shown").GetBoolean();
            }
        }

        Assert.Fail($"the screen holds no widget called '{id}'");
        return false;
    }

    // What the widget of that ID says on the screen the run reports, which is the tree an agent reads and a
    // modder patches by.
    private static string TheScreenOf(IdleGameReport report, string id)
    {
        using var json = JsonDocument.Parse(report.ToJson());
        foreach (var widget in json.RootElement
            .GetProperty("screen").GetProperty("tree").GetProperty("widgets").EnumerateArray())
        {
            if (string.Equals(widget.GetProperty("id").GetString(), id, StringComparison.Ordinal))
            {
                return widget.GetProperty("text").GetString()!;
            }
        }

        Assert.Fail($"the screen holds no widget called '{id}'");
        return string.Empty;
    }

}
