// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Core;

namespace Economicon.Platform;

/// <summary>
/// The player settings the engine declares for itself: which window mode the game runs in, which display it
/// runs on, and how much larger or smaller the player wants the interface. A game declares these by handing
/// its registry here, and the host applies a change to them on the next frame
/// (work/window-settings/goal.md, *Settings are declared*).
/// </summary>
/// <remarks>
/// The settings are set on the thread that runs the frames, which is the thread that owns the window: that
/// is the thread <see cref="ApplyAnyChange"/> puts a change into force on, and a window may only be changed
/// from the thread that made it.
/// </remarks>
public sealed class EngineSettings
{
    /// <summary>The smallest and largest the player may scale the interface, as a percentage.</summary>
    /// <remarks>
    /// Each end is where the player's multiplier cancels the display's: half on a 4K display reporting 2
    /// gives the 1920x1080 screen the layout is built for, and three times on a 1080p display leaves one
    /// 305-unit sidebar taking 915 of the window's 1920 pixels, so a second panel barely fits beside it.
    /// </remarks>
    public const int SmallestInterfaceScale = 50;

    /// <inheritdoc cref="SmallestInterfaceScale"/>
    public const int LargestInterfaceScale = 300;

    /// <summary>The scale of a player who has asked for no change, as a percentage.</summary>
    public const int InterfaceScaleWhenUnchanged = 100;

    private readonly ChoiceSetting _mode;
    private readonly WholeSetting _interfaceScale;
    private readonly Display[] _displays;

    // Null where the run has no screen to offer: such a run declares the display setting on purpose not at
    // all, so a player's saved choice of screen is kept as it stands (see WhereThereIsNoScreen).
    private readonly ChoiceSetting? _display;

    // What the window was last put in and on. A change is the difference between these and what the player
    // has now, so a frame that changed nothing asks the system for nothing.
    private int _modeInForce;
    private int _displayInForce;

    /// <summary>
    /// Declares the engine's settings in <paramref name="settings"/>, with the display the window opens on
    /// chosen from <paramref name="displays"/>.
    /// </summary>
    /// <param name="settings">The run's registry, which must not have these settings already.</param>
    /// <param name="displays">
    /// The displays the system lists, from <see cref="App.ListDisplays"/>. The first is the default: a saved
    /// choice of a display that has gone away is not one of the options, so the file falls back to it.
    /// </param>
    /// <exception cref="ArgumentException">
    /// <paramref name="displays"/> is empty, or something has already declared one of these IDs.
    /// </exception>
    public EngineSettings(PlayerSettings settings, IReadOnlyList<Display> displays)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(displays);
        if (displays.Count == 0)
        {
            throw new ArgumentException(
                "The system lists no display, so there is none for a window to open on.", nameof(displays));
        }

        (_mode, _interfaceScale) = DeclareTheWindowAndTheInterface(settings);
        _displays = [.. displays];
        _display = settings.DeclareChoice(
            DisplayId, [.. _displays.Select(display => display.Id)], _displays[0].Id);
    }

    // A run with no screen: the two settings a window is not needed for, and no display at all.
    private EngineSettings(PlayerSettings settings)
    {
        (_mode, _interfaceScale) = DeclareTheWindowAndTheInterface(settings);
        _displays = [];
    }

    /// <summary>
    /// Declares the engine's settings a window is not needed to hold - the window mode and the interface
    /// scale - into <paramref name="settings"/>, for a run that has no screen to offer: <c>econ</c>, a served
    /// run and a game drawing offscreen. The display is left undeclared on purpose, so a player's saved
    /// choice of screen is kept as it stands and written back untouched rather than falling back to a
    /// stand-in a screenless process made up (work/window-settings/goal.md, *Agents can see and set them*).
    /// Reading <see cref="Display"/> of what comes back is refused for that reason; the mode and the scale
    /// are read as any other run reads them, which is what carries the player's interface scale onto the
    /// frames of a game that draws into no window (work/m7-idle-game/plan.json, T8).
    /// </summary>
    /// <param name="settings">The run's registry, which must not have these settings already.</param>
    /// <exception cref="ArgumentException">Something has already declared one of these IDs.</exception>
    public static EngineSettings WhereThereIsNoScreen(PlayerSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new EngineSettings(settings);
    }

    /// <summary>How the window fills the screen: windowed, borderless fullscreen or maximized.</summary>
    public static NamespacedId WindowModeId => new("economicon:window-mode");

    /// <summary>Which of the system's displays the window runs on.</summary>
    public static NamespacedId DisplayId => new("economicon:display");

    /// <summary>How large the player wants the interface, as a percentage of what the display gives.</summary>
    public static NamespacedId InterfaceScaleId => new("economicon:interface-scale");

    /// <summary>The mode the player has the window in. Reading it costs nothing on a frame.</summary>
    public WindowMode Mode => (WindowMode)_mode.ChosenIndex;

    /// <summary>The display the player has the window on. Reading it costs nothing on a frame.</summary>
    /// <exception cref="InvalidOperationException">
    /// This run has no screen to offer, so nothing declared the display setting
    /// (<see cref="WhereThereIsNoScreen"/>).
    /// </exception>
    public Display Display => _display is null
        ? throw new InvalidOperationException(
            "This run has no screen of its own, so nothing declared the display setting and there is no "
            + "display to answer. Declare the engine's settings over the displays the system lists to get one.")
        : _displays[_display.ChosenIndex];

    /// <summary>
    /// How large the player wants the interface, as a percentage: what a layout multiplies the display's own
    /// scale by. Reading it costs nothing on a frame.
    /// </summary>
    public int InterfaceScalePercent => (int)_interfaceScale.Value;

    /// <summary>
    /// Puts any change to the window mode or the display into force on <paramref name="window"/>, and says
    /// whether there was one. Called at the top of a frame, so the picture that frame draws is already of
    /// the window's new size.
    /// </summary>
    /// <param name="window">The window the run draws into, owned by the calling thread.</param>
    /// <returns>Whether the window was asked for anything.</returns>
    /// <exception cref="PlatformException">SDL would not take the window in or out of fullscreen.</exception>
    public bool ApplyAnyChange(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);

        var applied = false;

        // The display first: a fullscreen window fills whichever display it is on, so a player who changes
        // both at once gets the mode he asked for on the display he asked for.
        if (_display is not null && _display.ChosenIndex != _displayInForce)
        {
            _displayInForce = _display.ChosenIndex;
            window.MoveTo(_displays[_displayInForce]);
            applied = true;
        }

        if (_mode.ChosenIndex != _modeInForce)
        {
            _modeInForce = _mode.ChosenIndex;
            window.ChangeTo((WindowMode)_modeInForce);
            applied = true;
        }

        return applied;
    }

    // The two settings every caller declares the same way, whether it has a screen or not: one place, so a
    // screenless tool cannot drift from what a window gets.
    private static (ChoiceSetting Mode, WholeSetting InterfaceScale) DeclareTheWindowAndTheInterface(
        PlayerSettings settings)
    {
        // The three modes as the saved file and every command name them, in the order WindowMode declares
        // them, so the option a choice setting holds is the mode itself and no name is compared on a frame.
        ImmutableArray<string> modes = ["windowed", "borderless-fullscreen", "maximized"];

        return (
            settings.DeclareChoice(WindowModeId, modes, modes[(int)WindowMode.Windowed]),
            settings.DeclareWhole(
                InterfaceScaleId, SmallestInterfaceScale, LargestInterfaceScale, InterfaceScaleWhenUnchanged));
    }
}
