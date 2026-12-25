// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Platform.WindowAndInput.Tests;

// SDL's state is process-wide and one App may exist at a time, so this fixture never runs beside another.
// Every window here is hidden: the owner games on this PC, and a build server has no display at all.
[NonParallelizable]
public class WindowModeTests
{
    private const string Title = "Economicon window mode test";
    private const int Width = 320;
    private const int Height = 180;

    private App _app;
    private MemoryStream _output;
    private JsonLinesLog _log;
    private JsonLinesLogger _logger;
    private LogLines _lines;

    [OneTimeSetUp]
    public void CreateTheAppAndTheLog()
    {
        _app = new App(createGpuDevice: false);
        _output = new MemoryStream();
        _log = new JsonLinesLog(_output, world: 1, LogLevel.Information);
        _logger = _log.CreateLogger("economicon.platform.window");
        _lines = new LogLines(_log, _output);
    }

    [OneTimeTearDown]
    public void DisposeTheLogAndTheApp()
    {
        _log.Dispose();
        _output.Dispose();
        _app.Dispose();
    }

    [SetUp]
    public void ForgetTheLinesOtherTestsWrote() => _lines.Forget();

    private Display OnlyDisplay => _app.ListDisplays()[0];

    [Test]
    public void ListDisplays_OnWhateverSystemThisIs_GivesAtLeastOneWithASizeAndAnIdentity()
    {
        var displays = _app.ListDisplays();

        TestContext.Out.WriteLine(string.Join(", ", displays.Select(d => $"{d.Id} {d.Bounds.Width}x{d.Bounds.Height}")));

        Assert.Multiple(() =>
        {
            Assert.That(displays, Is.Not.Empty);
            Assert.That(displays[0].Id, Is.Not.Empty);
            Assert.That(displays[0].Name, Is.Not.Empty);
            Assert.That(displays[0].Bounds.Width, Is.GreaterThan(0));
            Assert.That(displays[0].Bounds.Height, Is.GreaterThan(0));
        });
    }

    [Test]
    public void Mode_OfAWindowAskedForNoModeOfItsOwn_IsWindowed()
    {
        using var window = new Window(_app, Title, Width, Height);

        Assert.That(window.Mode, Is.EqualTo(WindowMode.Windowed));
    }

    [TestCase(WindowMode.Windowed)]
    [TestCase(WindowMode.BorderlessFullscreen)]
    [TestCase(WindowMode.Maximized)]
    public void Create_AskedForAMode_OpensInThatModeAndReportsIt(WindowMode mode)
    {
        using var window = new Window(_app, Title, Width, Height, mode);

        Assert.That(window.Mode, Is.EqualTo(mode));
    }

    [Test]
    public void ChangeTo_EachOfTheThreeModesWhileItRuns_ReportsEachOfThem()
    {
        using var window = new Window(_app, Title, Width, Height);

        var reported = new List<WindowMode>();
        foreach (var mode in (WindowMode[])[WindowMode.BorderlessFullscreen, WindowMode.Maximized, WindowMode.Windowed])
        {
            window.ChangeTo(mode);
            reported.Add(window.Mode);
        }

        Assert.That(
            reported,
            Is.EqualTo(new[] { WindowMode.BorderlessFullscreen, WindowMode.Maximized, WindowMode.Windowed }));
    }

    // The window is resized while it is fullscreen, which is what a system that really fills the screen with
    // it does: coming back to windowed has to undo that, not leave the window the size the screen was.
    [TestCase(WindowMode.BorderlessFullscreen)]
    [TestCase(WindowMode.Maximized)]
    public void ChangeTo_BackToWindowed_PutsItBackAtTheSizeAndPlaceItHadBefore(WindowMode filling)
    {
        var opened = new WindowPlace(OnlyDisplay.Bounds.Left + 40, OnlyDisplay.Bounds.Top + 30, Width, Height);
        using var window = new Window(_app, Title, Width, Height, place: opened);

        window.ChangeTo(filling);
        window.Resize(OnlyDisplay.Bounds.Width, OnlyDisplay.Bounds.Height);
        window.ChangeTo(WindowMode.Windowed);

        Assert.That(window.Place, Is.EqualTo(opened));
    }

    [Test]
    public void Create_WithAPlaceOnADisplayTheSystemLists_OpensThere()
    {
        var corner = new WindowPlace(OnlyDisplay.Bounds.Left, OnlyDisplay.Bounds.Top, Width, Height);

        using var window = new Window(_app, Title, Width, Height, place: corner);

        Assert.That(window.Place, Is.EqualTo(corner));
    }

    // A place saved on a machine that had another monitor, far past the right-hand edge of every display
    // this one has.
    [Test]
    public void Create_WithAPlaceOnNoDisplayTheSystemLists_OpensOnTheFirstDisplayAndSaysSo()
    {
        var bounds = OnlyDisplay.Bounds;
        var gone = new WindowPlace(bounds.Left + bounds.Width + 4000, bounds.Top, Width, Height);

        using var window = new Window(_app, Title, Width, Height, place: gone, log: _logger);

        Assert.Multiple(() =>
        {
            Assert.That(window.Place, Is.EqualTo(gone.MovedOnto(_app.ListDisplays())));
            Assert.That(
                _lines.NewMessages(),
                Does.Contain(
                    $"Window \"{Title}\" was last at {gone.Left},{gone.Top} {gone.Width} by {gone.Height}, which no "
                    + $"display covers now, so it opens at {window.Place.Left},{window.Place.Top} {window.Place.Width} "
                    + $"by {window.Place.Height} on display \"{OnlyDisplay.Name}\""));
        });
    }

    // Every build server, and the driver these tests run through, has no window manager to maximize with. A
    // mode that was asked for and did not happen must not pass in silence, so the log carries the refusal
    // and the reason the system gave.
    [Test]
    public void ChangeTo_MaximizedWhereTheSystemWillNotMaximize_SaysSoInTheLog()
    {
        using var window = new Window(_app, Title, Width, Height, log: _logger);
        _lines.Forget();

        window.ChangeTo(WindowMode.Maximized);

        // The reason after the colon is SDL's own wording, which is not this engine's to pin down.
        Assert.That(_lines.NewMessages(), Has.Some.StartWith("The system would not maximize the window: "));
    }

    [Test]
    public void ChangeTo_MaximizedWhereTheSystemWillNotMaximize_SaysSoAtWarningLevel()
    {
        using var window = new Window(_app, Title, Width, Height, log: _logger);
        _lines.Forget();

        window.ChangeTo(WindowMode.Maximized);

        Assert.That(_lines.NewLevels(), Does.Contain("warn"));
    }

    [Test]
    public void MoveTo_ADisplayTheSystemNeverListed_ThrowsArgument()
    {
        using var window = new Window(_app, Title, Width, Height);

        Assert.That(() => window.MoveTo(default), Throws.InstanceOf<ArgumentException>());
    }

    [Test]
    public void Display_OfAWindow_IsOneTheSystemLists()
    {
        using var window = new Window(_app, Title, Width, Height);

        Assert.That(_app.ListDisplays(), Does.Contain(window.Display));
    }

    [Test]
    public void MoveTo_ADisplayTheSystemLists_PutsItInTheMiddleOfThatDisplay()
    {
        var bounds = OnlyDisplay.Bounds;
        using var window = new Window(_app, Title, Width, Height, place: new WindowPlace(bounds.Left, bounds.Top, Width, Height));

        window.MoveTo(OnlyDisplay);

        Assert.That(
            window.Place,
            Is.EqualTo(new WindowPlace(
                bounds.Left + ((bounds.Width - Width) / 2),
                bounds.Top + ((bounds.Height - Height) / 2),
                Width,
                Height)));
    }
}
