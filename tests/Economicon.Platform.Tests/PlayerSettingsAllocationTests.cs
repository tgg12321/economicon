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
}
