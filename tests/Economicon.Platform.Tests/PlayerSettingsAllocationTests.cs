// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Platform.Tests;

/// <summary>
/// What reading a player setting costs the heap. The interface scale and the window mode are read on the
/// frame path, so a read has to be a dense index and never a lookup by text: a collection in the middle of a
/// frame is a hitch the player sees (work/window-settings/goal.md, *Performance*).
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class PlayerSettingsAllocationTests
{
    private const int WarmUpFrames = 20;
    private const int MeasuredFrames = 1000;

    [Test]
    public void Value_ReadingBothKindsOfSetting_AllocatesNothing()
    {
        var settings = new PlayerSettings();
        var scale = settings.DeclareWhole(new NamespacedId("engine:interface-scale"), 100, 200, 125);
        var mode = settings.DeclareChoice(
            new NamespacedId("engine:window-mode"),
            ImmutableArray.Create("windowed", "borderless", "maximized"),
            "borderless");
        var read = 0L;
        var chosen = "";

        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ =>
        {
            read = scale.Value;
            chosen = mode.Chosen;
        });

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(read, Is.EqualTo(125), "the measured frames read the setting");
            Assert.That(chosen, Is.EqualTo("borderless"));
        });
    }

    [Test]
    public void EngineSettings_ReadingTheModeTheDisplayAndTheScaleOnEveryFrame_AllocateNothing()
    {
        var engine = new EngineSettings(
            new PlayerSettings(),
            [new Display("A screen", new WindowPlace(0, 0, 1920, 1080))]);
        var mode = WindowMode.Maximized;
        var display = default(Display);
        var percent = 0;

        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ =>
        {
            mode = engine.Mode;
            display = engine.Display;
            percent = engine.InterfaceScalePercent;
        });

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(mode, Is.EqualTo(WindowMode.Windowed), "the measured frames read the settings");
            Assert.That(display.Name, Is.EqualTo("A screen"));
            Assert.That(percent, Is.EqualTo(EngineSettings.InterfaceScaleWhenUnchanged));
        });
    }
}
