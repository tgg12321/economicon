// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// The <c>mod-dev-mode</c> scene with the mode off: the same screen out of the same pack, drawn by the same
/// frames, with nothing of the mode composed. What this row promises is what a game that ships without the
/// mode costs - no watcher, nothing read again and no byte a frame
/// (work/m5-mod-dev-mode/goal.md, <i>Off means absent</i>). The row with the mode on is
/// <see cref="ModDevModeLoadTests"/>; the two are fixtures of their own because only one <c>App</c> may exist
/// in a process at a time.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class ModDevModeOffLoadTests
{
    private const int WarmUpFrames = 2;
    private const int MeasuredFrames = 8;
    private const int AreaWidth = ModDevModeLoad.SceneWidth;
    private const int AreaHeight = ModDevModeLoad.SceneHeight;

    private ModDevModeLoad _load = null!;

    [OneTimeSetUp]
    public void StartTheScene() =>
        _load = ModDevModeLoad.AtSize(
            modeIsOn: false, ModDevModeFolders.ForTheModeOff, AreaWidth, AreaHeight, WarmUpFrames);

    [OneTimeTearDown]
    public void ReleaseTheScene() => _load?.Dispose();

    /// <summary>
    /// Nothing of the mode is there: no folder is watched, no save is reported, the scene writes none of its
    /// own and nothing is read again. A scene that composed the watcher whatever the switch said would hold a
    /// handle on the pack folder in a game that never asked for the mode.
    /// </summary>
    [Test]
    public void Pass_WithTheModeOff_StartsNoWatcherAndReadsNothingAgain()
    {
        RunAFrame();

        Assert.Multiple(() =>
        {
            Assert.That(_load.ModeIsOn, Is.False, "the engine's own switch");
            Assert.That(_load.WatchesStarted, Is.Zero, "watchers over the pack folder");
            Assert.That(_load.SavesSeen, Is.Zero, "saves reported");
            Assert.That(_load.EditsSaved, Is.Zero, "saves this row wrote");
            Assert.That(_load.Reloads, Is.Zero, "reads put in use");
            Assert.That(_load.ScreensBuiltAgain, Is.Zero, "screens built again");
            Assert.That(_load.EditsAreLeft, Is.False, "the row waits for no save");
        });
    }

    /// <summary>
    /// The whole run: a frame that lays the screen out, fills its readouts and draws it touches the heap not
    /// at all, on the frame thread and on every thread it hands work to. This is the row's own promise, and
    /// a frame that allocated with the mode off would hitch a game that never asked for the mode.
    /// </summary>
    [Test]
    public void RunTick_FrameAfterFrameWithTheModeOff_AllocatesNothing()
    {
        var allocated = Allocation.MeasureEveryThread(
            WarmUpFrames, MeasuredFrames, AFrameNumbered, () => _load.BytesTheOtherThreadsAllocated);

        Assert.Multiple(() =>
        {
            Assert.That(allocated.OnTheCallingThread, Is.Zero, "the frame thread");
            Assert.That(allocated.OnOtherThreads, Is.Zero, "the glyph and upload threads");
            Assert.That(_load.BytesOfTheOtherFrames, Is.Zero, "the scene's own count of the same frames");
        });
    }

    /// <summary>
    /// The screen the frames draw is the one the pack's files were read with, unchanged: nothing of the mode
    /// touches it.
    /// </summary>
    [Test]
    public void Pass_WithTheModeOff_DrawsTheScreenThePackWasReadWith()
    {
        RunAFrame();

        Assert.Multiple(() =>
        {
            Assert.That(_load.LabelOnScreen, Is.EqualTo(ModDevModeLoad.TheLabelItWasReadWith), "the layout");
            Assert.That(_load.ColourOnScreen, Is.EqualTo(ModDevModeLoad.TheColourItWasReadWith), "the theme");
            Assert.That(_load.WordingOnScreen, Is.EqualTo(ModDevModeLoad.TheWordingItWasReadWith), "the text");
            Assert.That(_load.Widgets, Is.EqualTo(ModDevModePack.WidgetsOnTheTree));
        });
    }

    /// <summary>Nothing the row promises is broken, so its bytes are the bytes of the scene it says it is.</summary>
    [Test]
    public void Faults_AfterAPassWithTheModeOff_AreEmpty()
    {
        RunAFrame();

        Assert.That(_load.Faults(), Is.Empty);
    }

    private void AFrameNumbered(int number)
    {
        _ = number;
        RunAFrame();
    }

    private void RunAFrame()
    {
        _load.BeforeTick();
        _load.RunTick();
    }
}
