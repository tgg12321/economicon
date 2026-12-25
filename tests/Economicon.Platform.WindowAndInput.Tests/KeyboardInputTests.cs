// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using NUnit.Framework;

namespace Economicon.Platform.WindowAndInput.Tests;

// SDL's state is process-wide and one App may exist at a time, so this fixture never runs beside another.
[NonParallelizable]
public class KeyboardInputTests
{
    private const string Title = "Economicon keyboard test";
    private const int Width = 320;
    private const int Height = 180;

    // Outside the keys Key names: the system sends it for a keyboard's play/pause button, which is not a key
    // a game binds (SDL_scancode.h, SDL_SCANCODE_MEDIA_PLAY).
    private const Key AKeyTheEngineDoesNotName = (Key)262;

    // A frame drains everything waiting, so the pump goes quiet a frame or two after the other thread is done.
    // On a busy PC that thread may wait long for its first turn while empty frames go by in microseconds, so
    // giving up is a matter of time and not of frames.
    private const int SecondsTheInjectionMayTake = 30;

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

    // Every test starts from a frame with nothing waiting and no key left down by another test.
    [SetUp]
    public void LetGoOfEveryKeyAndDrainWhateverIsWaiting()
    {
        foreach (var key in Enum.GetValues<Key>())
        {
            if (_pump.Input.IsKeyHeld(key))
            {
                _injected.ReleaseKey(key);
            }
        }

        _pump.NextFrame();
        _pump.NextFrame();
    }

    [Test]
    public void PressKey_UntilThePumpRuns_IsInNoInputState()
    {
        _injected.PressKey(Key.W);

        Assert.Multiple(() =>
        {
            Assert.That(_pump.Input.WasKeyPressed(Key.W), Is.False);
            Assert.That(_pump.Input.IsKeyHeld(Key.W), Is.False);
        });
    }

    [Test]
    public void PressKey_InTheFirstFrameAfterIt_IsPressedAndHeld()
    {
        _injected.PressKey(Key.W);

        _pump.NextFrame();

        Assert.Multiple(() =>
        {
            Assert.That(_pump.Input.WasKeyPressed(Key.W), Is.True);
            Assert.That(_pump.Input.IsKeyHeld(Key.W), Is.True);
            Assert.That(_pump.Input.WasKeyReleased(Key.W), Is.False);
        });
    }

    // A key held down is held in every later frame, but pressed only in the frame it went down in: a game
    // that fires once a press would fire every frame otherwise.
    [Test]
    public void IsKeyHeld_InTheFrameAfterThePress_StaysHeldAndIsNoLongerPressed()
    {
        _injected.PressKey(Key.W);
        _pump.NextFrame();

        _pump.NextFrame();

        Assert.Multiple(() =>
        {
            Assert.That(_pump.Input.IsKeyHeld(Key.W), Is.True);
            Assert.That(_pump.Input.WasKeyPressed(Key.W), Is.False);
        });
    }

    [Test]
    public void ReleaseKey_InTheFirstFrameAfterIt_IsReleasedAndNoLongerHeld()
    {
        _injected.PressKey(Key.W);
        _pump.NextFrame();

        _injected.ReleaseKey(Key.W);
        _pump.NextFrame();

        Assert.Multiple(() =>
        {
            Assert.That(_pump.Input.WasKeyReleased(Key.W), Is.True);
            Assert.That(_pump.Input.IsKeyHeld(Key.W), Is.False);
        });
    }

    [Test]
    public void WasKeyReleased_InTheFrameAfterTheRelease_IsNoLongerReleased()
    {
        _injected.PressKey(Key.W);
        _pump.NextFrame();
        _injected.ReleaseKey(Key.W);
        _pump.NextFrame();

        _pump.NextFrame();

        Assert.That(_pump.Input.WasKeyReleased(Key.W), Is.False);
    }

    // The reason the state is built from events and not from SDL's own key arrays: a tap inside one frame
    // would be invisible in an array read once a frame.
    [Test]
    public void PressAndReleaseKey_InsideOneFrame_AreBothSeenAndTheKeyIsNotHeld()
    {
        _injected.PressKey(Key.Space);
        _injected.ReleaseKey(Key.Space);

        _pump.NextFrame();

        Assert.Multiple(() =>
        {
            Assert.That(_pump.Input.WasKeyPressed(Key.Space), Is.True);
            Assert.That(_pump.Input.WasKeyReleased(Key.Space), Is.True);
            Assert.That(_pump.Input.IsKeyHeld(Key.Space), Is.False);
        });
    }

    // The system repeats a key it sees held down. A game reading presses must not see those as new presses,
    // or holding a key would fire a one-shot action again and again.
    [Test]
    public void RepeatKey_InTheFrameAfterTheKeyWentDown_IsNoNewPressAndTheKeyStaysHeld()
    {
        _injected.PressKey(Key.W);
        _pump.NextFrame();

        _injected.RepeatKey(Key.W);
        _pump.NextFrame();

        Assert.Multiple(() =>
        {
            Assert.That(_pump.Input.WasKeyPressed(Key.W), Is.False);
            Assert.That(_pump.Input.IsKeyHeld(Key.W), Is.True);
        });
    }

    [Test]
    public void RepeatKey_InTheSameFrameAsThePress_IsPressedOnlyOnceAndStaysHeld()
    {
        _injected.PressKey(Key.W);
        _injected.RepeatKey(Key.W);
        _injected.RepeatKey(Key.W);

        _pump.NextFrame();

        Assert.Multiple(() =>
        {
            Assert.That(_pump.Input.WasKeyPressed(Key.W), Is.True);
            Assert.That(_pump.Input.WasKeyReleased(Key.W), Is.False);
            Assert.That(_pump.Input.IsKeyHeld(Key.W), Is.True);
        });
    }

    [Test]
    public void IsKeyHeld_WithAnotherKeyPressed_TellsTheTwoApart()
    {
        _injected.PressKey(Key.W);
        _injected.PressKey(Key.LeftShift);

        _pump.NextFrame();

        Assert.Multiple(() =>
        {
            Assert.That(_pump.Input.IsKeyHeld(Key.W), Is.True);
            Assert.That(_pump.Input.IsKeyHeld(Key.LeftShift), Is.True);
            Assert.That(_pump.Input.IsKeyHeld(Key.S), Is.False);
        });
    }

    // Bindings are stored by where a key sits, so the engine must keep the physical identity the system
    // sends and never a symbol from the layout: these three sit next to each other on a US keyboard and
    // carry different symbols on a French one.
    [TestCase(Key.A)]
    [TestCase(Key.Z)]
    [TestCase(Key.Q)]
    [TestCase(Key.Keypad1)]
    [TestCase(Key.RightGui)]
    public void PressKey_ForAnyKeyTheEngineNames_HoldsThatKeyAloneAndNoOther(Key key)
    {
        _injected.PressKey(key);

        _pump.NextFrame();

        Assert.Multiple(() =>
        {
            Assert.That(_pump.Input.IsKeyHeld(key), Is.True);
            Assert.That(_pump.Input.IsKeyHeld(Key.Unknown), Is.False);
            Assert.That(_pump.Input.IsKeyHeld(Key.F1), Is.EqualTo(key == Key.F1));
        });
    }

    // The boundary: the keyboard page Key mirrors ends at Key.RightGui, and a system can send keys past it.
    // Ignoring them is what keeps the frame's sets small; reading one as a key would corrupt another's bit.
    [Test]
    public void PressKey_ForAKeyTheEngineDoesNotName_ChangesNoKeyInTheState()
    {
        _injected.PressKey(AKeyTheEngineDoesNotName);

        _pump.NextFrame();

        Assert.Multiple(() =>
        {
            Assert.That(_pump.Input.IsKeyHeld(AKeyTheEngineDoesNotName), Is.False);
            Assert.That(_pump.Input.IsKeyHeld(Key.Unknown), Is.False);
            Assert.That(_pump.Input.IsKeyHeld(Key.A), Is.False);
        });
    }

    // Focus goes to another application while keys are down - the owner alt-tabbing out of the game. The
    // system sends no key-up for those keys, so a state that kept them held would walk the player's
    // character into a wall until they came back.
    [Test]
    public void LoseFocus_WithKeysHeld_ReadsEveryHeldKeyAsReleased()
    {
        _injected.GainFocus();
        _injected.PressKey(Key.W);
        _injected.PressKey(Key.LeftShift);
        _pump.NextFrame();

        _injected.LoseFocus();
        _pump.NextFrame();

        Assert.Multiple(() =>
        {
            Assert.That(_pump.Input.IsKeyHeld(Key.W), Is.False);
            Assert.That(_pump.Input.IsKeyHeld(Key.LeftShift), Is.False);
            Assert.That(_pump.Input.WasKeyReleased(Key.W), Is.True);
            Assert.That(_pump.Input.WasKeyReleased(Key.LeftShift), Is.True);
        });
    }

    // A key injected between two frames belongs to the first frame begun after it and to no later one.
    [Test]
    public void PressKey_BetweenTwoFrames_IsPressedInTheFirstFrameAfterItAndNeverLater()
    {
        _pump.NextFrame();

        _injected.PressKey(Key.W);
        _pump.NextFrame();
        var pressedInTheFrameAfterTheKey = _pump.Input.WasKeyPressed(Key.W);

        _pump.NextFrame();

        Assert.Multiple(() =>
        {
            Assert.That(pressedInTheFrameAfterTheKey, Is.True);
            Assert.That(_pump.Input.WasKeyPressed(Key.W), Is.False);
        });
    }

    // The risk the goal names: a tool, and later the control API, inject while a frame loop owns the pump's
    // thread. Every event must land in exactly one frame - never lost, never seen twice - or a player would
    // see a key swallowed or an action fired twice.
    [Test]
    public void PressKey_InjectedFromAnotherThreadWhileThePumpRuns_LandsEveryKeyInExactlyOneFrame()
    {
        var keys = EveryKeyTheEngineNames();
        var presses = new Dictionary<Key, int>();
        var releases = new Dictionary<Key, int>();

        // A thread of the test's own, not the pool's: the pool may hand back the very thread NUnit runs on.
        var injecting = new Thread(() => PressAndReleaseEvery(keys));
        injecting.Start();
        var wentQuiet = PumpUntilNothingArrives(keys, presses, releases, injecting);

        Assert.Multiple(() =>
        {
            // Quiet, so everything injected had arrived: a frame still reporting keys when the time is up
            // would mean a key is seen again and again.
            Assert.That(wentQuiet, Is.True, "the pump went quiet");
            Assert.That(presses, Has.Count.EqualTo(keys.Length));
            Assert.That(presses.Values, Is.All.EqualTo(1));
            Assert.That(releases, Has.Count.EqualTo(keys.Length));
            Assert.That(releases.Values, Is.All.EqualTo(1));
        });
    }

    private static Key[] EveryKeyTheEngineNames() =>
        Enum.GetValues<Key>().Where(key => key != Key.Unknown).ToArray();

    private void PressAndReleaseEvery(Key[] keys)
    {
        foreach (var key in keys)
        {
            _injected.PressKey(key);
            _injected.ReleaseKey(key);
        }
    }

    // Pumps while the other thread injects and for two quiet frames after it finished, counting how often
    // each key was pressed and released, and gives back how many frames that took. The cap is what keeps a
    // pump that reports the same key for ever a failure rather than a test that never ends.
    private bool PumpUntilNothingArrives(
        Key[] keys,
        Dictionary<Key, int> presses,
        Dictionary<Key, int> releases,
        Thread injecting)
    {
        var started = Stopwatch.GetTimestamp();
        var quietFrames = 0;

        while (quietFrames < 2 && Stopwatch.GetElapsedTime(started).TotalSeconds < SecondsTheInjectionMayTake)
        {
            _pump.NextFrame();
            var arrived = CountWhatArrived(keys, presses, releases);
            quietFrames = arrived == 0 && !injecting.IsAlive ? quietFrames + 1 : 0;
        }

        injecting.Join();

        return quietFrames >= 2;
    }

    private int CountWhatArrived(Key[] keys, Dictionary<Key, int> presses, Dictionary<Key, int> releases)
    {
        var arrived = 0;

        foreach (var key in keys)
        {
            if (_pump.Input.WasKeyPressed(key))
            {
                presses[key] = presses.GetValueOrDefault(key) + 1;
                arrived++;
            }

            if (_pump.Input.WasKeyReleased(key))
            {
                releases[key] = releases.GetValueOrDefault(key) + 1;
                arrived++;
            }
        }

        return arrived;
    }
}
