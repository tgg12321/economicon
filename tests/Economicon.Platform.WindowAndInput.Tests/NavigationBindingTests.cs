// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Platform.WindowAndInput.Tests;

/// <summary>
/// The keys the interface is navigated by are pack data, not code (goal.md, *Approach*, "Default keys"):
/// the engine's own pack is loaded through the one call a game's content goes through, and a data mod
/// patches, adds and removes its bindings as it would any pack's.
/// </summary>
// SDL's state is process-wide and one App may exist at a time, so this fixture never runs beside another.
[NonParallelizable]
public class NavigationBindingTests
{
    private const string Title = "Economicon navigation binding test";
    private const int Width = 320;
    private const int Height = 180;

    private static readonly NamespacedId FocusTheNext = new($"{NavigationPacks.Id}:focus-the-next");
    private static readonly NamespacedId FocusThePrevious = new($"{NavigationPacks.Id}:focus-the-previous");
    private static readonly NamespacedId MoveDown = new($"{NavigationPacks.Id}:move-down");
    private static readonly NamespacedId MoveUp = new($"{NavigationPacks.Id}:move-up");
    private static readonly NamespacedId MoveToTheLast = new($"{NavigationPacks.Id}:move-to-the-last");
    private static readonly NamespacedId MoveDownAPage = new($"{NavigationPacks.Id}:move-down-a-page");
    private static readonly NamespacedId Activate = new($"{NavigationPacks.Id}:activate");
    private static readonly NamespacedId Cancel = new($"{NavigationPacks.Id}:cancel");

    // The action the mod brings of its own, which no pack of the engine's declares.
    private static readonly NamespacedId FocusThePreviousByTheMod =
        new($"{NavigationPacks.ModId}:focus-the-previous");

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

    // Every test starts from a frame with nothing waiting and nothing left down by another test.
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

    // The pack binds the twelve moves the interface navigates by and the fourteen edits a field is typed
    // and corrected with, and nothing else: an action listed here that the interface knows nothing about is
    // a key that does nothing, which the quality scan judges from the other side.
    [Test]
    public void Load_TheEnginesInterfacePackAlone_HasNoFaultAndBindsEveryActionItOwns()
    {
        var bindings = Loaded(NavigationPacks.TheEnginesOwn);

        Assert.That(
            TheBoundActions(bindings),
            Is.EqualTo(new[]
            {
                Activate,
                Cancel,
                new NamespacedId($"{NavigationPacks.Id}:copy"),
                new NamespacedId($"{NavigationPacks.Id}:cut"),
                new NamespacedId($"{NavigationPacks.Id}:delete-back"),
                new NamespacedId($"{NavigationPacks.Id}:delete-forward"),
                new NamespacedId($"{NavigationPacks.Id}:extend-left"),
                new NamespacedId($"{NavigationPacks.Id}:extend-right"),
                new NamespacedId($"{NavigationPacks.Id}:extend-to-the-first"),
                new NamespacedId($"{NavigationPacks.Id}:extend-to-the-last"),
                new NamespacedId($"{NavigationPacks.Id}:extend-word-left"),
                new NamespacedId($"{NavigationPacks.Id}:extend-word-right"),
                FocusTheNext,
                FocusThePrevious,
                MoveDown,
                MoveDownAPage,
                new NamespacedId($"{NavigationPacks.Id}:move-left"),
                new NamespacedId($"{NavigationPacks.Id}:move-right"),
                new NamespacedId($"{NavigationPacks.Id}:move-to-the-first"),
                MoveToTheLast,
                MoveUp,
                new NamespacedId($"{NavigationPacks.Id}:move-up-a-page"),
                new NamespacedId($"{NavigationPacks.Id}:move-word-left"),
                new NamespacedId($"{NavigationPacks.Id}:move-word-right"),
                new NamespacedId($"{NavigationPacks.Id}:paste"),
                new NamespacedId($"{NavigationPacks.Id}:select-all"),
            }));
    }

    [Test]
    public void Action_TabWithTheEnginesNavigationPackLoaded_MovesTheFocusOnAndNotBack()
    {
        var bindings = Loaded(NavigationPacks.TheEnginesOwn);

        Press(Key.Tab);
        Resolve(bindings);

        Assert.Multiple(() =>
        {
            Assert.That(bindings.Action(FocusTheNext).WasPressed, Is.True);
            Assert.That(bindings.Action(FocusThePrevious).WasPressed, Is.False);
        });
    }

    /// <summary>
    /// The modifier field earning its place: Shift and Tab together move the focus back and must not also
    /// move it on, or a player holding Shift would go nowhere.
    /// </summary>
    [Test]
    public void Action_ShiftAndTabWithTheEnginesNavigationPackLoaded_MovesTheFocusBackAndNotOn()
    {
        var bindings = Loaded(NavigationPacks.TheEnginesOwn);

        Press(Key.LeftShift, Key.Tab);
        Resolve(bindings);

        Assert.Multiple(() =>
        {
            Assert.That(bindings.Action(FocusThePrevious).WasPressed, Is.True);
            Assert.That(bindings.Action(FocusTheNext).WasPressed, Is.False);
        });
    }

    [TestCase("Down", "move-down")]
    [TestCase("Up", "move-up")]
    [TestCase("Left", "move-left")]
    [TestCase("Right", "move-right")]
    [TestCase("Home", "move-to-the-first")]
    [TestCase("End", "move-to-the-last")]
    [TestCase("PageDown", "move-down-a-page")]
    [TestCase("PageUp", "move-up-a-page")]
    [TestCase("Escape", "cancel")]
    [TestCase("Return", "activate")]
    [TestCase("KeypadEnter", "activate")]
    [TestCase("Space", "activate")]
    public void Action_TheKeyTheEnginesNavigationPackBindsItTo_IsPressed(string key, string action)
    {
        var bindings = Loaded(NavigationPacks.TheEnginesOwn);

        Press(Enum.Parse<Key>(key));
        Resolve(bindings);

        Assert.That(bindings.Action(new NamespacedId($"{NavigationPacks.Id}:{action}")).WasPressed, Is.True);
    }

    /// <summary>
    /// What a player rebinding his navigation keys gets: the mod patches moving the focus on onto another
    /// key, and the key the engine's pack had it on no longer moves it.
    /// </summary>
    [Test]
    public void Action_TheKeyTheModPatchedMovingTheFocusOnOnto_MovesItWhereTheKeyItReplacedNoLongerDoes()
    {
        var bindings = Loaded(NavigationPacks.TheEnginesOwn, NavigationPacks.TheMod);

        Press(NavigationPacks.TheModsFocusKey);
        Resolve(bindings);
        var onTheModsKey = bindings.Action(FocusTheNext);

        Release(NavigationPacks.TheModsFocusKey);
        Press(Key.Tab);
        Resolve(bindings);
        var onTheKeyItReplaced = bindings.Action(FocusTheNext);

        Assert.Multiple(() =>
        {
            Assert.That(onTheModsKey.WasPressed, Is.True, "the key the mod moved it to");
            Assert.That(onTheKeyItReplaced.WasPressed, Is.False, "the key the engine's pack had it on");
            Assert.That(onTheKeyItReplaced.IsHeld, Is.False);

            // The key really was down in that frame, so the action is off because the mod moved it away.
            Assert.That(_pump.Input.IsKeyHeld(Key.Tab), Is.True);
        });
    }

    [Test]
    public void Action_TheBindingTheModAdded_IsOnTheKeyAndModifierTheModNamed()
    {
        var bindings = Loaded(NavigationPacks.TheEnginesOwn, NavigationPacks.TheMod);

        Press(Key.LeftShift, NavigationPacks.TheModsFocusKey);
        Resolve(bindings);

        Assert.Multiple(() =>
        {
            Assert.That(bindings.Action(FocusThePreviousByTheMod).WasPressed, Is.True);
            Assert.That(bindings.Action(FocusTheNext).WasPressed, Is.False, "the longer match took the key");
        });
    }

    [Test]
    public void Action_TheBindingTheModRemoved_IsOffOnThatKeyAndStillOnTheOtherKeyBoundToIt()
    {
        var bindings = Loaded(NavigationPacks.TheEnginesOwn, NavigationPacks.TheMod);

        Press(Key.Space);
        Resolve(bindings);
        var onTheKeyTheModTookAway = bindings.Action(Activate);
        var theKeyWasReallyDown = _pump.Input.IsKeyHeld(Key.Space);

        Release(Key.Space);
        Press(Key.Return);
        Resolve(bindings);
        var onTheKeyTheModLeftAlone = bindings.Action(Activate);

        Assert.Multiple(() =>
        {
            Assert.That(onTheKeyTheModTookAway.WasPressed, Is.False);
            Assert.That(theKeyWasReallyDown, Is.True, "so the action is off because the mod took it away");
            Assert.That(onTheKeyTheModLeftAlone.WasPressed, Is.True);
        });
    }

    [Test]
    public void Load_TheModAfterTheEnginesNavigationPack_LeavesEveryBindingItDidNotName()
    {
        var bindings = Loaded(NavigationPacks.TheEnginesOwn, NavigationPacks.TheMod);

        Press(Key.PageDown);
        Resolve(bindings);

        Assert.That(bindings.Action(MoveDownAPage).WasPressed, Is.True);
    }

    /// <summary>
    /// What an agent with no window reads of a frame of navigation: the input JSON names the actions the
    /// keys fired, so the pack's defaults can be checked without anyone looking at a screen.
    /// </summary>
    [Test]
    public void Json_OfAFrameWithShiftAndTabHeld_NamesMovingTheFocusBackAndNotMovingItOn()
    {
        var bindings = Loaded(NavigationPacks.TheEnginesOwn);

        Press(Key.LeftShift, Key.Tab);
        Resolve(bindings);

        var line = Json(bindings);

        // The line is what an agent with no window reads, so the run prints the one it asserted on.
        TestContext.Out.WriteLine(line);
        using var state = JsonDocument.Parse(line);
        Assert.That(IdsOfTheActionsIn(state), Is.EqualTo(new[] { $"{NavigationPacks.Id}:focus-the-previous" }));
    }

    private static string[] IdsOfTheActionsIn(JsonDocument state) =>
    [
        .. state.RootElement.GetProperty("actions").EnumerateArray()
            .Select(action => action.GetProperty("id").GetString() ?? ""),
    ];

    private string Json(InputBindings bindings)
    {
        using var output = new MemoryStream();
        InputStateJson.Write(_pump.Input, bindings, output);
        return Encoding.UTF8.GetString(output.ToArray());
    }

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

    private void Press(params Key[] keys)
    {
        foreach (var key in keys)
        {
            _injected.PressKey(key);
        }
    }

    private void Release(Key key) => _injected.ReleaseKey(key);

    private void Resolve(InputBindings bindings)
    {
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);
    }
}
