// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Platform.WindowAndInput.Tests;

/// <summary>
/// A key the player moved an action onto: it acts over every pack's key for that action, it is written to
/// the player's own folder, it acts again at the next start, and a reset gives the packs their key back and
/// keeps it back after a restart (work/window-settings/plan.json, T5).
/// </summary>
// SDL's state is process-wide and one App may exist at a time, so this fixture never runs beside another.
[NonParallelizable]
public class PlayerRebindingTests
{
    private const string Title = "Economicon player rebinding test";
    private const int Width = 320;
    private const int Height = 180;

    private const string Prefix = "economicon-player-rebinding-tests-";

    // The key the pack binds walking to, the one the player moves it to, and a third nothing is on.
    private const Key ThePacksKey = Key.W;
    private const Key ThePlayersKey = Key.K;

    private static readonly NamespacedId Walk = new($"{BindingPack.Id}:walk");
    private static readonly NamespacedId Select = new($"{BindingPack.Id}:select");

    // An action no loaded pack names, standing in for one a mod would bring.
    private static readonly NamespacedId AMissingModsAction = new("absent-mod:crouch");

    private App _app = null!;
    private Window _window = null!;
    private EventPump _pump = null!;
    private InjectedInput _injected = null!;
    private string _folder = null!;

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

    [SetUp]
    public void TakeAFolderOfItsOwnAndLetGoOfEveryKey()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"{Prefix}{Guid.NewGuid():N}");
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

    [TearDown]
    public void RemoveTheFolder()
    {
        // A recursive delete cannot be undone, so it runs only on a path this fixture made: under the
        // machine's temporary folder, named with this fixture's own prefix (CLAUDE.md, on deleting files).
        var mine = Path.Combine(Path.GetTempPath(), Prefix);
        if (!_folder.StartsWith(mine, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Not deleting '{_folder}': it is not a folder this test made.");
        }

        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public void Action_OnTheKeyThePlayerMovedItTo_IsOnThereAndOffOnTheKeyThePackBound()
    {
        var settings = new PlayerSettings();
        using var pack = APackBindingWalkingAndSelecting();
        var bindings = Loaded(pack, settings);

        bindings.Rebind(Walk, ThePlayersKey);
        var onThePacksKey = WhatHappensWhile(bindings, ThePacksKey);
        var onThePlayersKey = WhatHappensWhile(bindings, ThePlayersKey);

        Assert.Multiple(() =>
        {
            Assert.That(onThePacksKey.IsHeld, Is.False, "the pack's key is no longer this action's");
            Assert.That(onThePlayersKey.IsHeld, Is.True);
            Assert.That(onThePlayersKey.WasPressed, Is.True);
            Assert.That(bindings.TryKey(Walk, out var named), Is.True);
            Assert.That(named, Is.EqualTo(ThePlayersKey), "the key a screen shows the player is their own");
        });
    }

    [Test]
    public void Action_WithEveryPacksKeyForIt_AnswersToThePlayersKeyAlone()
    {
        var settings = new PlayerSettings();
        using var pack = BindingPack.Holding(
            $"[{Bound("walk-one", Walk, "keyboard", nameof(Key.W))},"
            + $"{Bound("walk-two", Walk, "keyboard", nameof(Key.Up))}]");
        var bindings = Loaded(pack, settings);

        bindings.Rebind(Walk, ThePlayersKey);

        Assert.Multiple(() =>
        {
            Assert.That(WhatHappensWhile(bindings, Key.W).IsHeld, Is.False);
            Assert.That(WhatHappensWhile(bindings, Key.Up).IsHeld, Is.False);
            Assert.That(WhatHappensWhile(bindings, ThePlayersKey).IsHeld, Is.True);
        });
    }

    [Test]
    public void Action_OnAMouseButtonAPackBoundItTo_IsLeftAloneByARebindingOfAnotherAction()
    {
        var settings = new PlayerSettings();
        using var pack = APackBindingWalkingAndSelecting();
        var bindings = Loaded(pack, settings);

        bindings.Rebind(Walk, ThePlayersKey);

        _injected.PressMouseButton(MouseButton.Left, x: 32, y: 16);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);
        var selecting = bindings.Action(Select);
        _injected.ReleaseMouseButton(MouseButton.Left, x: 32, y: 16);
        _pump.NextFrame();

        Assert.That(selecting.IsHeld, Is.True);
    }

    [Test]
    public void Action_AtTheNextStartOverTheSameFolder_IsOnTheKeyTheLastRunWasRebound()
    {
        using var pack = APackBindingWalkingAndSelecting();
        RebindWalkingAndSave(pack);

        var bindings = TheNextStart(pack, out _);

        Assert.Multiple(() =>
        {
            Assert.That(WhatHappensWhile(bindings, ThePacksKey).IsHeld, Is.False);
            Assert.That(WhatHappensWhile(bindings, ThePlayersKey).IsHeld, Is.True);
            Assert.That(bindings.TryKey(Walk, out var named), Is.True);
            Assert.That(named, Is.EqualTo(ThePlayersKey));
        });
    }

    [Test]
    public void ResetBinding_OfAReboundAction_GivesThePacksKeyBackAtOnce()
    {
        var settings = new PlayerSettings();
        using var pack = APackBindingWalkingAndSelecting();
        var bindings = Loaded(pack, settings);
        bindings.Rebind(Walk, ThePlayersKey);

        bindings.ResetBinding(Walk);

        Assert.Multiple(() =>
        {
            Assert.That(WhatHappensWhile(bindings, ThePlayersKey).IsHeld, Is.False);
            Assert.That(WhatHappensWhile(bindings, ThePacksKey).IsHeld, Is.True);
        });
    }

    [Test]
    public void ResetBinding_SavedAndReadAtTheNextStart_LeavesThePacksKeyInForce()
    {
        using var pack = APackBindingWalkingAndSelecting();
        RebindWalkingAndSave(pack);
        var bindings = TheNextStart(pack, out var settings);
        using var folder = new SettingsFile(PlayerFolder.At(_folder), settings);

        bindings.ResetBinding(Walk);
        folder.SaveAnyChange();
        folder.WaitForTheSave();
        var afterAnotherStart = TheNextStart(pack, out _);

        Assert.Multiple(() =>
        {
            Assert.That(WhatHappensWhile(afterAnotherStart, ThePlayersKey).IsHeld, Is.False);
            Assert.That(WhatHappensWhile(afterAnotherStart, ThePacksKey).IsHeld, Is.True);
        });
    }

    [Test]
    public void Rebind_OfAnActionNoLoadedPackNames_IsKeptInTheFileAndActsWhenThatPackIsBack()
    {
        var settings = new PlayerSettings();
        using var pack = APackBindingWalkingAndSelecting();
        var bindings = Loaded(pack, settings);
        using (var file = new SettingsFile(PlayerFolder.At(_folder), settings))
        {
            bindings.Rebind(AMissingModsAction, ThePlayersKey);
            file.SaveAnyChange();
            file.WaitForTheSave();
        }

        using var withTheModBack = BindingPack.Holding(
            $"[{Bound("crouch", AMissingModsAction, "keyboard", nameof(Key.C))}]");
        var back = TheNextStart(withTheModBack, out _);

        Assert.Multiple(() =>
        {
            Assert.That(
                WhatHappensWhile(back, Key.C, AMissingModsAction).IsHeld,
                Is.False,
                "the pack's key gave way to the player's");
            Assert.That(WhatHappensWhile(back, ThePlayersKey, AMissingModsAction).IsHeld, Is.True);
        });
    }

    [Test]
    public void Rebind_OfAnActionNoLoadedPackNames_LeavesThatKeyActingOnNothingUntilThePackIsBack()
    {
        var settings = new PlayerSettings();
        using var pack = APackBindingWalkingAndSelecting();
        var bindings = Loaded(pack, settings);

        bindings.Rebind(AMissingModsAction, ThePlayersKey);

        Assert.Multiple(() =>
        {
            Assert.That(
                bindings.TryKey(AMissingModsAction, out _),
                Is.False,
                "nothing of this load names the action, so there is no key to show a player");
            Assert.That(
                WhatHappensWhile(bindings, ThePlayersKey, AMissingModsAction).IsHeld,
                Is.False,
                "the key the player moved it onto does not fire the action this run");
            Assert.That(
                WhatTheKeyNames(bindings, ThePlayersKey),
                Is.Null,
                "and names no action at all, so nothing else on it is taken either");
        });
    }

    [Test]
    public void Rebind_WithNoRegistryToSaveItIn_IsRefusedSayingWhereItWouldGo()
    {
        using var pack = APackBindingWalkingAndSelecting();
        var bindings = new InputBindings();
        var load = pack.LoadInto(bindings);
        Assert.That(load.Errors, Is.Empty);

        var refused = Assert.Throws<InvalidOperationException>(() => bindings.Rebind(Walk, ThePlayersKey));

        Assert.That(refused!.Message, Does.Contain("player"));
    }

    private static BindingPack APackBindingWalkingAndSelecting() => BindingPack.Holding(
        $"[{Bound("walk", Walk, "keyboard", nameof(Key.W))},"
        + $"{Bound("select", Select, "mouse", nameof(MouseButton.Left))}]");

    /// <summary>One binding def as a pack writes it.</summary>
    private static string Bound(string name, NamespacedId action, string device, string input) =>
        $$"""
          {
            "type": "{{InputBindings.DefType}}",
            "id": "{{BindingPack.Id}}:{{name}}",
            "action": "{{action}}",
            "device": "{{device}}",
            "input": "{{input}}"
          }
          """;

    private static InputBindings Loaded(BindingPack pack, PlayerSettings settings)
    {
        var bindings = new InputBindings(settings);
        var load = pack.LoadInto(bindings);
        Assert.That(load.Errors, Is.Empty, string.Join("; ", load.Errors.Select(fault => fault.ToString())));
        return bindings;
    }

    // A run that moves walking onto the player's key and leaves the file on disk, as a run the player closed
    // would.
    private void RebindWalkingAndSave(BindingPack pack)
    {
        var settings = new PlayerSettings();
        var bindings = Loaded(pack, settings);
        using var file = new SettingsFile(PlayerFolder.At(_folder), settings);
        bindings.Rebind(Walk, ThePlayersKey);
        file.SaveAnyChange();
        file.WaitForTheSave();
    }

    // The next start over the same folder: a fresh registry, the file read into it, then the packs loaded.
    private InputBindings TheNextStart(BindingPack pack, out PlayerSettings settings)
    {
        settings = new PlayerSettings();
        using (new SettingsFile(PlayerFolder.At(_folder), settings))
        {
        }

        return Loaded(pack, settings);
    }

    // Which action one key names while it is down, null where it names none, with the key let go of again.
    private NamespacedId? WhatTheKeyNames(InputBindings bindings, Key key)
    {
        _injected.PressKey(key);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);
        var named = bindings.TryAction(key, _pump.Input, out var action) ? action : (NamespacedId?)null;
        _injected.ReleaseKey(key);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);
        return named;
    }

    // What one key does to walking over a frame, with the key let go of again so the next read starts clean.
    private ActionState WhatHappensWhile(InputBindings bindings, Key key, NamespacedId? action = null)
    {
        _injected.PressKey(key);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);
        var state = bindings.Action(action ?? Walk);
        _injected.ReleaseKey(key);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);
        return state;
    }
}
