// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Platform;
using Economicon.UI;

namespace IdleGame.Presentation;

/// <summary>
/// What the settings screen reads and what its buttons give: the window size and mode, how large the
/// interface is, and the key one of the game's own actions answers to. None of it is held here - a command
/// sets the registry or the binding table and the next frame reads back what is in force - so a change made
/// anywhere else, by <c>econ settings set</c> or over the control API, shows on the screen as surely as one
/// a click made (work/m7-idle-game/plan.json, T8).
/// </summary>
public sealed partial class GameReadings
{
    /// <summary>
    /// What a setting's change says about when it acts, as the engine's own two effects. Machine names, as
    /// the window mode's own options are, so a pack words them and the screen shows the pack's wording.
    /// </summary>
    private const string ActsAtOnce = "at-once";

    private const string ActsAtTheNextStart = "at-the-next-start";

    /// <summary>The key a player's choice of key starts from, and how many letters there are to cycle.</summary>
    private const Key FirstLetter = Key.A;

    private const int Letters = Key.Z - Key.A + 1;

    private PlayerChoices? _choices;
    private InputBindings? _bindings;

    // Which of the actions the load bound the screen is showing, among the actions the binding table holds.
    // A load whose packs bind nothing to a key leaves this on an action the table has not, which the
    // readings below answer as no action at all rather than reaching past the table.
    private int _rebinding;

    // What the texts below were last written from, so a frame where nothing moved writes nothing and
    // allocates nothing. Nothing is in force at zero: the scale's lowest is well above it and Unknown is no
    // key the engine names.
    private int _scaleShown;
    private int _actionShown = -1;
    private Key _keyShown = Key.Unknown;

    /// <summary>The size the window opens at, as the setting's own option names it.</summary>
    [Bound]
    public partial string WindowSizeInForce { get; set; }

    /// <summary>The mode the window runs in, as the setting's own option names it.</summary>
    [Bound]
    public partial string WindowModeInForce { get; set; }

    /// <summary>How large the player wants the interface, as the percentage they chose.</summary>
    [Bound]
    public partial string InterfaceScaleInForce { get; set; }

    /// <summary>
    /// The action whose key the screen is showing, named <c>pack:name</c>. It is the ID and not a wording
    /// because which actions there are is the packs' to say: a mod that binds a key to an action of its own
    /// is shown here with nothing added to this game's wordings.
    /// </summary>
    [Bound]
    public partial string ActionInForce { get; set; }

    /// <summary>The key that action answers to, under the name the engine gives it.</summary>
    [Bound]
    public partial string KeyInForce { get; set; }

    /// <summary>
    /// When the last change a player made acts: at once, or not until the game is started again. Empty
    /// until a player has changed something, so a screen just opened says nothing about a change nobody made.
    /// </summary>
    [Bound]
    public partial string WhenTheChangeActs { get; set; }

    /// <summary>
    /// Says what the settings screen changes, which a program does once, after its host's bindings have been
    /// loaded. Nothing of the screen answers until this is called: the registry and the binding table are the
    /// program's to open, and the view model reads them rather than holding settings of its own.
    /// </summary>
    /// <param name="choices">What the player chose about the program, over the run's own registry.</param>
    /// <param name="bindings">The host's binding table, which a rebinding is laid over and kept in.</param>
    /// <exception cref="ArgumentNullException">Either argument is null.</exception>
    public void ChangesSettingsWith(PlayerChoices choices, InputBindings bindings)
    {
        ArgumentNullException.ThrowIfNull(choices);
        ArgumentNullException.ThrowIfNull(bindings);
        _choices = choices;
        _bindings = bindings;
        _rebinding = TheNextActionOnAKey(bindings, from: -1);
        this.ShowWhatIsInForce();
    }

    /// <summary>Opens the window at the next size the game offers, which only a start can act on.</summary>
    [Bound]
    public void ChooseTheNextWindowSize() => this.ShowWhenItActs(TheChoices.ChooseTheNextWindowSize());

    /// <summary>Puts the window in the next mode the engine declares.</summary>
    [Bound]
    public void ChooseTheNextWindowMode() => this.ShowWhenItActs(TheChoices.ChooseTheNextWindowMode());

    /// <summary>
    /// Shows the key of the next action the loaded packs bound one to, and round to the first from the last.
    /// Which actions there are is the packs' to say, so the screen walks the binding table rather than a list
    /// written in this game's code: a mod that binds a key to an action of its own is reached here.
    /// </summary>
    [Bound]
    public void ShowTheNextAction() => _rebinding = TheNextActionOnAKey(TheBindings, _rebinding);

    /// <summary>
    /// Moves the action on view onto the next letter key, and round from Z to A. The engine names every key
    /// a keyboard has, and no widget takes a key press as a value, so a player picks from the letters rather
    /// than pressing the key they want (work/m7-idle-game/questions.md).
    /// </summary>
    [Bound]
    public void UseTheNextKey()
    {
        if (this.TheActionOnView() is not { } action)
        {
            return;
        }

        var next = TheBindings.TryKey(action, out var key) && key is >= FirstLetter and <= Key.Z
            ? FirstLetter + (((int)key - (int)FirstLetter + 1) % Letters)
            : FirstLetter;
        TheBindings.Rebind(action, next);
        this.ShowWhenItActs(SettingEffect.AtOnce);
    }

    /// <summary>
    /// Forgets the player's own key for the action on view, so the key the packs bound it to acts again.
    /// </summary>
    [Bound]
    public void PutTheKeyBack()
    {
        if (this.TheActionOnView() is { } action && TheBindings.ResetBinding(action))
        {
            this.ShowWhenItActs(SettingEffect.AtOnce);
        }
    }

    /// <summary>
    /// Writes what each setting is in force at into the texts the screen's widgets show, and answers nothing:
    /// a text whose setting has not moved is left exactly as it was, so the widget showing it is not laid out
    /// again. Called at the top of every frame of the screen, and allocates nothing on a frame where nothing
    /// moved. A run whose program never said what the screen changes has nothing to show and shows nothing.
    /// </summary>
    public void ShowWhatIsInForce()
    {
        if (_choices is not { } choices)
        {
            return;
        }

        this.WindowSizeInForce = choices.WindowSizeInForce;
        this.WindowModeInForce = choices.WindowModeInForce;

        // The two that have to be formatted are the two read before they are shown: the others are strings
        // the registry and the engine already hold.
        var scale = choices.Engine.InterfaceScalePercent;
        if (scale != _scaleShown)
        {
            _scaleShown = scale;
            this.InterfaceScaleInForce = scale.ToString(CultureInfo.InvariantCulture);
        }

        // Both are compared, because two actions may answer to one key: a mod that binds its own action to
        // a key this game's pack already uses would otherwise leave the action on view behind.
        var action = this.TheActionOnView();
        var key = action is { } named && TheBindings.TryKey(named, out var bound) ? bound : Key.Unknown;
        if (key != _keyShown || _rebinding != _actionShown)
        {
            _keyShown = key;
            _actionShown = _rebinding;
            this.ActionInForce = action?.ToString() ?? string.Empty;
            this.KeyInForce = key == Key.Unknown ? string.Empty : key.ToString();
        }
    }

    /// <summary>
    /// Sets the interface scale to the percentage a player typed into the screen's own field, and says
    /// whether the setting took it. Called on the frame that found the field changed, as the engine's own
    /// example settings screen does.
    /// </summary>
    public bool ScaleTheInterface(long percent)
    {
        if (TheChoices.ScaleTheInterface(percent) is not { } effect)
        {
            return false;
        }

        this.ShowWhenItActs(effect);
        return true;
    }

    private PlayerChoices TheChoices => _choices ?? throw new InvalidOperationException(
        "The settings screen changes nothing until a program says what it changes; call ChangesSettingsWith "
        + "first.");

    private InputBindings TheBindings => _bindings ?? throw new InvalidOperationException(
        "The settings screen rebinds nothing until a program hands it the host's bindings; call "
        + "ChangesSettingsWith first.");

    // The action whose key is on view, or nothing where the loaded packs bound no action to a key.
    private NamespacedId? TheActionOnView() =>
        _bindings is { } bindings && (uint)_rebinding < (uint)bindings.ActionCount
            ? bindings.ActionAt(_rebinding)
            : null;

    // The next action after 'from' that a key answers to, wrapping, or a place past the last action where
    // the load bound no key at all. Walked rather than gathered, so a rebinding that changes which actions
    // are on a key is seen at once and nothing is kept to go stale.
    private static int TheNextActionOnAKey(InputBindings bindings, int from)
    {
        var actions = bindings.ActionCount;
        var after = (uint)from < (uint)actions ? from : -1;
        for (var step = 1; step <= actions; step++)
        {
            var at = (after + step) % actions;
            if (bindings.TryKey(bindings.ActionAt(at), out _))
            {
                return at;
            }
        }

        return actions;
    }

    private void ShowWhenItActs(SettingEffect effect) =>
        this.WhenTheChangeActs = effect == SettingEffect.AtOnce ? ActsAtOnce : ActsAtTheNextStart;
}
