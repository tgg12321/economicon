// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Platform.WindowAndInput.Tests;

/// <summary>
/// A data mod rebinds (goal.md, "A mod can rebind"): two packs committed under <c>testmods/packs</c>, one
/// standing in for a game's own bindings and one standing in for a player's rebinding mod, loaded through
/// the one call every pack goes through. The mod patches a binding onto another key, adds a binding of its
/// own action to a gamepad button and removes a binding, and the action state follows each change.
/// </summary>
// SDL's state is process-wide and one App may exist at a time, so this fixture never runs beside another.
[NonParallelizable]
public class ModRebindingTests
{
    private const string Title = "Economicon rebinding test";
    private const int Width = 320;
    private const int Height = 180;

    private const string PadName = "Economicon rebinding test pad";

    // The two packs' IDs, which every action and every binding def in them is named under.
    private const string GamesOwn = "testpack.bindings";
    private const string Rebinding = "testpack.rebind";

    // The three actions the pack standing in for a game declares bindings for, and the one the mod brings.
    private static readonly NamespacedId Walk = new($"{GamesOwn}:walk");
    private static readonly NamespacedId Select = new($"{GamesOwn}:select");
    private static readonly NamespacedId Fire = new($"{GamesOwn}:fire");
    private static readonly NamespacedId Crouch = new($"{Rebinding}:crouch");

    // The key the game's own pack binds walking to, and the one the mod moves it to.
    private const Key TheGamesKey = Key.W;
    private const Key TheModsKey = Key.K;

    private static readonly NamespacedId[] WhatIsBoundAfterTheMod = [Fire, Walk, Crouch];

    // What a frame's JSON names as active when the mod's key, the removed binding's mouse button and the
    // pad button it added are all down: walking on its new key and crouching, in the order IDs sort.
    private static readonly string[] WhatTheModLeftActive = [$"{GamesOwn}:walk", $"{Rebinding}:crouch"];

    private App _app;
    private Window _window;
    private EventPump _pump;
    private InjectedInput _injected;

    [OneTimeSetUp]
    public void CreateTheAppAHiddenWindowThePumpAndInjection()
    {
        OnlyInjectedPads.ShutOutThePadsTheMachineItselfHas();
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

    // Every test starts from a frame with nothing waiting and nothing left down by another test.
    [SetUp]
    public void LetGoOfEveryKeyAndButtonAndDrainWhateverIsWaiting()
    {
        foreach (var key in Enum.GetValues<Key>())
        {
            if (_pump.Input.IsKeyHeld(key))
            {
                _injected.ReleaseKey(key);
            }
        }

        foreach (var button in Enum.GetValues<MouseButton>())
        {
            if (_pump.Input.IsMouseButtonHeld(button))
            {
                _injected.ReleaseMouseButton(button, _pump.Input.MouseX, _pump.Input.MouseY);
            }
        }

        _pump.NextFrame();
        _pump.NextFrame();
    }

    [Test]
    public void Action_FromThePackStandingInForAGameAlone_FollowsTheBindingsThatPackDeclares()
    {
        var bindings = Loaded(RebindingPacks.TheGamesOwn);

        _injected.PressKey(TheGamesKey);
        _injected.PressMouseButton(MouseButton.Left, x: 32, y: 16);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);

        Assert.Multiple(() =>
        {
            Assert.That(bindings.Action(Walk).IsHeld, Is.True, "walking is on the key the game's pack bound it to");
            Assert.That(bindings.Action(Select).IsHeld, Is.True, "selecting is on the mouse button it bound");
            Assert.That(bindings.Action(Crouch).IsHeld, Is.False, "the mod that brings crouching is not loaded");
        });
    }

    [Test]
    public void Action_WithTheModLoadedAfterIt_IsOffOnTheKeyTheGamesPackBoundAndOnOnTheModsKey()
    {
        var bindings = Loaded(RebindingPacks.TheGamesOwn, RebindingPacks.TheMod);

        _injected.PressKey(TheGamesKey);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);
        var onTheGamesKey = bindings.Action(Walk);

        _injected.ReleaseKey(TheGamesKey);
        _injected.PressKey(TheModsKey);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);
        var onTheModsKey = bindings.Action(Walk);

        Assert.Multiple(() =>
        {
            Assert.That(onTheGamesKey.IsHeld, Is.False);
            Assert.That(onTheGamesKey.WasPressed, Is.False);
            Assert.That(onTheModsKey.IsHeld, Is.True);
            Assert.That(onTheModsKey.WasPressed, Is.True, "in the first frame after the key went down");
        });
    }

    [Test]
    public void Action_TheModBoundToAGamepadButton_IsOnWhileThatButtonIsDownAndOffOtherwise()
    {
        var bindings = Loaded(RebindingPacks.TheGamesOwn, RebindingPacks.TheMod);
        var pad = PluggedIn();

        pad.PressButton(GamepadButton.South);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);
        var whileDown = bindings.Action(Crouch);

        pad.ReleaseButton(GamepadButton.South);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);
        var afterItCameUp = bindings.Action(Crouch);

        Assert.Multiple(() =>
        {
            Assert.That(whileDown.IsHeld, Is.True);
            Assert.That(whileDown.WasPressed, Is.True);
            Assert.That(afterItCameUp.IsHeld, Is.False);
            Assert.That(afterItCameUp.WasReleased, Is.True);
        });
    }

    [Test]
    public void Action_TheModTookItsOnlyBindingAway_ReadsOffWhateverIsPressed()
    {
        var bindings = Loaded(RebindingPacks.TheGamesOwn, RebindingPacks.TheMod);

        _injected.PressMouseButton(MouseButton.Left, x: 32, y: 16);
        _injected.PressKey(TheModsKey);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);

        Assert.Multiple(() =>
        {
            Assert.That(bindings.Action(Select).IsHeld, Is.False);
            Assert.That(bindings.Action(Select).WasPressed, Is.False);
            Assert.That(bindings.Action(Select).Value, Is.Zero);

            // The mouse button really was down in that frame, so the action is off because nothing binds it.
            Assert.That(_pump.Input.IsMouseButtonHeld(MouseButton.Left), Is.True);
            Assert.That(bindings.Action(Walk).IsHeld, Is.True, "and the frame's other bindings resolved");
        });
    }

    [Test]
    public void Load_TheModAfterThePackStandingInForAGame_LeavesTheBindingsTheModDidNotName()
    {
        var bindings = Loaded(RebindingPacks.TheGamesOwn, RebindingPacks.TheMod);

        _injected.PressKey(Key.Space);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);

        Assert.Multiple(() =>
        {
            Assert.That(bindings.Action(Fire).IsHeld, Is.True, "a binding the mod patched nothing of still holds");
            Assert.That(TheBoundActions(bindings), Is.EqualTo(WhatIsBoundAfterTheMod));
        });
    }

    [Test]
    public void Json_OfAFrameWithTheModLoaded_NamesTheActionsTheModBoundAndNotTheOneItTookAway()
    {
        var bindings = Loaded(RebindingPacks.TheGamesOwn, RebindingPacks.TheMod);
        var pad = PluggedIn();

        _injected.PressKey(TheModsKey);
        _injected.PressMouseButton(MouseButton.Left, x: 32, y: 16);
        pad.PressButton(GamepadButton.South);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);

        var line = Json(bindings);

        // The line is what an agent with no window reads, so the run prints the one it asserted on.
        TestContext.Out.WriteLine(line);
        using var state = JsonDocument.Parse(line);
        Assert.That(IdsOfTheActionsIn(state), Is.EqualTo(WhatTheModLeftActive));
    }

    private static string[] IdsOfTheActionsIn(JsonDocument state) =>
    [
        .. state.RootElement.GetProperty("actions").EnumerateArray()
            .Select(action => action.GetProperty("id").GetString() ?? "")
    ];

    // The actions the load left bound, in the order the table holds them.
    private static NamespacedId[] TheBoundActions(InputBindings bindings) =>
        [.. Enumerable.Range(0, bindings.ActionCount).Select(bindings.ActionAt)];

    private static InputBindings Loaded(params string[] packs)
    {
        var bindings = new InputBindings();
        var load = BindingPack.Load(bindings, packs);
        Assert.That(load.Errors, Is.Empty, string.Join("; ", load.Errors.Select(fault => fault.ToString())));
        return bindings;
    }

    private string Json(InputBindings bindings)
    {
        using var output = new MemoryStream();
        InputStateJson.Write(_pump.Input, bindings, output);
        return Encoding.UTF8.GetString(output.ToArray());
    }

    // A pad the engine opens on the next frame, which is the frame its name is read in. The fixture's own
    // teardown leaves nothing plugged in for the next test, as the devices go when the App does.
    private InjectedDevice PluggedIn()
    {
        var pad = new InjectedDevice(_app, PadName);
        _pump.NextFrame();
        return pad;
    }
}
