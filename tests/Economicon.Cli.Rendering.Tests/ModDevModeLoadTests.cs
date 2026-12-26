// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// The <c>mod-dev-mode</c> scene with the mode on, at a size the fast tier can run: the same pack in a folder
/// of its own, the same real watcher over it, the same three saves - the layout file, the theme file and the
/// text file - and the same wiring as the measured row, drawn into a hidden window. The row with the mode off
/// is <see cref="ModDevModeOffLoadTests"/>; the two are fixtures of their own because only one <c>App</c> may
/// exist in a process at a time.
/// </summary>
/// <remarks>
/// One pass for the whole fixture: every save waits out the watcher's own 250 ms quiet window, which is the
/// real wait a modder has and the one thing here that cannot be made shorter without settling a burst the
/// editor had not finished writing. The frames are the scene's own and cost microseconds each.
/// </remarks>
[TestFixture]
[NonParallelizable]
public sealed class ModDevModeLoadTests
{
    // Few warm-up frames, because the owner games on this PC while agents work and every frame here waits for
    // the GPU; the thousand frames of the measured row are the benchmark's.
    private const int WarmUpFrames = 2;

    // The window is the scene's own, as the development tools' fixtures run theirs: the screen's panel is as
    // wide as a game's window, so a narrower one would lay it out differently from the measured row. What
    // keeps this fixture in the fast tier is the frames and the one pass, not the pixels.
    private const int AreaWidth = ModDevModeLoad.SceneWidth;
    private const int AreaHeight = ModDevModeLoad.SceneHeight;

    // Far longer than three saves take to reach the screen, and only ever reached when one never does: a
    // passing pass waits out three quiet windows, three reads and a handful of frames.
    private static readonly TimeSpan GiveUpAfter = TimeSpan.FromSeconds(30);

    private ModDevModeLoad _load = null!;
    private JsonElement _lastFrame;

    [OneTimeSetUp]
    public void RunThePass()
    {
        _load = ModDevModeLoad.AtSize(
            modeIsOn: true, ModDevModeFolders.ForTheModeOn, AreaWidth, AreaHeight, WarmUpFrames);
        if (!SpinWait.SpinUntil(AFrame, GiveUpAfter))
        {
            throw new TimeoutException(
                $"The saves never all reached the screen: {_load.Produced}");
        }

        using var read = JsonDocument.Parse(_load.LastFrameJson);
        _lastFrame = read.RootElement.Clone();
    }

    [OneTimeTearDown]
    public void ReleaseTheScene() => _load?.Dispose();

    /// <summary>
    /// The whole way an edit travels: the layout file, the theme file and the text file each saved while the
    /// screen runs, and each on the screen afterwards. A scene that watched the wrong folder, read the pack
    /// into other libraries than the ones a frame draws from, or left the tree built again off view would
    /// draw what the pass started with here.
    /// </summary>
    [Test]
    public void Pass_WhenTheEditorSavesTheLayoutTheThemeAndTheTextFile_DrawsAllThreeOnScreen() =>
        Assert.Multiple(() =>
        {
            Assert.That(_load.EditsOnScreen, Is.EqualTo(ModDevModeLoad.Edits), "saves drawn");
            Assert.That(_load.LabelOnScreen, Is.EqualTo(ModDevModeLoad.TheLabelTheEditSaves), "the layout");
            Assert.That(_load.ColourOnScreen, Is.EqualTo(ModDevModeLoad.TheColourTheEditSaves), "the theme");
            Assert.That(_load.WordingOnScreen, Is.EqualTo(ModDevModeLoad.TheWordingTheEditSaves), "the text");
        });

    /// <summary>
    /// Each save is timed from its own write to the frame that first drew it, and each is inside the second
    /// the goal allows. A scene that timed them from the start of the pass, or that folded the three saves
    /// into one read, would report a time for a save it had not watched.
    /// </summary>
    [Test]
    public void OnScreenAfter_ForEachSaveOfThePass_IsTimedFromThatWriteAndInsideItsSecond()
    {
        var timings = Enumerable.Range(0, ModDevModeLoad.Edits).Select(_load.OnScreenAfter).ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(timings, Has.All.GreaterThan(TimeSpan.Zero), "every save was timed");
            Assert.That(
                timings,
                Has.All.LessThanOrEqualTo(ModDevModeLoad.OnScreenWithin),
                $"every save reached the screen inside its second: {_load.Produced}");
            Assert.That(_load.EveryEditHeldItsSecond, Is.True);
        });
    }

    /// <summary>
    /// The mode really is composed: its own switch reads on, one watcher is watching the pack the screen was
    /// read from, every save reached the reload, and every one of them built the screen again. The counts
    /// are what says the pass measured mod-development mode and not a screen redrawn by something else.
    /// </summary>
    [Test]
    public void Pass_WithTheModeOn_WatchesThePackItReadAndBuildsTheScreenAgainForEverySave() =>
        Assert.Multiple(() =>
        {
            Assert.That(_load.ModeIsOn, Is.True, "the engine's own switch");
            Assert.That(_load.WatchesStarted, Is.EqualTo(1), "watchers over the pack folder");
            Assert.That(_load.SavesSeen, Is.GreaterThanOrEqualTo(ModDevModeLoad.Edits), "saves reported");
            Assert.That(_load.Reloads, Is.GreaterThanOrEqualTo(ModDevModeLoad.Edits), "reads put in use");
            Assert.That(
                _load.ScreensBuiltAgain,
                Is.GreaterThanOrEqualTo(ModDevModeLoad.Edits),
                "screens built again and put on view");
        });

    /// <summary>
    /// No read of the pack was refused and nothing else the row promises is broken, so the times the row
    /// reports are times of the scene the row says it is.
    /// </summary>
    [Test]
    public void Faults_AfterAPassWithTheModeOn_AreEmpty() =>
        Assert.That(_load.Faults(), Is.Empty);

    /// <summary>
    /// The screen is the pack's own, whole: a reload builds every widget of it again, so a pass whose layout
    /// read short would draw fewer of them.
    /// </summary>
    [Test]
    public void Widgets_AfterEverySaveIsOnScreen_AreThePackItsLayoutFileDeclares() =>
        Assert.That(_load.Widgets, Is.EqualTo(ModDevModePack.WidgetsOnTheTree));

    /// <summary>
    /// What the pass counted, as a report and an agent read it (.claude/rules/visibility.md): the mode, the
    /// watcher, the saves and each save's own microseconds to the screen.
    /// </summary>
    [Test]
    public void Counts_AfterAPassWithTheModeOn_SayWhatTheSceneWas()
    {
        var counts = _load.Counts();

        Assert.Multiple(() =>
        {
            Assert.That(counts["modeIsOn"], Is.EqualTo(1));
            Assert.That(counts["watchesStarted"], Is.EqualTo(1));
            Assert.That(counts["editsSaved"], Is.EqualTo(ModDevModeLoad.Edits));
            Assert.That(counts["editsOnScreen"], Is.EqualTo(ModDevModeLoad.Edits));
            Assert.That(counts["readsRefused"], Is.Zero);
            Assert.That(counts["widgets"], Is.EqualTo(ModDevModePack.WidgetsOnTheTree));
            Assert.That(
                counts["onScreenWithinMicroseconds"],
                Is.EqualTo((long)ModDevModeLoad.OnScreenWithin.TotalMicroseconds));
            for (var edit = 0; edit < ModDevModeLoad.Edits; edit++)
            {
                Assert.That(
                    counts[$"onScreenAfterMicroseconds.{ModDevModeLoad.WhatWasSaved(edit)}"],
                    Is.GreaterThan(0),
                    ModDevModeLoad.WhatWasSaved(edit));
            }
        });
    }

    /// <summary>
    /// The last frame reads as JSON with no window open, so an agent can see what the screen was showing
    /// (.claude/rules/visibility.md).
    /// </summary>
    [Test]
    public void LastFrameJson_AfterEverySaveIsOnScreen_SaysWhatTheScreenShows() =>
        Assert.Multiple(() =>
        {
            Assert.That(_lastFrame.GetProperty("modeIsOn").GetBoolean(), Is.True);
            Assert.That(
                _lastFrame.GetProperty("label").GetString(), Is.EqualTo(ModDevModeLoad.TheLabelTheEditSaves));
            Assert.That(
                _lastFrame.GetProperty("wording").GetString(),
                Is.EqualTo(ModDevModeLoad.TheWordingTheEditSaves));
            Assert.That(_lastFrame.GetProperty("lastFault").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(
                _lastFrame.GetProperty("onScreenAfterMilliseconds")
                    .GetProperty(ModDevModeLoad.WhatWasSaved(0))
                    .GetDouble(),
                Is.GreaterThan(0));
        });

    private bool AFrame()
    {
        _load.BeforeTick();
        _load.RunTick();
        return !_load.EditsAreLeft;
    }
}
