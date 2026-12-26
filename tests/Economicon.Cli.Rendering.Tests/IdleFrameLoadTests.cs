// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// The idle game's drawn rows at a size and a window the fast tier can run: the same game of a thousand
/// workshops out of the same packs, the same screens, the same save written by the game's own timer and the
/// same catch-up over a shorter absence, drawn into a hidden window through the same code the measured rows
/// run.
/// </summary>
/// <remarks>
/// One fixture and one pass per row, each released before the next starts: a row owns SDL's process-wide
/// state for the life of its pass and only one <c>App</c> may exist in a process at a time
/// (<c>PresentationSuite.ReleaseTheLatestPass</c>). What keeps the fixture in the fast tier is the frames,
/// not the pixels: the window is the size the budget names, because the screens are laid out over a game's
/// window and a narrower one would lay them out differently.
/// </remarks>
[TestFixture]
[NonParallelizable]
public sealed class IdleFrameLoadTests
{
    // Enough frames for the saving row's second of wall clock and the catch-up row's slices to land inside a
    // measured window, and few enough that the whole fixture stays in the fast tier. The thousand frames of
    // a measured row are the benchmark's.
    private const int WarmUpFrames = 2;
    private const int MeasuredFrames = 8;

    // Short enough for the fast tier and long enough that the catch-up cannot be over before the measured
    // window opens: thirty minutes is 36,000 ticks of the game, which is 180 slices of 200 and so at least
    // 180 frames (CatchingUp.TicksPerSlice), where the warm-up draws a few dozen.
    private static readonly TimeSpan AShortAbsence = TimeSpan.FromMinutes(30);

    // Far longer than a row of this length takes, and only ever reached by a save or a catch-up that never
    // comes: the save waits out one second of the game's own timer and the absence is 180 slices of 200
    // ticks. A row that never gets there fails here rather than running until a gate gives up on it.
    private static readonly TimeSpan GiveUpAfter = TimeSpan.FromSeconds(15);

    // The row each screen is measured under, written out here so a renaming of the rows - which a stored
    // baseline is read under - is a change this test shows rather than one it follows.
    private static readonly string[] TheRowNames =
    [
        "idle:frame-workshops", "idle:frame-market", "idle:frame-upgrades", "idle:frame-yard",
        "idle:frame-settings",
    ];

    private static string TheDefaultScreen => IdleGameSuite.Screens[0];

    /// <summary>One case per screen of the game's pack, so each is a test of its own and a game of its own.</summary>
    private static IEnumerable<string> TheScreenRows => IdleGameSuite.Screens;

    /// <summary>
    /// Every screen of the game's pack draws a game of a thousand workshops, each workshop on its own patch of
    /// yard with the screen's own widgets and words over them, for every frame of the row. A row that opened
    /// the wrong screen, read the packs unpatched or drew a game whose picture had not arrived would be
    /// caught by one of these numbers.
    /// </summary>
    [TestCaseSource(nameof(TheScreenRows))]
    public void Pass_OfAScreenTheGamesPackDeclares_DrawsAThousandWorkshopsUnderThatScreen(string screen)
    {
        using var load = RunAPassOf(() => IdleFrameLoad.Showing(screen, Width, Height));
        var drawn = load.Workshops;

        Assert.Multiple(() =>
        {
            Assert.That(load.Screen, Is.EqualTo(screen));
            Assert.That(load.FramesOnAnotherScreen, Is.Zero, "frames on another screen");
            Assert.That(drawn.Workshops, Is.EqualTo(IdleGamePacks.CrowdedWorkshops), "workshops standing");
            Assert.That(drawn.Sprites, Is.EqualTo(drawn.Workshops), "workshops drawn");
            Assert.That(drawn.Patches, Is.EqualTo(drawn.Workshops), "patches of yard drawn");
            Assert.That(load.Widgets, Is.Positive, "widgets laid out");
            Assert.That(load.GlyphsDrawn, Is.Positive, "characters drawn");
            Assert.That(load.Faults(), Is.Empty, "faults");

            // A fixture's own copy of the packs and not the measured row's: a test that read and saved into
            // the folder a bench pass has in hand would delete that pass's save under it.
            Assert.That(load.ContentRoot, Does.EndWith("-test"), "the fixture's own packs");
        });
    }

    /// <summary>
    /// The saving row's game writes a save of its own timer inside the frames the row measured, so what the
    /// row's slowest frame is a number about is a frame drawn while a save was being written. A row that
    /// asked for the save by hand, left the timer off, or closed its window before the save landed would
    /// report no save here.
    /// </summary>
    [Test]
    public void Pass_OfTheSavingRow_WritesASaveOfTheGamesOwnTimerInsideTheMeasuredFrames()
    {
        using var load = RunAPassOf(() => IdleFrameLoad.SavingItself(Width, Height));

        Assert.Multiple(() =>
        {
            Assert.That(load.SavesWritten, Is.Positive, "saves the row's own frames wrote");
            Assert.That(load.SomethingIsStillToCome, Is.False, "the row ended with a save still to write");
            Assert.That(load.Workshops.Workshops, Is.EqualTo(IdleGamePacks.CrowdedWorkshops), "standing");
            Assert.That(load.Faults(), Is.Empty, "faults");
        });
    }

    /// <summary>
    /// The catch-up row carries a game really put down on: the absence becomes ticks at the game's own rate,
    /// the row's own frames run them, and the row ends with none of them left. A row whose save was not put
    /// back in time, or whose cap stopped at the hour a line naming none would stop at, would miss its ticks
    /// here.
    /// </summary>
    [Test]
    public void Pass_OfTheCatchUpRow_RunsEveryTickTheAbsenceMissedInsideTheMeasuredFrames()
    {
        using var load = RunAPassOf(() => IdleFrameLoad.CatchingUpOn(AShortAbsence, Width, Height));

        Assert.Multiple(() =>
        {
            Assert.That(
                load.TicksMissed,
                Is.EqualTo((long)AShortAbsence.TotalSeconds * TicksASecond),
                "the absence as ticks of the game");
            Assert.That(load.TicksCaughtUp, Is.Positive, "ticks the row's own frames ran");
            Assert.That(load.TicksStillToRun, Is.Zero, "ticks left when the row ended");
            Assert.That(load.CatchingUpStill, Is.False, "the game was still carrying the absence on");

            // What the catch-up took, which is the number the row is measured for and nothing judges: a row
            // that reported no time at all would leave the epic with no budget to set.
            Assert.That(load.CarriedOnIn, Is.GreaterThan(TimeSpan.Zero), "what the catch-up took");
            Assert.That(load.Faults(), Is.Empty, "faults");
        });
    }

    /// <summary>A row with no absence carries nothing on and times nothing, so its report says so.</summary>
    [Test]
    public void CarriedOnIn_OfAFrameRow_IsNoTimeAtAll()
    {
        using var load = RunAPassOf(() => IdleFrameLoad.Showing(TheDefaultScreen, Width, Height));

        Assert.Multiple(() =>
        {
            Assert.That(load.CarriedOnIn, Is.EqualTo(TimeSpan.Zero));
            Assert.That(load.TicksMissed, Is.Zero);
        });
    }

    /// <summary>
    /// A row reports its last frame as one JSON object an agent can read: the screen it drew, the workshops
    /// under it and what the row's own frames did (.claude/rules/visibility.md).
    /// </summary>
    [Test]
    public void LastFrameJson_AfterAPass_ReportsTheScreenAndTheGameItDrew()
    {
        using var load = RunAPassOf(() => IdleFrameLoad.Showing(TheDefaultScreen, Width, Height));

        using var read = JsonDocument.Parse(load.LastFrameJson);
        var frame = read.RootElement;

        Assert.Multiple(() =>
        {
            Assert.That(frame.GetProperty("screen").GetString(), Is.EqualTo(TheDefaultScreen));
            Assert.That(frame.GetProperty("framesRun").GetInt64(), Is.EqualTo(load.FramesRun));
            Assert.That(frame.GetProperty("framesOnAnotherScreen").GetInt64(), Is.Zero);
            Assert.That(frame.GetProperty("glyphsDrawn").GetInt32(), Is.Positive);
            Assert.That(
                frame.GetProperty("workshops").GetProperty("workshops").GetInt32(),
                Is.EqualTo(IdleGamePacks.CrowdedWorkshops));
        });
    }

    /// <summary>
    /// The row names of the screens are the screens the game's pack declares and nothing else, so a screen
    /// added to the pack and left out of the rows is caught here rather than going unmeasured.
    /// </summary>
    [Test]
    public void Screens_OfTheIdleSuite_AreEveryScreenTheGamesPackDeclares() =>
        Assert.That(IdleGameSuite.Screens, Is.EquivalentTo(TheScreensThePackDeclares()));

    /// <summary>Each screen's row is named after the screen, so a reader of the report knows what it drew.</summary>
    [Test]
    public void FrameRowOf_ForEveryScreen_IsNamedAfterThatScreen() =>
        Assert.That(IdleGameSuite.Screens.Select(IdleGameSuite.FrameRowOf), Is.EqualTo(TheRowNames));

    // The window the budget is stated at, which is the window the rows draw into.
    private static int Width => IdleFrameLoad.SceneWidth;

    private static int Height => IdleFrameLoad.SceneHeight;

    // How many ticks of this game a second of wall clock is, as the game's own time away counts them.
    private const int TicksASecond = 20;

    // Runs the row's whole measured window: the scene's own warm-up happens in its constructor, and a frame
    // is drawn until the row has measured its frames and whatever it was waiting for has come. The wait
    // bounds a row that never gets there rather than hanging a gate.
    private static IdleFrameLoad RunAPassOf(Func<IdleFrameLoad> scene)
    {
        var load = scene();
        try
        {
            for (var frame = 0; frame < WarmUpFrames; frame++)
            {
                load.RunTick();
            }

            load.TheRowBegins();
            var waited = System.Diagnostics.Stopwatch.StartNew();
            while (waited.Elapsed < GiveUpAfter
                && (load.FramesRun < MeasuredFrames || load.SomethingIsStillToCome))
            {
                load.RunTick();
            }

            return load;
        }
        catch
        {
            load.Dispose();
            throw;
        }
    }

    // The screens the pack's own layout file declares, read out of the file beside econ: the rows are held to
    // what the pack says and not to another list in a test.
    private static IEnumerable<string> TheScreensThePackDeclares()
    {
        var layout = Path.Combine(
            AppContext.BaseDirectory, "samples", "IdleGameScreens", "defs", "screens.json");
        Assert.That(layout, Does.Exist, "the game's screens pack is not beside econ");
        using var read = JsonDocument.Parse(
            File.ReadAllText(layout),
            new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        foreach (var def in read.RootElement.EnumerateArray())
        {
            if (string.Equals(def.GetProperty("type").GetString(), "engine:screen", StringComparison.Ordinal))
            {
                yield return def.GetProperty("id").GetString()!;
            }
        }
    }
}
