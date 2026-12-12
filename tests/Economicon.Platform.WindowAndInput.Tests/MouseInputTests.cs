// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Platform.WindowAndInput.Tests;

// SDL's state is process-wide and one App may exist at a time, so this fixture never runs beside another.
[NonParallelizable]
public class MouseInputTests
{
    private const string Title = "Economicon mouse test";
    private const int Width = 320;
    private const int Height = 180;

    // Outside the buttons MouseButton names: a tilt wheel or a programmable mouse can send more.
    private const MouseButton AButtonTheEngineDoesNotName = (MouseButton)9;

    private App _app;
    private Window _window;
    private EventPump _pump;
    private InjectedInput _injected;

    [OneTimeSetUp]
    public void CreateTheAppAHiddenWindowThePumpAndInjection()
    {
        _app = new App(createGpuDevice: false);
        _window = new Window(_app, Title, Width, Height);
        _pump = new EventPump(_app);
        _injected = new InjectedInput(_window);
    }

    [OneTimeTearDown]
    public void DisposeTheWindowAndTheApp()
    {
        _window.Dispose();
        _app.Dispose();
    }

    // Every test starts from a frame with nothing waiting and no button left down by another test.
    [SetUp]
    public void LetGoOfEveryButtonAndDrainWhateverIsWaiting()
    {
        foreach (var button in Enum.GetValues<MouseButton>())
        {
            if (_pump.Input.IsMouseButtonHeld(button))
            {
                _injected.ReleaseMouseButton(button, 0, 0);
            }
        }

        _pump.NextFrame();
        _pump.NextFrame();
    }

    [Test]
    public void MoveMouse_UntilThePumpRuns_IsInNoInputState()
    {
        _injected.MoveMouse(x: 120, y: 80, movementX: 20, movementY: 5);

        Assert.Multiple(() =>
        {
            Assert.That(_pump.Input.MouseX, Is.Not.EqualTo(120));
            Assert.That(_pump.Input.MouseMovementX, Is.Zero);
        });
    }

    [Test]
    public void MoveMouse_InTheFirstFrameAfterIt_IsWhereTheMouseIsAndHowFarItMoved()
    {
        _injected.MoveMouse(x: 120, y: 80, movementX: 20, movementY: 5);

        _pump.NextFrame();

        Assert.Multiple(() =>
        {
            Assert.That(_pump.Input.MouseX, Is.EqualTo(120));
            Assert.That(_pump.Input.MouseY, Is.EqualTo(80));
            Assert.That(_pump.Input.MouseMovementX, Is.EqualTo(20));
            Assert.That(_pump.Input.MouseMovementY, Is.EqualTo(5));
        });
    }

    // A mouse sends many motions a frame; the frame's movement is all of them together, and its position is
    // where the pointer ended up.
    [Test]
    public void MoveMouse_SeveralTimesInOneFrame_AddsUpTheMovementAndKeepsTheLastPosition()
    {
        _injected.MoveMouse(x: 100, y: 50, movementX: 10, movementY: 5);
        _injected.MoveMouse(x: 130, y: 60, movementX: 30, movementY: 10);

        _pump.NextFrame();

        Assert.Multiple(() =>
        {
            Assert.That(_pump.Input.MouseX, Is.EqualTo(130));
            Assert.That(_pump.Input.MouseY, Is.EqualTo(60));
            Assert.That(_pump.Input.MouseMovementX, Is.EqualTo(40));
            Assert.That(_pump.Input.MouseMovementY, Is.EqualTo(15));
        });
    }

    // Movement belongs to the frame it happened in; where the pointer is carries over, because it is where
    // the pointer still is.
    [Test]
    public void MouseMovement_InAFrameWithNoMotion_IsZeroWhileThePositionStays()
    {
        _injected.MoveMouse(x: 120, y: 80, movementX: 20, movementY: 5);
        _pump.NextFrame();

        _pump.NextFrame();

        Assert.Multiple(() =>
        {
            Assert.That(_pump.Input.MouseMovementX, Is.Zero);
            Assert.That(_pump.Input.MouseMovementY, Is.Zero);
            Assert.That(_pump.Input.MouseX, Is.EqualTo(120));
            Assert.That(_pump.Input.MouseY, Is.EqualTo(80));
        });
    }

    [Test]
    public void PressMouseButton_UntilThePumpRuns_IsInNoInputState()
    {
        _injected.PressMouseButton(MouseButton.Left, x: 10, y: 10);

        Assert.Multiple(() =>
        {
            Assert.That(_pump.Input.WasMouseButtonPressed(MouseButton.Left), Is.False);
            Assert.That(_pump.Input.IsMouseButtonHeld(MouseButton.Left), Is.False);
        });
    }

    [Test]
    public void PressMouseButton_InTheFirstFrameAfterIt_IsPressedAndHeld()
    {
        _injected.PressMouseButton(MouseButton.Left, x: 10, y: 10);

        _pump.NextFrame();

        Assert.Multiple(() =>
        {
            Assert.That(_pump.Input.WasMouseButtonPressed(MouseButton.Left), Is.True);
            Assert.That(_pump.Input.IsMouseButtonHeld(MouseButton.Left), Is.True);
            Assert.That(_pump.Input.WasMouseButtonReleased(MouseButton.Left), Is.False);
        });
    }

    [Test]
    public void IsMouseButtonHeld_InTheFrameAfterThePress_StaysHeldAndIsNoLongerPressed()
    {
        _injected.PressMouseButton(MouseButton.Left, x: 10, y: 10);
        _pump.NextFrame();

        _pump.NextFrame();

        Assert.Multiple(() =>
        {
            Assert.That(_pump.Input.IsMouseButtonHeld(MouseButton.Left), Is.True);
            Assert.That(_pump.Input.WasMouseButtonPressed(MouseButton.Left), Is.False);
        });
    }

    [Test]
    public void ReleaseMouseButton_InTheFirstFrameAfterIt_IsReleasedAndNoLongerHeld()
    {
        _injected.PressMouseButton(MouseButton.Left, x: 10, y: 10);
        _pump.NextFrame();

        _injected.ReleaseMouseButton(MouseButton.Left, x: 10, y: 10);
        _pump.NextFrame();

        Assert.Multiple(() =>
        {
            Assert.That(_pump.Input.WasMouseButtonReleased(MouseButton.Left), Is.True);
            Assert.That(_pump.Input.IsMouseButtonHeld(MouseButton.Left), Is.False);
        });
    }

    // A click is a press and a release, and a quick one lands inside a single frame: a state built from
    // button arrays read once a frame would miss it.
    [Test]
    public void PressAndReleaseMouseButton_InsideOneFrame_AreBothSeenAndTheButtonIsNotHeld()
    {
        _injected.PressMouseButton(MouseButton.Left, x: 10, y: 10);
        _injected.ReleaseMouseButton(MouseButton.Left, x: 10, y: 10);

        _pump.NextFrame();

        Assert.Multiple(() =>
        {
            Assert.That(_pump.Input.WasMouseButtonPressed(MouseButton.Left), Is.True);
            Assert.That(_pump.Input.WasMouseButtonReleased(MouseButton.Left), Is.True);
            Assert.That(_pump.Input.IsMouseButtonHeld(MouseButton.Left), Is.False);
        });
    }

    [TestCase(MouseButton.Left)]
    [TestCase(MouseButton.Middle)]
    [TestCase(MouseButton.Right)]
    [TestCase(MouseButton.Extra1)]
    [TestCase(MouseButton.Extra2)]
    public void PressMouseButton_ForAnyButtonTheEngineNames_HoldsThatButtonAlone(MouseButton button)
    {
        _injected.PressMouseButton(button, x: 10, y: 10);

        _pump.NextFrame();

        Assert.Multiple(() =>
        {
            Assert.That(_pump.Input.IsMouseButtonHeld(button), Is.True);
            Assert.That(_pump.Input.IsMouseButtonHeld(MouseButton.Unknown), Is.False);
            Assert.That(
                _pump.Input.IsMouseButtonHeld(MouseButton.Right),
                Is.EqualTo(button == MouseButton.Right));
        });
    }

    [Test]
    public void PressMouseButton_ForAButtonTheEngineDoesNotName_ChangesNoButtonInTheState()
    {
        _injected.PressMouseButton(AButtonTheEngineDoesNotName, x: 10, y: 10);

        _pump.NextFrame();

        Assert.Multiple(() =>
        {
            Assert.That(_pump.Input.IsMouseButtonHeld(AButtonTheEngineDoesNotName), Is.False);
            Assert.That(_pump.Input.IsMouseButtonHeld(MouseButton.Unknown), Is.False);
            Assert.That(_pump.Input.IsMouseButtonHeld(MouseButton.Left), Is.False);
        });
    }

    [Test]
    public void ScrollWheel_UntilThePumpRuns_IsInNoInputState()
    {
        _injected.ScrollWheel(x: 0, y: 3);

        Assert.That(_pump.Input.WheelY, Is.Zero);
    }

    [Test]
    public void ScrollWheel_InTheFirstFrameAfterIt_IsHowFarTheWheelTurned()
    {
        _injected.ScrollWheel(x: -1, y: 3);

        _pump.NextFrame();

        Assert.Multiple(() =>
        {
            Assert.That(_pump.Input.WheelX, Is.EqualTo(-1));
            Assert.That(_pump.Input.WheelY, Is.EqualTo(3));
        });
    }

    [Test]
    public void ScrollWheel_TwiceInOneFrame_AddsUpTheNotches()
    {
        _injected.ScrollWheel(x: 0, y: 1);
        _injected.ScrollWheel(x: 0, y: 2);

        _pump.NextFrame();

        Assert.That(_pump.Input.WheelY, Is.EqualTo(3));
    }

    [Test]
    public void WheelY_InTheFrameAfterTheWheelTurned_IsZeroAgain()
    {
        _injected.ScrollWheel(x: 0, y: 3);
        _pump.NextFrame();

        _pump.NextFrame();

        Assert.That(_pump.Input.WheelY, Is.Zero);
    }

    // The owner alt-tabs out with a button down: no up event follows, so a state that kept it held would
    // leave the game dragging something for as long as he was away.
    [Test]
    public void LoseFocus_WithAButtonHeld_ReadsItAsReleased()
    {
        _injected.GainFocus();
        _injected.PressMouseButton(MouseButton.Left, x: 10, y: 10);
        _pump.NextFrame();

        _injected.LoseFocus();
        _pump.NextFrame();

        Assert.Multiple(() =>
        {
            Assert.That(_pump.Input.IsMouseButtonHeld(MouseButton.Left), Is.False);
            Assert.That(_pump.Input.WasMouseButtonReleased(MouseButton.Left), Is.True);
        });
    }

    // A click injected between two frames belongs to the first frame begun after it and to no later one.
    [Test]
    public void PressMouseButton_BetweenTwoFrames_IsPressedInTheFirstFrameAfterItAndNeverLater()
    {
        _pump.NextFrame();

        _injected.PressMouseButton(MouseButton.Left, x: 10, y: 10);
        _pump.NextFrame();
        var pressedInTheFrameAfterTheClick = _pump.Input.WasMouseButtonPressed(MouseButton.Left);

        _pump.NextFrame();

        Assert.Multiple(() =>
        {
            Assert.That(pressedInTheFrameAfterTheClick, Is.True);
            Assert.That(_pump.Input.WasMouseButtonPressed(MouseButton.Left), Is.False);
        });
    }
}
