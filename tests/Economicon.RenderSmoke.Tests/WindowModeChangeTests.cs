// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.RenderSmoke.Tests;

/// <summary>
/// What the host check makes of a timed change of window mode: right within a second or a fault that says
/// what was wrong (work/window-settings/goal.md, <c>Performance</c>).
/// </summary>
[TestFixture]
public sealed class WindowModeChangeTests
{
    private static readonly (int, int) Windowed = (640, 360);
    private static readonly (int, int) Fullscreen = (2560, 1440);

    [TestCase(0)]
    [TestCase(1_000)]
    public void Fault_OfAPictureRightWithinTheLimit_IsNone(int milliseconds) =>
        Assert.That(Changed(milliseconds, Fullscreen, Fullscreen, right: true).Fault, Is.Null);

    [Test]
    public void Fault_OfAChangePastTheLimit_SaysHowLongItTook() =>
        Assert.That(Changed(1_001, Fullscreen, Fullscreen, right: true).Fault, Does.Contain("1001.0 ms"));

    [Test]
    public void Fault_OfAWindowThatKeptItsSize_SaysSo() =>
        Assert.That(Changed(5, Windowed, Windowed, right: true).Fault, Does.Contain("still 640x360"));

    [Test]
    public void Fault_OfASizeThatWasNotTheLastOne_NamesBoth() =>
        Assert.That(
            Changed(5, (1280, 720), Fullscreen, right: true).Fault,
            Does.Contain("1280x720").And.Contain("2560x1440"));

    [Test]
    public void Fault_OfAPictureInTheWrongColour_SaysSo() =>
        Assert.That(Changed(5, Fullscreen, Fullscreen, right: false).Fault, Does.Contain("wrong"));

    private static WindowModeChange Changed(
        int milliseconds, (int, int) first, (int, int) settled, bool right) =>
        new("borderless-fullscreen", Windowed, first, settled, TimeSpan.FromMilliseconds(milliseconds), right);
}
