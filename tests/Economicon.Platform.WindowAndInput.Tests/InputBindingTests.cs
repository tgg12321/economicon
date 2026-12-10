// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Platform.WindowAndInput.Tests;

/// <summary>
/// Bindings as pack data: a def maps a key, a mouse button, a gamepad button or a gamepad axis to an action
/// ID, and each frame the bound actions are resolved from that frame's input state and read by action ID.
/// </summary>
// SDL's state is process-wide and one App may exist at a time, so this fixture never runs beside another.
[NonParallelizable]
public class InputBindingTests
{
    private const string Title = "Economicon binding test";
    private const int Width = 320;
    private const int Height = 180;

    private static readonly NamespacedId Walk = new($"{BindingPack.Id}:walk");

    private App _app;
    private Window _window;
    private EventPump _pump;
    private InjectedInput _injected;

    [OneTimeSetUp]
    public void CreateTheAppAHiddenWindowThePumpAndInjection()
    {
        _app = new App(createGpuDevice: false, readGamepads: true);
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
    public void Action_BoundToAKeyThatIsHeld_IsHeld()
    {
        using var pack = BindingPack.Holding($$"""
            [{
              "type": "{{InputBindings.DefType}}",
              "id": "{{BindingPack.Id}}:walk-on-w",
              "action": "{{Walk}}",
              "device": "keyboard",
              "input": "W"
            }]
            """);
        var bindings = new InputBindings();
        var load = pack.LoadInto(bindings);
        Assert.That(load.Errors, Is.Empty, string.Join("; ", load.Errors.Select(fault => fault.ToString())));

        _injected.PressKey(Key.W);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);

        Assert.That(bindings.Action(Walk).IsHeld, Is.True);
    }
}
