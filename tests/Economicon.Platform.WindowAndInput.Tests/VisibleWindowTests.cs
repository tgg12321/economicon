// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using NUnit.Framework;
using SDL;

namespace Economicon.Platform.WindowAndInput.Tests;

// SDL's state is process-wide and one App may exist at a time, so this fixture never runs beside another.
[NonParallelizable]
public class VisibleWindowTests
{
    private const string Title = "Economicon visible window test";
    private const int Width = 640;
    private const int Height = 360;

    // Long enough for a person to see the window at each size, short enough that the run is a few seconds.
    private static readonly TimeSpan OnScreen = TimeSpan.FromSeconds(0.5);

    /// <summary>
    /// A window shown rather than hidden, resized while it is up and closed. A build server has no display,
    /// so there it goes through SDL's offscreen driver, which keeps the same window state and sends the same
    /// events but puts nothing anywhere. On a PC with a display, name the system's driver in SDL's own
    /// SDL_VIDEO_DRIVER environment variable and the very same test puts a window on screen: that is the run
    /// the owner makes, and what it read is in work/m4-platform-input/progress.md.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void AWindowShownOnScreen_OpensResizesAndClosesWithoutTakingTheKeyboard()
    {
        // Shown but not activated: the owner may be playing, and a window that took the keyboard would take
        // him out of his game.
        SDL3.SDL_SetHint(SDL3.SDL_HINT_WINDOW_ACTIVATE_WHEN_SHOWN, "0"u8);

        using var app = new App(createGpuDevice: false);
        var pump = new EventPump(app);

        // SDL hands a shown window the keyboard itself where the video driver has no window manager to ask
        // (SDL_video.c:3463, the offscreen driver's case, which is every build server). Where there is a real
        // display, a window that may not hold the focus is shown without taking it, which is what the owner's
        // PC has to show: he may be playing.
        var noWindowManager = string.Equals(SDL3.SDL_GetCurrentVideoDriver(), "offscreen", StringComparison.Ordinal);
        using var window = new Window(app, Title, Width, Height, visible: true, focusable: false);

        var frames = PumpFor(pump, OnScreen);
        var tookTheKeyboard = pump.Input.WindowFocused;
        TestContext.Out.WriteLine(
            $"video driver: {SDL3.SDL_GetCurrentVideoDriver()}, {frames} frames in {OnScreen.TotalSeconds} s, "
            + $"keyboard focus: {tookTheKeyboard}");
        TestContext.Out.WriteLine(
            $"{window.Width}x{window.Height} logical, {window.WidthInPixels}x{window.HeightInPixels} pixels, "
            + $"display scale {window.DisplayScale}");

        window.Resize(Width + Width / 2, Height + Height / 2);
        PumpFor(pump, OnScreen);
        TestContext.Out.WriteLine(
            $"resized: {window.Width}x{window.Height} logical, {window.WidthInPixels}x{window.HeightInPixels} pixels");

        Assert.Multiple(() =>
        {
            Assert.That(window.Visible, Is.True);
            Assert.That(window.Focusable, Is.False);
            Assert.That(window.Width, Is.EqualTo(Width + Width / 2));
            Assert.That(window.Height, Is.EqualTo(Height + Height / 2));
            Assert.That(window.WidthInPixels, Is.EqualTo(window.Width * window.DisplayScale).Within(1));
            Assert.That(window.HeightInPixels, Is.EqualTo(window.Height * window.DisplayScale).Within(1));
            Assert.That(
                tookTheKeyboard,
                Is.EqualTo(noWindowManager),
                "a window on a real display must not take the keyboard focus from another application");
        });
    }

    // A frame loop in miniature, uncapped as a game with no frame limit runs: the system keeps a window on
    // screen only while someone drains its events, and the window has to stay up long enough to be seen.
    private static long PumpFor(EventPump pump, TimeSpan time)
    {
        var started = Stopwatch.StartNew();
        var frames = 0L;
        while (started.Elapsed < time)
        {
            pump.NextFrame();
            frames++;
        }

        return frames;
    }
}
