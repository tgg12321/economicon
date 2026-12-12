// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Platform.WindowAndInput.Tests;

/// <summary>
/// What a host sees once it makes its log at the lowest level: a line for every key and mouse event of every
/// frame. At any higher level those lines are not written at all (<see cref="InputLogTests"/>).
/// </summary>
// SDL's state is process-wide and one App may exist at a time, so this fixture never runs beside another.
[NonParallelizable]
public class VerboseInputLogTests
{
    private const string Title = "Economicon verbose input log test";
    private const int Width = 320;
    private const int Height = 180;

    private App _app;
    private MemoryStream _output;
    private JsonLinesLog _log;
    private Window _window;
    private EventPump _pump;
    private InjectedInput _injected;

    private LogLines _lines;

    [OneTimeSetUp]
    public void CreateTheAppTheVerboseLogAHiddenWindowAndThePump()
    {
        _app = new App(createGpuDevice: false);
        _output = new MemoryStream();
        _log = new JsonLinesLog(_output, world: 1, LogLevel.Trace);
        var logger = _log.CreateLogger("economicon.platform.input");
        _window = new Window(_app, Title, Width, Height);
        _pump = new EventPump(_app, logger);
        _injected = new InjectedInput(_window);
        _lines = new LogLines(_log, _output);
    }

    [OneTimeTearDown]
    public void DisposeTheLogTheWindowAndTheApp()
    {
        _log.Dispose();
        _output.Dispose();
        _window.Dispose();
        _app.Dispose();
    }

    [SetUp]
    public void DrainWhateverIsWaitingAndTheLinesItWrote()
    {
        _pump.NextFrame();
        _pump.NextFrame();
        _lines.Forget();
    }

    [Test]
    public void PressKey_WithTheLogAtItsLowestLevel_IsInTheLogWithTheKeyAndTheFrameNumber()
    {
        _injected.PressKey(Key.LeftShift);

        _pump.NextFrame();

        Assert.That(_lines.NewMessages(), Does.Contain($"Key LeftShift went down, in frame {_pump.Input.Frame}"));
    }

    [Test]
    public void ReleaseKey_WithTheLogAtItsLowestLevel_IsInTheLogWithTheKeyAndTheFrameNumber()
    {
        _injected.ReleaseKey(Key.W);

        _pump.NextFrame();

        Assert.That(_lines.NewMessages(), Does.Contain($"Key W came up, in frame {_pump.Input.Frame}"));
    }

    // The system's own repeat of a held key is no new press, and a log that read as one would send whoever
    // is looking for a missing press down the wrong path.
    [Test]
    public void RepeatKey_WithTheLogAtItsLowestLevel_IsSaidToBeARepeat()
    {
        _injected.RepeatKey(Key.W);

        _pump.NextFrame();

        Assert.That(_lines.NewMessages(), Does.Contain($"Key W repeated, in frame {_pump.Input.Frame}"));
    }

    [Test]
    public void MoveMouse_WithTheLogAtItsLowestLevel_IsInTheLogWithThePlaceAndTheFrameNumber()
    {
        _injected.MoveMouse(x: 48, y: 24, movementX: 4, movementY: 2);

        _pump.NextFrame();

        Assert.That(_lines.NewMessages(), Does.Contain($"Mouse moved to 48, 24, in frame {_pump.Input.Frame}"));
    }

    [Test]
    public void PressMouseButton_WithTheLogAtItsLowestLevel_IsInTheLogWithTheButtonThePlaceAndTheFrameNumber()
    {
        _injected.PressMouseButton(MouseButton.Right, x: 12, y: 8);

        _pump.NextFrame();

        Assert.That(_lines.NewMessages(), Does.Contain($"Mouse button Right went down at 12, 8, in frame {_pump.Input.Frame}"));
    }

    [Test]
    public void ReleaseMouseButton_WithTheLogAtItsLowestLevel_IsInTheLogWithTheButtonThePlaceAndTheFrameNumber()
    {
        _injected.ReleaseMouseButton(MouseButton.Left, x: 12, y: 8);

        _pump.NextFrame();

        Assert.That(_lines.NewMessages(), Does.Contain($"Mouse button Left came up at 12, 8, in frame {_pump.Input.Frame}"));
    }

    [Test]
    public void ScrollWheel_WithTheLogAtItsLowestLevel_IsInTheLogWithTheNotchesAndTheFrameNumber()
    {
        _injected.ScrollWheel(x: 0, y: 2);

        _pump.NextFrame();

        Assert.That(_lines.NewMessages(), Does.Contain($"Wheel turned 0, 2 notches, in frame {_pump.Input.Frame}"));
    }

    [Test]
    public void PressKey_WithTheLogAtItsLowestLevel_IsLoggedBelowDebug()
    {
        _injected.PressKey(Key.W);

        _pump.NextFrame();

        Assert.That(_lines.NewLevels(), Has.All.EqualTo("trace"));
    }
}
