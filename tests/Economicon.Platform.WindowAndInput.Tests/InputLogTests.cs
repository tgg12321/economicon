// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Platform.WindowAndInput.Tests;

// SDL's state is process-wide and one App may exist at a time, so this fixture never runs beside another.
[NonParallelizable]
public class InputLogTests
{
    private const string Title = "Economicon input log test";
    private const int Width = 320;
    private const int Height = 180;

    private const string PadName = "Economicon log test pad";

    // What a host that is not looking into every key press runs at, and the level below the one the key and
    // mouse lines carry.
    private const LogLevel Default = LogLevel.Information;

    private App _app;
    private MemoryStream _output;
    private JsonLinesLog _log;
    private Window _window;
    private EventPump _pump;
    private InjectedInput _injected;

    private LogLines _lines;

    [OneTimeSetUp]
    public void CreateTheAppTheLogAHiddenWindowAndThePump()
    {
        OnlyInjectedPads.ShutOutThePadsTheMachineItselfHas();
        _app = new App(createGpuDevice: false, readGamepads: true);
        _output = new MemoryStream();
        _log = new JsonLinesLog(_output, world: 1, Default);
        var logger = _log.CreateLogger("economicon.platform.input");
        _window = new Window(_app, Title, Width, Height, log: logger);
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

    // Every test starts from a frame with nothing waiting and from the lines written so far, so no event or
    // line another test left behind is read as this one's.
    [SetUp]
    public void DrainWhateverIsWaitingAndTheLinesItWrote()
    {
        _pump.NextFrame();
        _pump.NextFrame();
        _lines.Forget();
    }

    [Test]
    public void Window_WhenCreated_IsInTheLogWithItsSizeAndTheFrameNumber()
    {
        var frame = _pump.Input.Frame;

        using var second = new Window(_app, "Economicon second log window", 64, 32, log: _log.CreateLogger("economicon.platform.input"));

        Assert.That(
            _lines.NewMessages(),
            Is.EqualTo(new[] { $"Window \"Economicon second log window\" created, 64 by 32, in frame {frame}" }));
    }

    [Test]
    public void Resize_InTheFrameThatSawIt_IsInTheLogWithTheNewSizeAndTheFrameNumber()
    {
        _window.Resize(Width * 2, Height * 2);

        _pump.NextFrame();

        Assert.That(
            _lines.NewMessages(),
            Does.Contain($"Window resized to {Width * 2} by {Height * 2}, in frame {_pump.Input.Frame}"));
    }

    [Test]
    public void ChangeDisplayScale_InTheFrameThatSawIt_IsInTheLogWithTheScaleAndTheFrameNumber()
    {
        var percent = (long)MathF.Round(_window.DisplayScale * 100);

        _injected.ChangeDisplayScale();
        _pump.NextFrame();

        Assert.That(_lines.NewMessages(), Does.Contain($"Window display scale is now {percent}%, in frame {_pump.Input.Frame}"));
    }

    [Test]
    public void GainFocus_InTheFrameThatSawIt_IsInTheLogWithTheFrameNumber()
    {
        _injected.GainFocus();

        _pump.NextFrame();

        Assert.That(_lines.NewMessages(), Does.Contain($"Window gained the keyboard, in frame {_pump.Input.Frame}"));
    }

    [Test]
    public void LoseFocus_InTheFrameThatSawIt_IsInTheLogWithTheFrameNumber()
    {
        _injected.LoseFocus();

        _pump.NextFrame();

        Assert.That(_lines.NewMessages(), Does.Contain($"Window lost the keyboard, in frame {_pump.Input.Frame}"));
    }

    [Test]
    public void RequestClose_InTheFrameThatSawIt_IsInTheLogWithTheFrameNumber()
    {
        _injected.RequestClose();

        _pump.NextFrame();

        Assert.That(_lines.NewMessages(), Does.Contain($"Window was asked to close, in frame {_pump.Input.Frame}"));
    }

    [Test]
    public void PlugInAGamepad_InTheFrameThatSawIt_IsInTheLogWithItsNameAndTheFrameNumber()
    {
        var pad = new InjectedDevice(_app, PadName);
        try
        {
            _pump.NextFrame();

            Assert.That(
                _lines.NewMessages(),
                Does.Contain($"Gamepad {pad.Id.Number} \"{PadName}\" was plugged in, in frame {_pump.Input.Frame}"));
        }
        finally
        {
            pad.Unplug();
        }
    }

    [Test]
    public void UnplugAGamepad_InTheFrameThatSawIt_IsInTheLogWithTheFrameNumber()
    {
        var pad = new InjectedDevice(_app, PadName);
        _pump.NextFrame();
        _lines.Forget();

        pad.Unplug();
        _pump.NextFrame();

        Assert.That(_lines.NewMessages(), Does.Contain($"Gamepad {pad.Id.Number} was pulled out, in frame {_pump.Input.Frame}"));
    }

    // The level the window and device lines carry, which is what keeps them in a host's log while the key
    // and mouse lines stay out of it.
    [Test]
    public void RequestClose_InTheFrameThatSawIt_IsLoggedAtTheDefaultLevel()
    {
        _injected.RequestClose();

        _pump.NextFrame();

        Assert.That(_lines.NewLevels(), Has.All.EqualTo("info"));
    }

    [Test]
    public void PressKey_AtTheDefaultLevel_IsInNoLine()
    {
        _injected.PressKey(Key.W);
        _injected.ReleaseKey(Key.W);
        _injected.RepeatKey(Key.W);

        _pump.NextFrame();

        Assert.That(_lines.NewMessages(), Is.Empty);
    }

    [Test]
    public void MoveMouse_AtTheDefaultLevel_IsInNoLine()
    {
        _injected.MoveMouse(x: 8, y: 16, movementX: 2, movementY: 4);
        _injected.PressMouseButton(MouseButton.Left, x: 8, y: 16);
        _injected.ReleaseMouseButton(MouseButton.Left, x: 8, y: 16);
        _injected.ScrollWheel(x: 0, y: 1);

        _pump.NextFrame();

        Assert.That(_lines.NewMessages(), Is.Empty);
    }
}
