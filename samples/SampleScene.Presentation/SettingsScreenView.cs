// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Globalization;
using Economicon.Core;
using Economicon.Platform;
using Economicon.UI;

namespace SampleScene.Presentation;

/// <summary>
/// What the example settings screen reads and gives: the engine's three player settings as the text a widget
/// of the layout shows, and one command per choice a click can make. A game writes this much beside its own
/// options screen and no more - the widgets, their sizes and the options they offer are in the layout file
/// (<c>samples/SettingsScreenPack</c>).
/// </summary>
/// <remarks>
/// No setting is held here: a command sets the registry and the next frame reads back what is in force, so a
/// change made anywhere else - <c>econ settings set</c>, the control API, another screen - shows on this
/// screen as surely as one made by a click.
/// </remarks>
[ViewModel]
public sealed partial class SettingsScreenView
{
    private readonly PlayerSettings _settings;
    private readonly EngineSettings _engine;

    // The options of each choice setting, as the registry declared them: read once, so a click names an
    // option without asking the registry for its whole list again and no frame allocates for them.
    private readonly ImmutableArray<string> _modes;
    private readonly ImmutableArray<string> _displays;

    // The scale the text below was last written from. Nothing is in force at zero - the setting's lowest is
    // well above it - so the first frame writes the text whatever the player's scale is.
    private int _shownScale;

    /// <summary>
    /// Reads the engine's settings over <paramref name="settings"/>, which is the registry
    /// <paramref name="engine"/> declared them in.
    /// </summary>
    /// <param name="settings">The run's registry, which a click sets.</param>
    /// <param name="engine">The engine's own settings over that registry, which a frame reads.</param>
    /// <exception cref="ArgumentNullException">Either is null.</exception>
    /// <exception cref="ArgumentException">
    /// The registry has no window mode or no display setting. A process with no screen of its own declares
    /// the window mode and the interface scale and no display
    /// (<see cref="EngineSettings.DeclareWhereThereIsNoScreen"/>), and has no display for a player to pick.
    /// </exception>
    public SettingsScreenView(PlayerSettings settings, EngineSettings engine)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(engine);
        _settings = settings;
        _engine = engine;
        var declared = settings.List();
        _modes = OptionsOf(declared, EngineSettings.WindowModeId);
        _displays = OptionsOf(declared, EngineSettings.DisplayId);
        ShowWhatIsInForce();
    }

    /// <summary>The window mode in force, as the setting's own option names it.</summary>
    [Bound]
    public partial string WindowModeInForce { get; set; }

    /// <summary>
    /// The display the window is on, as the setting's own option names it: the screen's name and where it
    /// sits. The name alone would not tell two identical monitors apart, and the option is what the saved
    /// file holds, so what a reader of this screen sees is what the setting holds.
    /// </summary>
    [Bound]
    public partial string DisplayInForce { get; set; }

    /// <summary>How large the interface is, as the percentage the player chose.</summary>
    [Bound]
    public partial string InterfaceScaleInForce { get; set; }

    /// <summary>Puts the window in a window of its own.</summary>
    [Bound]
    public void ChooseWindowed() => Choose(WindowMode.Windowed);

    /// <summary>Puts the window over the whole display, with no border and no mode change.</summary>
    [Bound]
    public void ChooseBorderlessFullscreen() => Choose(WindowMode.BorderlessFullscreen);

    /// <summary>Puts the window at the largest size the display's desktop leaves it.</summary>
    [Bound]
    public void ChooseMaximized() => Choose(WindowMode.Maximized);

    /// <summary>
    /// Moves the window to the next of the system's displays, and round to the first from the last. The
    /// options of this setting are the screens the machine has, which no layout file could name.
    /// </summary>
    [Bound]
    public void ShowOnTheNextDisplay()
    {
        var at = _displays.IndexOf(_engine.Display.Id, StringComparer.Ordinal);
        _settings.SetChoice(EngineSettings.DisplayId, _displays[(at + 1) % _displays.Length]);
    }

    /// <summary>
    /// Writes what each setting is in force at into the text the screen's widgets show. A text whose setting
    /// has not moved is left exactly as it was, so the widget showing it is not laid out again. Called at the
    /// top of every frame, and allocates nothing on a frame where nothing moved.
    /// </summary>
    public void ShowWhatIsInForce()
    {
        WindowModeInForce = _modes[(int)_engine.Mode];
        DisplayInForce = _engine.Display.Id;

        // The only one of the three that has to be formatted, so it is the only one read before it is shown:
        // the other two are strings the registry already holds.
        var scale = _engine.InterfaceScalePercent;
        if (scale != _shownScale)
        {
            _shownScale = scale;
            InterfaceScaleInForce = scale.ToString(CultureInfo.InvariantCulture);
        }
    }

    /// <summary>
    /// Sets the interface scale to <paramref name="percent"/>, and leaves it as it stands where the setting
    /// does not hold that number or already holds it. A layout file writes the range of the field a player
    /// types a scale into, and a mod may write a wider range than the engine declared the setting with; a
    /// frame is no place to be refused by the registry.
    /// </summary>
    /// <returns>Whether the setting was set.</returns>
    public bool ScaleTheInterface(long percent)
    {
        if (percent is < EngineSettings.SmallestInterfaceScale or > EngineSettings.LargestInterfaceScale
            || percent == _engine.InterfaceScalePercent)
        {
            return false;
        }

        _settings.SetWhole(EngineSettings.InterfaceScaleId, percent);
        return true;
    }

    private static ImmutableArray<string> OptionsOf(
        ImmutableArray<DeclaredSetting> declared, NamespacedId setting)
    {
        foreach (var each in declared)
        {
            if (each.Id == setting)
            {
                return each.Options;
            }
        }

        throw new ArgumentException(
            $"Nothing has declared the player setting '{setting}', so this screen has no options to offer for "
                + "it.",
            nameof(declared));
    }

    private void Choose(WindowMode mode) =>
        _settings.SetChoice(EngineSettings.WindowModeId, _modes[(int)mode]);
}
