// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using Economicon.Core;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Platform.WindowAndInput.Tests;

// SDL's state is process-wide and one App may exist at a time, so this fixture never runs beside another.
[NonParallelizable]
public class GamepadInputTests
{
    private const string Title = "Economicon gamepad test";
    private const int Width = 320;
    private const int Height = 180;
    private const string PadName = "Economicon test pad";
    private const string WheelName = "Economicon test wheel";
    private readonly List<InjectedDevice> _pluggedIn = [];
    private App _app;
    private Window _window;
    private MemoryStream _logged;
    private JsonLinesLog _log;
    private EventPump _pump;
    // SDL reads the pads the machine itself has, and the owner games on this PC while agents work, so a real
    // controller may be plugged in while these run. The first frame below takes in whatever the machine
    // reports and this holds how many of those there were; every count below is the pads the test injected
    // on top of them, so the fixture reads the same on a PC with a pad and on a build server with none.
    private int _padsTheMachineReports;
    [OneTimeSetUp]
    public void CreateTheAppAHiddenWindowAndThePump()
    {
        _app = VirtualGamepadApp.Create();
        _window = new Window(_app, Title, Width, Height);
        _logged = new MemoryStream();
        _log = new JsonLinesLog(_logged, world: 1, LogLevel.Information);
        _pump = new EventPump(_app, _log.CreateLogger("economicon.platform.input"));
        _pump.NextFrame();
        _padsTheMachineReports = _pump.Input.GamepadCount;
    }
    [OneTimeTearDown]
    public void DisposeTheWindowTheLogAndTheApp()
    {
        _window.Dispose();
        _log.Dispose();
        _logged.Dispose();
        _app.Dispose();
    }
    // Every test leaves the next one a state with no device plugged in and nothing waiting.
    [TearDown]
    public void UnplugEveryDeviceTheTestPluggedIn()
    {
        foreach (var device in _pluggedIn)
        {
            device.Unplug();
        }
        _pluggedIn.Clear();
        _pump.NextFrame();
        _pump.NextFrame();
    }
    [Test]
    public void AddGamepad_InTheFirstFrameAfterIt_IsConnectedUnderItsIdWithItsName()
    {
        var pad = AddGamepad(PadName);
        _pump.NextFrame();
        var arrived = _pump.Input.FindGamepad(pad.Id);
        Assert.That(arrived, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(arrived.Id, Is.EqualTo(pad.Id));
            Assert.That(arrived.Name, Is.EqualTo(PadName));
            Assert.That(arrived.Connected, Is.True);
            Assert.That(arrived.WasAdded, Is.True);
            Assert.That(_pump.Input.GamepadCount, Is.EqualTo(_padsTheMachineReports + 1));
            Assert.That(PadsTheTestPluggedIn(), Is.EqualTo(1));
        });
    }
    [Test]
    public void AddGamepad_UntilThePumpRuns_IsInNoInputState()
    {
        var pad = AddGamepad(PadName);
        Assert.Multiple(() =>
        {
            Assert.That(_pump.Input.GamepadCount, Is.EqualTo(_padsTheMachineReports));
            Assert.That(PadsTheTestPluggedIn(), Is.Zero);
            Assert.That(_pump.Input.FindGamepad(pad.Id), Is.Null);
        });
    }
    // A pad pulled out while a game runs: whoever reads the state must see it go once, with nothing of it
    // left held, or a character would run on because a stick was last reported pushed over.
    [Test]
    public void Unplug_InTheFirstFrameAfterIt_ReadsDisconnectedWithItsButtonsReleasedAndItsAxesAtZero()
    {
        var pad = AddGamepad(PadName);
        _pump.NextFrame();
        pad.PressButton(GamepadButton.South);
        pad.MoveAxis(GamepadAxis.LeftX, 1f);
        _pump.NextFrame();
        Unplug(pad);
        _pump.NextFrame();
        var gone = _pump.Input.FindGamepad(pad.Id);
        Assert.That(gone, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(gone.Connected, Is.False);
            Assert.That(gone.IsButtonHeld(GamepadButton.South), Is.False);
            Assert.That(gone.WasButtonReleased(GamepadButton.South), Is.True);
            Assert.That(gone.Axis(GamepadAxis.LeftX), Is.Zero);
        });
    }
    [Test]
    public void Unplug_InTheFrameAfterThatOne_IsGoneFromTheState()
    {
        var pad = AddGamepad(PadName);
        _pump.NextFrame();
        Unplug(pad);
        _pump.NextFrame();
        _pump.NextFrame();
        Assert.Multiple(() =>
        {
            Assert.That(_pump.Input.FindGamepad(pad.Id), Is.Null);
            Assert.That(_pump.Input.GamepadCount, Is.EqualTo(_padsTheMachineReports));
            Assert.That(PadsTheTestPluggedIn(), Is.Zero);
        });
    }
    // The same pad plugged back in is a new pad to the engine, because the system never gives one device's
    // id to another: a host that kept the old id finds nothing under it rather than the wrong pad.
    [Test]
    public void AddGamepad_AfterTheSameDeviceWasUnplugged_ArrivesAgainUnderANewId()
    {
        var first = AddGamepad(PadName);
        _pump.NextFrame();
        Unplug(first);
        _pump.NextFrame();
        _pump.NextFrame();
        var again = AddGamepad(PadName);
        _pump.NextFrame();
        var arrived = _pump.Input.FindGamepad(again.Id);
        Assert.That(arrived, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(again.Id, Is.Not.EqualTo(first.Id));
            Assert.That(arrived.WasAdded, Is.True);
            Assert.That(_pump.Input.FindGamepad(first.Id), Is.Null);
        });
    }
    [Test]
    public void PressButton_WithTwoPadsPluggedIn_HoldsItOnThatPadAlone()
    {
        var one = AddGamepad("First test pad");
        var two = AddGamepad("Second test pad");
        _pump.NextFrame();
        one.PressButton(GamepadButton.South);
        _pump.NextFrame();
        Assert.Multiple(() =>
        {
            Assert.That(_pump.Input.GamepadCount, Is.EqualTo(_padsTheMachineReports + 2));
            Assert.That(PadsTheTestPluggedIn(), Is.EqualTo(2));
            Assert.That(_pump.Input.FindGamepad(one.Id)!.IsButtonHeld(GamepadButton.South), Is.True);
            Assert.That(_pump.Input.FindGamepad(two.Id)!.IsButtonHeld(GamepadButton.South), Is.False);
            Assert.That(_pump.Input.FindGamepad(two.Id)!.Name, Is.EqualTo("Second test pad"));
        });
    }
    [Test]
    public void PressButton_UntilThePumpRuns_IsInNoInputState()
    {
        var pad = AddGamepad(PadName);
        _pump.NextFrame();
        pad.PressButton(GamepadButton.South);
        Assert.Multiple(() =>
        {
            Assert.That(_pump.Input.FindGamepad(pad.Id)!.WasButtonPressed(GamepadButton.South), Is.False);
            Assert.That(_pump.Input.FindGamepad(pad.Id)!.IsButtonHeld(GamepadButton.South), Is.False);
        });
    }
    [Test]
    public void PressButton_InTheFirstFrameAfterIt_IsPressedAndHeld()
    {
        var pad = AddGamepad(PadName);
        _pump.NextFrame();
        pad.PressButton(GamepadButton.South);
        _pump.NextFrame();
        var pushed = _pump.Input.FindGamepad(pad.Id)!;
        Assert.Multiple(() =>
        {
            Assert.That(pushed.WasButtonPressed(GamepadButton.South), Is.True);
            Assert.That(pushed.IsButtonHeld(GamepadButton.South), Is.True);
            Assert.That(pushed.WasButtonReleased(GamepadButton.South), Is.False);
            Assert.That(pushed.IsButtonHeld(GamepadButton.North), Is.False);
            Assert.That(pushed.IsButtonHeld(GamepadButton.Unknown), Is.False);
        });
    }
    [Test]
    public void IsButtonHeld_InTheFrameAfterThePress_StaysHeldAndIsNoLongerPressed()
    {
        var pad = AddGamepad(PadName);
        _pump.NextFrame();
        pad.PressButton(GamepadButton.South);
        _pump.NextFrame();
        _pump.NextFrame();

        var pushed = _pump.Input.FindGamepad(pad.Id)!;
        Assert.Multiple(() =>
        {
            Assert.That(pushed.IsButtonHeld(GamepadButton.South), Is.True);
            Assert.That(pushed.WasButtonPressed(GamepadButton.South), Is.False);
        });
    }

    [Test]
    public void ReleaseButton_InTheFirstFrameAfterIt_IsReleasedAndNoLongerHeld()
    {
        var pad = AddGamepad(PadName);
        _pump.NextFrame();
        pad.PressButton(GamepadButton.South);
        _pump.NextFrame();

        pad.ReleaseButton(GamepadButton.South);
        _pump.NextFrame();

        var pushed = _pump.Input.FindGamepad(pad.Id)!;
        Assert.Multiple(() =>
        {
            Assert.That(pushed.WasButtonReleased(GamepadButton.South), Is.True);
            Assert.That(pushed.IsButtonHeld(GamepadButton.South), Is.False);
        });
    }

    // Each button the engine names has to reach its own place in the state: a mapping off by one would read
    // every binding as the button beside it.
    [TestCase(GamepadButton.South)]
    [TestCase(GamepadButton.North)]
    [TestCase(GamepadButton.Guide)]
    [TestCase(GamepadButton.LeftShoulder)]
    [TestCase(GamepadButton.DpadRight)]
    public void PressButton_ForAnyButtonTheEngineNames_HoldsThatButtonAloneAndNoOther(GamepadButton button)
    {
        var pad = AddGamepad(PadName);
        _pump.NextFrame();

        pad.PressButton(button);
        _pump.NextFrame();

        var pushed = _pump.Input.FindGamepad(pad.Id)!;
        Assert.Multiple(() =>
        {
            Assert.That(pushed.IsButtonHeld(button), Is.True);
            Assert.That(pushed.IsButtonHeld(GamepadButton.East), Is.EqualTo(button == GamepadButton.East));
            Assert.That(pushed.IsButtonHeld(GamepadButton.Start), Is.EqualTo(button == GamepadButton.Start));
        });
    }

    [TestCase(GamepadAxis.LeftX, 1f)]
    [TestCase(GamepadAxis.LeftY, -1f)]
    [TestCase(GamepadAxis.RightX, 0.5f)]
    [TestCase(GamepadAxis.RightY, -0.5f)]
    [TestCase(GamepadAxis.LeftTrigger, 1f)]
    [TestCase(GamepadAxis.RightTrigger, 0f)]
    [TestCase(GamepadAxis.LeftTrigger, 0.25f)]
    public void MoveAxis_InTheFirstFrameAfterIt_StandsWhereItWasMoved(GamepadAxis axis, float value)
    {
        var pad = AddGamepad(PadName);
        _pump.NextFrame();

        pad.MoveAxis(axis, value);
        _pump.NextFrame();

        // One step of the system's own whole numbers: it reports an axis as a whole number of 32767ths.
        Assert.That(_pump.Input.FindGamepad(pad.Id)!.Axis(axis), Is.EqualTo(value).Within(1f / 32767f));
    }

    [Test]
    public void Axis_ForAnAxisTheEngineDoesNotName_ReadsZero()
    {
        var pad = AddGamepad(PadName);
        _pump.NextFrame();

        pad.MoveAxis(GamepadAxis.LeftX, 1f);
        _pump.NextFrame();

        Assert.That(_pump.Input.FindGamepad(pad.Id)!.Axis(GamepadAxis.Unknown), Is.Zero);
    }

    // A button injected between two frames belongs to the first frame begun after it and to no later one.
    [Test]
    public void PressButton_BetweenTwoFrames_IsPressedInTheFirstFrameAfterItAndNeverLater()
    {
        var pad = AddGamepad(PadName);
        _pump.NextFrame();

        pad.PressButton(GamepadButton.South);
        _pump.NextFrame();
        var pressedInTheFrameAfterIt = _pump.Input.FindGamepad(pad.Id)!.WasButtonPressed(GamepadButton.South);

        _pump.NextFrame();

        Assert.Multiple(() =>
        {
            Assert.That(pressedInTheFrameAfterIt, Is.True);
            Assert.That(_pump.Input.FindGamepad(pad.Id)!.WasButtonPressed(GamepadButton.South), Is.False);
        });
    }

    // A wheel or a flight stick is a device the engine does not read. Whoever runs the game has to be able to
    // see that it was left out rather than wonder why nothing happens, and has to be told once, not every
    // frame the device stays plugged in.
    [Test]
    public void AddDeviceThatIsNoGamepad_AfterTwoFrames_IsSaidOnceAndIsInNoInputState()
    {
        var before = LinesLogged();

        var wheel = PlugIn(WheelName, asGamepad: false);
        _pump.NextFrame();
        var said = LinesAbout(WheelName, before);

        _pump.NextFrame();

        Assert.That(said, Has.Length.EqualTo(1), "one line for the device, in the frame it arrived");
        Assert.Multiple(() =>
        {
            Assert.That(said[0], Does.Contain(WheelName));
            Assert.That(said[0], Does.Contain(wheel.Id.Number.ToString(CultureInfo.InvariantCulture)));
            Assert.That(_pump.Input.FindGamepad(wheel.Id), Is.Null);
            Assert.That(_pump.Input.GamepadCount, Is.EqualTo(_padsTheMachineReports));
            Assert.That(PadsTheTestPluggedIn(), Is.Zero);
            Assert.That(LinesAbout(WheelName, before), Has.Length.EqualTo(1), "nothing more in the next frame");
        });
    }

    [Test]
    public void AddGamepad_WhichTheSystemHasAMappingFor_IsNotSaidToBeIgnored()
    {
        var before = LinesLogged();

        AddGamepad(PadName);
        _pump.NextFrame();

        Assert.That(LinesLogged()[before.Length..], Has.None.Contains("Ignoring"));
    }

    [Test]
    public void Unplug_UntilThePumpRuns_StillReadsConnected()
    {
        var pad = AddGamepad(PadName);
        _pump.NextFrame();

        Unplug(pad);

        Assert.That(_pump.Input.FindGamepad(pad.Id)!.Connected, Is.True);
    }

    [Test]
    public void MoveAxis_UntilThePumpRuns_IsInNoInputState()
    {
        var pad = AddGamepad(PadName);
        _pump.NextFrame();

        pad.MoveAxis(GamepadAxis.LeftX, 1f);

        Assert.That(_pump.Input.FindGamepad(pad.Id)!.Axis(GamepadAxis.LeftX), Is.Zero);
    }

    // Plugged in through injection and unplugged when the test ends, so a pad never outlives its test.
    private InjectedDevice AddGamepad(string name) => PlugIn(name, asGamepad: true);

    private InjectedDevice PlugIn(string name, bool asGamepad)
    {
        var device = new InjectedDevice(_app, name, asGamepad);
        _pluggedIn.Add(device);
        return device;
    }

    // The log's own lines, read back the way a host or a tool would read them.
    // How many of the devices this test plugged in the input state holds as gamepads. The state's own count
    // would hold a real pad plugged into the PC the tests run on too, and the owner games on this PC while
    // agents work, so no test may read it.
    private int PadsTheTestPluggedIn() =>
        _pluggedIn.Count(device => _pump.Input.FindGamepad(device.Id) is not null);

    // The lines logged since the ones given that name this device. A real pad plugged into the PC logs lines
    // of its own, which are no part of what a test about one device asserts.
    private string[] LinesAbout(string device, string[] before) =>
        [.. LinesLogged()[before.Length..].Where(line => line.Contains(device, StringComparison.Ordinal))];

    private string[] LinesLogged()
    {
        _log.Flush();
        return Encoding.UTF8.GetString(_logged.ToArray())
            .Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }

    // Unplugged here rather than when the test ends, so that the test's own frames see the pad go.
    private void Unplug(InjectedDevice device)
    {
        device.Unplug();
        _pluggedIn.Remove(device);
    }
}
