// SPDX-License-Identifier: AGPL-3.0-only

extern alias idlegame;

using Economicon.Core;
using Economicon.Render;
using idlegame::IdleGame.Run;

namespace Economicon.Cli;

/// <summary>
/// The idle game's own drawn rows: a normal game of a thousand workshops played offscreen at 2560 by 1440,
/// one row per screen its pack declares, one row that plays while the game saves itself, and one row that
/// carries a saved game on over the time it was put down
/// (work/m7-idle-game/plan.json, T10).
/// </summary>
/// <remarks>
/// <para>
/// The game is the program a player starts (<see cref="IdleGameRun"/>), opened over a copy of its own packs
/// with the workshop kinds patched to stand a thousand from the first tick. A row that built a second
/// assembly of the game would measure a game nobody plays, so econ reaches the composition from inside
/// exactly as the game's own rendering tests do; what differs between the rows is the line the game is
/// opened for and nothing else.
/// </para>
/// <para>
/// The frame rows leave the game's own save timer off and show one screen for the whole pass. The saving row
/// turns the timer on and holds its window open until a save has been written in full, because how many
/// frames a second of wall clock takes is the machine's to say. The catch-up row opens the game from a save
/// whose file was put back in time, which is a game really put down for that long, and holds its window open
/// until every tick the game missed has run.
/// </para>
/// </remarks>
internal sealed partial class IdleFrameLoad : IDisposable
{
    /// <summary>The width in pixels of the target the budget was measured on.</summary>
    internal const int SceneWidth = 2_560;

    /// <summary>The height in pixels of the target the budget was measured on.</summary>
    internal const int SceneHeight = 1_440;

    /// <summary>The slot the catch-up row saves the game it carries on into.</summary>
    internal const int Slot = 0;

    // What the two rows with no screen of their own name their folders. A frame row is named after its
    // screen, which is what names its row too (NameOf).
    private const string SavingFolder = "saving";
    private const string CatchUpFolder = "catch-up";

    /// <summary>
    /// How often the saving row's game saves itself: every second, which is the shortest cadence that still
    /// goes through the game's own timer rather than through a save asked for by hand. The row is over as
    /// soon as one save has been written, so the cadence decides how long the row waits and not how many
    /// saves it measures.
    /// </summary>
    internal const int SavesItselfEverySeconds = 1;

    /// <summary>
    /// How far the game is played before the catch-up row's save is taken, so the save holds a game that has
    /// run rather than a world on its first tick.
    /// </summary>
    internal const long TicksBeforeTheSave = 20;

    // What a fixture's folders are named after the measured row's own, so a test never reads or saves into
    // what a bench pass has in hand (ModDevModeFolders keeps the same two apart).
    private const string TestFolders = "-test";

    // The most frames the warm-up may take before the scene gives up, well above what it has needed: a game
    // whose picture, yard or glyphs never arrive would otherwise warm up for ever.
    private const int MostWarmUpFrames = 4_096;

    // The first tick the world publishes at, which is the earliest a frame can have drawn the game
    // (IdleGameRun.HasPlayed).
    private const long FirstTick = 1;

    // The longest the setup may wait for a save of its own to be written before it gives up. Only ever
    // reached by a save that never lands; a save of this game is written in milliseconds.
    private static readonly TimeSpan LongestSave = TimeSpan.FromSeconds(30);

    private readonly string _root;
    private readonly string _saves;
    private readonly string _player;
    private readonly string _screen;
    private readonly NamespacedId _screenId;
    private readonly TimeSpan _away;
    private readonly bool _savesItself;
    private readonly int _widthInPixels;
    private readonly int _heightInPixels;
    private readonly IdleGameRun _game = null!;

    // Running from the moment the row's measured window opens until the frame that finds the absence carried
    // on, which is what the catch-up row reports beside its frame times: how long a night away took
    // (work/m7-idle-game/plan.json, T10). A frame row never starts it.
    private readonly System.Diagnostics.Stopwatch _carryingOn = new();

    private FrameReport? _render;
    private long _framesRun;
    private long _framesOnAnotherScreen;
    private long _savesWhenTheRowBegan;
    private long _ticksCaughtUpWhenTheRowBegan;

    private IdleFrameLoad(
        string name, string screen, TimeSpan away, bool savesItself, int widthInPixels, int heightInPixels)
    {
        ArgumentNullException.ThrowIfNull(screen);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(widthInPixels);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(heightInPixels);

        _screen = screen;
        _screenId = new NamespacedId(screen);
        _away = away;
        _savesItself = savesItself;
        _widthInPixels = widthInPixels;
        _heightInPixels = heightInPixels;
        (_root, this.WrotePacks) = IdleGamePacks.CrowdedUnder(IdleGamePacks.FolderFor(name));
        (_saves, _player) = IdleGamePacks.WritingFoldersFor(name);

        try
        {
            if (away > TimeSpan.Zero)
            {
                SaveAGameAndPutItDownFor(away);
            }

            _game = IdleGameRun.Open(TheLine(savesItself), _root);
            WarmUpUntilAFrameHasDrawnTheWholeGame();
        }
        catch
        {
            _game?.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Whether this pass had to write the packs rather than read the copy already there, which costs a pass
    /// its first reads on a PC with a virus scanner in the path
    /// (<see cref="ScreenOpenUnderLoad.WrotePack"/>).
    /// </summary>
    internal bool WrotePacks { get; }

    /// <summary>
    /// A new game of a thousand workshops showing one screen for the whole pass, with the game's own save
    /// timer off, at the size the budget names.
    /// </summary>
    internal static IdleFrameLoad Showing(string screen) =>
        new(NameOf(screen), screen, TimeSpan.Zero, savesItself: false, SceneWidth, SceneHeight);

    /// <summary>
    /// The same in a window of the caller's, which is how a test runs the row's wiring. Its packs and its
    /// slots sit in folders of their own, beside the measured row's, so a test never saves into what a bench
    /// pass is reading (<c>ModDevModeFolders</c> keeps the same two apart).
    /// </summary>
    internal static IdleFrameLoad Showing(string screen, int areaWidth, int areaHeight) =>
        new($"{NameOf(screen)}{TestFolders}", screen, TimeSpan.Zero, savesItself: false, areaWidth, areaHeight);

    /// <summary>
    /// The row name of a screen: the name part of its ID, so the row a screen is measured under is named
    /// after the screen the pack declares rather than after a list in this file.
    /// </summary>
    internal static string NameOf(string screen) => new NamespacedId(screen).Name;

    /// <summary>
    /// The same game with its own save timer on, so a save is taken and written while the frames of the pass
    /// are being drawn.
    /// </summary>
    internal static IdleFrameLoad SavingItself() =>
        new(
            SavingFolder,
            IdleGameArguments.DefaultScreen,
            TimeSpan.Zero,
            savesItself: true,
            SceneWidth,
            SceneHeight);

    /// <summary>The same in a window of the caller's and in folders of its own.</summary>
    internal static IdleFrameLoad SavingItself(int areaWidth, int areaHeight) =>
        new(
            SavingFolder + TestFolders,
            IdleGameArguments.DefaultScreen,
            TimeSpan.Zero,
            savesItself: true,
            areaWidth,
            areaHeight);

    /// <summary>
    /// A saved game of a thousand workshops carried on over <paramref name="away"/> of time away: the save is
    /// written by a game of the same packs, its file is put back in time by that much, and the game is opened
    /// again from it with a cap long enough to carry the whole absence on.
    /// </summary>
    internal static IdleFrameLoad CatchingUpOn(TimeSpan away)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(away, TimeSpan.Zero);
        return new(
            CatchUpFolder, IdleGameArguments.DefaultScreen, away, savesItself: false, SceneWidth, SceneHeight);
    }

    /// <summary>The same in a window of the caller's and over a shorter absence, which is how a test runs it.</summary>
    internal static IdleFrameLoad CatchingUpOn(TimeSpan away, int areaWidth, int areaHeight)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(away, TimeSpan.Zero);
        return new(
            CatchUpFolder + TestFolders,
            IdleGameArguments.DefaultScreen,
            away,
            savesItself: false,
            areaWidth,
            areaHeight);
    }

    /// <summary>The screen the pass shows for every one of its frames.</summary>
    internal string Screen => _screen;

    /// <summary>
    /// Whether the pass still has something its measured window has to contain: a save of the game's own
    /// timer not yet written, or a tick the game missed not yet run. A frame row has neither and says no, so
    /// its window is the frames it was asked for.
    /// </summary>
    internal bool SomethingIsStillToCome =>
        (_savesItself && _game.SavesWritten == _savesWhenTheRowBegan) || _game.CatchingUpStill;

    /// <summary>One frame of the game as a bench row times it (<see cref="FramePass"/>).</summary>
    internal Action<long> FrameTick(TimeProvider time) =>
        new FramePass(
            RunTick,
            () => FrameEvidence.Of(_render!, _game.Readings.ShownTick),
            () => _render!.CompletedFrame,
            _game.Host.CompletedFrameTime,
            _game.Host.WaitForFrame,
            time).Tick;

    /// <summary>
    /// What the row records as its measured window opens, so the saves and the caught-up ticks it reports are
    /// the ones its own frames did. Run once, between the warm-up and the first measured frame.
    /// </summary>
    internal void TheRowBegins()
    {
        _savesWhenTheRowBegan = _game.SavesWritten;
        _ticksCaughtUpWhenTheRowBegan = _game.TicksCaughtUp;
        _framesRun = 0;
        _framesOnAnotherScreen = 0;
        if (_away > TimeSpan.Zero && _game.CatchingUpStill)
        {
            _carryingOn.Restart();
        }
    }

    /// <summary>One frame of the game, exactly as the program's own loop draws one.</summary>
    internal void RunTick()
    {
        _render = _game.Frame();
        _framesRun++;

        // Counted rather than gathered: a frame that drew another screen than the row's would make every
        // number of the pass a number about something else, and reading the game's report allocates. The
        // comparison is of two IDs and not of their text, which would allocate a string a frame.
        if (_game.Screens.Screen != _screenId)
        {
            _framesOnAnotherScreen++;
        }

        // Stopped by the frame that finds the absence carried on, so what the row reports is the time its own
        // frames took over it. Two branches and a clock reading on the one row that has an absence; a frame
        // row leaves at the first of them.
        if (_carryingOn.IsRunning && !_game.CatchingUpStill)
        {
            _carryingOn.Stop();
        }
    }

    /// <summary>Waits for a save still in flight, closes the game's window and shuts SDL down.</summary>
    public void Dispose()
    {
        if (_game is not null)
        {
            _game.WaitForTheSavesAskedFor();
            _game.Dispose();
        }
    }
}
