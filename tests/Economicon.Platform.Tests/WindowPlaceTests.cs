// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Platform.Tests;

/// <summary>
/// Where a window opens, worked out over a display list of the test's own: no SDL, no window, so the cases a
/// real machine cannot be made to show - a display that went away, a place off every screen - are all here.
/// </summary>
public class WindowPlaceTests
{
    private static readonly Display Laptop = new("Laptop screen", new WindowPlace(0, 0, 1920, 1080));
    private static readonly Display SideMonitor = new("Side monitor", new WindowPlace(1920, 0, 2560, 1440));

    private static readonly Display[] BothDisplays = [Laptop, SideMonitor];

    [Test]
    public void IsOn_APlaceOnADisplayThatIsListed_IsTrue()
    {
        var place = new WindowPlace(2000, 100, 1280, 720);

        Assert.That(place.IsOn(BothDisplays), Is.True);
    }

    // Far past the right-hand edge of both displays: a saved place from a machine with a third monitor.
    [Test]
    public void IsOn_APlaceOffEveryDisplay_IsFalse()
    {
        var place = new WindowPlace(5000, 100, 1280, 720);

        Assert.That(place.IsOn(BothDisplays), Is.False);
    }

    // A window whose corner is above the top of every display cannot be dragged back by its bar.
    [Test]
    public void IsOn_APlaceAboveEveryDisplay_IsFalse()
    {
        var place = new WindowPlace(100, -2000, 1280, 720);

        Assert.That(place.IsOn(BothDisplays), Is.False);
    }

    [Test]
    public void MovedOnto_APlaceOnADisplayThatIsListed_IsThatSamePlace()
    {
        var place = new WindowPlace(2000, 100, 1280, 720);

        Assert.That(place.MovedOnto(BothDisplays), Is.EqualTo(place));
    }

    // The window was on the side monitor; this run lists only the laptop. It has to come back to the laptop,
    // keeping its size, which fits there.
    [Test]
    public void MovedOnto_APlaceOnADisplayNoLongerListed_IsCentredOnTheFirstThatRemains()
    {
        var onTheSideMonitor = new WindowPlace(2000, 100, 1280, 720);

        var moved = onTheSideMonitor.MovedOnto([Laptop]);

        Assert.That(moved, Is.EqualTo(new WindowPlace((1920 - 1280) / 2, (1080 - 720) / 2, 1280, 720)));
    }

    // The window filled a 2560 by 1440 monitor that is gone: a window that size on the laptop would hang off
    // it, so the size comes down to what the laptop holds.
    [Test]
    public void MovedOnto_APlaceBiggerThanTheDisplayThatRemains_IsCutToFitIt()
    {
        var fillingTheSideMonitor = new WindowPlace(1920, 0, 2560, 1440);

        var moved = fillingTheSideMonitor.MovedOnto([Laptop]);

        Assert.That(moved, Is.EqualTo(new WindowPlace(0, 0, 1920, 1080)));
    }

    [Test]
    public void MovedOnto_NoDisplayAtAll_ThrowsArgument()
    {
        var place = new WindowPlace(0, 0, 1280, 720);

        Assert.That(() => place.MovedOnto([]), Throws.InstanceOf<ArgumentException>());
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Create_WithNoWidth_ThrowsArgumentOutOfRange(int width)
    {
        Assert.That(() => new WindowPlace(0, 0, width, 720), Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void Id_OfTwoDisplaysOfTheSameName_TellsThemApartByWhereTheyAre()
    {
        var left = new Display("Generic monitor", new WindowPlace(0, 0, 1920, 1080));
        var right = new Display("Generic monitor", new WindowPlace(1920, 0, 1920, 1080));

        Assert.Multiple(() =>
        {
            Assert.That(left.Id, Is.Not.EqualTo(right.Id));
            Assert.That(left.Id, Is.EqualTo(new Display("Generic monitor", new WindowPlace(0, 0, 3840, 2160)).Id),
                "a display keeps its identity when its resolution changes");
        });
    }
}
