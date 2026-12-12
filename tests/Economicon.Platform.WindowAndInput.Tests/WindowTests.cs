// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;
using SDL;

namespace Economicon.Platform.WindowAndInput.Tests;

// SDL's state is process-wide and one App may exist at a time, so this fixture never runs beside another.
// Its windows are small and hidden: the owner games on this PC.
[NonParallelizable]
public class WindowTests
{
    private const string Title = "Economicon window test";
    private const int Width = 320;
    private const int Height = 180;

    private App _app;

    [OneTimeSetUp]
    public void CreateApp() => _app = new App(createGpuDevice: false);

    [OneTimeTearDown]
    public void DisposeApp() => _app.Dispose();

    // Off the main thread, where tests run, also on macOS: SDL's own video driver there exists on the main
    // thread only, so SDL falls back to the offscreen driver, which needs no display at all.
    [Test]
    public void Create_OnABuildServerWithNoDisplay_UsesSdlsOffscreenVideoDriver()
    {
        using var window = new Window(_app, Title, Width, Height);

        Assert.That(SDL3.SDL_GetCurrentVideoDriver(), Is.EqualTo("offscreen"));
    }

    [Test]
    public void Create_WithATitleAndASize_GivesAWindowOfThatSize()
    {
        using var window = new Window(_app, Title, Width, Height);

        Assert.Multiple(() =>
        {
            Assert.That(window.Width, Is.EqualTo(Width));
            Assert.That(window.Height, Is.EqualTo(Height));
        });
    }

    [Test]
    public void Create_WithoutBeingAskedForAVisibleWindow_GivesAHiddenOne()
    {
        using var window = new Window(_app, Title, Width, Height);

        Assert.That(window.Visible, Is.False);
    }

    // Twice the size in each direction, so a window that kept one of the two cannot pass.
    [Test]
    public void Resize_ToANewSize_GivesAWindowOfThatSize()
    {
        using var window = new Window(_app, Title, Width, Height);

        window.Resize(Width * 2, Height * 2);

        Assert.Multiple(() =>
        {
            Assert.That(window.Width, Is.EqualTo(Width * 2));
            Assert.That(window.Height, Is.EqualTo(Height * 2));
        });
    }

    // Within one pixel because the scale is a fraction and the size a whole number of pixels: on a display
    // scaled to 150%, 321 logical units are 481.5 pixels, which the system rounds.
    [Test]
    public void WidthAndHeightInPixels_OfAWindow_AreItsLogicalSizeTimesTheDisplayScale()
    {
        using var window = new Window(_app, Title, Width, Height);

        TestContext.Out.WriteLine(
            $"{window.Width}x{window.Height} logical, {window.WidthInPixels}x{window.HeightInPixels} pixels, "
            + $"display scale {window.DisplayScale}");

        Assert.Multiple(() =>
        {
            Assert.That(window.WidthInPixels, Is.EqualTo(window.Width * window.DisplayScale).Within(1));
            Assert.That(window.HeightInPixels, Is.EqualTo(window.Height * window.DisplayScale).Within(1));
        });
    }

    [Test]
    public void DisplayScale_OfAWindow_IsMoreThanZero()
    {
        using var window = new Window(_app, Title, Width, Height);

        Assert.That(window.DisplayScale, Is.GreaterThan(0));
    }

    [Test]
    public void Dispose_OfAWindow_FreesItAndLetsAnotherBeMade()
    {
        var first = new Window(_app, Title, Width, Height);

        first.Dispose();
        using var second = new Window(_app, Title, Width * 2, Height * 2);

        Assert.Multiple(() =>
        {
            Assert.That(() => first.Width, Throws.InstanceOf<ObjectDisposedException>(), "the first window was not freed");
            Assert.That(second.Width, Is.EqualTo(Width * 2));
        });
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Create_WithNoWidth_ThrowsArgumentOutOfRange(int width)
    {
        Assert.That(() => new Window(_app, Title, width, Height), Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Resize_ToNoHeight_ThrowsArgumentOutOfRange(int height)
    {
        using var window = new Window(_app, Title, Width, Height);

        Assert.That(() => window.Resize(Width, height), Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void Create_WithNoTitle_ThrowsArgument()
    {
        Assert.That(() => new Window(_app, string.Empty, Width, Height), Throws.InstanceOf<ArgumentException>());
    }
}
