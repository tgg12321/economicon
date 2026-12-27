// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Globalization;
using Economicon.Core;
using Economicon.Platform;

namespace IdleGame.Presentation;

/// <summary>
/// What the player chose about the program itself, declared over the run's own settings registry: the
/// engine's window mode, interface scale and graphics driver, and the size the game's window opens at, which
/// is the game's own setting because the engine declares none
/// (work/m7-idle-game/goal.md, <i>Settings survive a restart</i>).
/// A second start over the same player folder reads them all back before anything is drawn.
/// </summary>
/// <remarks>
/// Nothing here is held outside the registry: a command sets the registry and the next read answers what is
/// in force, so a change made anywhere else - <c>econ settings set</c>, the control API, a mod - shows on the
/// game's own screen as surely as one a player made. The game draws into no window of a player's choosing,
/// so the display setting is left undeclared and the player's saved choice of screen is written back
/// untouched (<see cref="EngineSettings.WhereThereIsNoScreen"/>).
/// </remarks>
public sealed class PlayerChoices
{
    private readonly PlayerSettings _settings;
    private readonly ChoiceSetting _windowSize;
    private readonly GpuDriverSetting _gpuDriver;
    private readonly ImmutableArray<string> _modes;

    /// <summary>
    /// Declares the game's settings over <paramref name="settings"/>, which must hold none of them yet. The
    /// file is read after this and never before it: a setting declared after the file was read would be
    /// written twice (work/window-settings/summary.md, T10).
    /// </summary>
    /// <param name="settings">The registry the settings are declared over.</param>
    /// <param name="gpuDrivers">
    /// The graphics drivers this machine offers, which the program reads before it builds a host and hands
    /// over: a game offers a player the drivers it has, and nothing here goes looking for them
    /// (work/gpu-driver-choice/questions.md, A4).
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="settings"/> is null.</exception>
    /// <exception cref="ArgumentException">Something has already declared one of these IDs.</exception>
    public PlayerChoices(PlayerSettings settings, ImmutableArray<string> gpuDrivers)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings;
        this.Engine = EngineSettings.WhereThereIsNoScreen(settings);
        _gpuDriver = GpuDriverSetting.Declare(settings, gpuDrivers);

        // The sizes the game offers, smallest first, as the saved file names them: three ordinary desktop
        // sizes, the last of which is both the default and what the frame budget is stated at
        // (work/m7-idle-game/goal.md, Performance). Held by the setting itself rather than beside it, so
        // this assembly keeps no static of its own (.claude/rules/determinism.md, no static mutable state).
        ImmutableArray<string> sizes = ["1280x720", "1920x1080", "2560x1440"];
        _windowSize = settings.DeclareChoice(
            WindowSizeId, sizes, sizes[^1], SettingEffect.AtTheNextStart);
        _modes = ModeOptionsOf(settings);
    }

    /// <summary>The size the game's window opens at, which only a start can act on.</summary>
    public static NamespacedId WindowSizeId => new("idle:window-size");

    /// <summary>The engine's own settings over this registry: the window mode and the interface scale.</summary>
    public EngineSettings Engine { get; }

    /// <summary>
    /// The graphics driver to hand the host, which is the one the player chose or nothing at all where they
    /// left the pick to the system. Only a start can act on it, so a run reads it once, before the host.
    /// </summary>
    public string? GpuDriver => _gpuDriver.Chosen;

    /// <summary>
    /// The registry these were declared over, which is what the player's own file is read into and written
    /// from and what a rebinding is kept in.
    /// </summary>
    public PlayerSettings Settings => _settings;

    /// <summary>The sizes a player may open the window at, as the setting's own options name them.</summary>
    public ImmutableArray<string> WindowSizes => _windowSize.Options;

    /// <summary>The size in force, as the setting's own option names it.</summary>
    public string WindowSizeInForce => _windowSize.Chosen;

    /// <summary>The window mode in force, as the setting's own option names it.</summary>
    public string WindowModeInForce => _modes[(int)this.Engine.Mode];

    /// <summary>
    /// The size in force as a width and a height in pixels. The options are the game's own, so one of them
    /// is always a size; a file holding anything else has already fallen back to the default by the time the
    /// registry answers (<see cref="SettingsFile"/>).
    /// </summary>
    public (int Width, int Height) WindowSize => SizeOf(_windowSize.Chosen);

    /// <summary>
    /// Moves the window to the next size the game offers, and round to the first from the last, and says
    /// when the change acts. The options are a list a layout file could not name, so the screen moves on by
    /// one rather than picking from names written in the pack, as the engine's own example screen does for
    /// the display.
    /// </summary>
    public SettingEffect ChooseTheNextWindowSize() =>
        _settings.SetChoice(
            WindowSizeId,
            _windowSize.Options[(_windowSize.ChosenIndex + 1) % _windowSize.Options.Length]);

    /// <summary>Moves the window to the next mode the engine declares, and round, and says when it acts.</summary>
    public SettingEffect ChooseTheNextWindowMode() =>
        _settings.SetChoice(
            EngineSettings.WindowModeId, _modes[((int)this.Engine.Mode + 1) % _modes.Length]);

    /// <summary>
    /// Sets the interface scale to <paramref name="percent"/> and says when the change acts, or gives
    /// nothing where the setting does not hold that number or already holds it. A layout file writes the
    /// range of the field a player types a scale into, and a mod may write a wider range than the engine
    /// declared the setting with; a frame is no place to be refused by the registry.
    /// </summary>
    public SettingEffect? ScaleTheInterface(long percent)
    {
        if (percent is < EngineSettings.SmallestInterfaceScale or > EngineSettings.LargestInterfaceScale
            || percent == this.Engine.InterfaceScalePercent)
        {
            return null;
        }

        return _settings.SetWhole(EngineSettings.InterfaceScaleId, percent);
    }

    // The mode options as the registry declared them, read once so a change names one without asking the
    // registry for its whole list again and no frame allocates for them.
    private static ImmutableArray<string> ModeOptionsOf(PlayerSettings settings)
    {
        foreach (var declared in settings.List())
        {
            if (declared.Id == EngineSettings.WindowModeId)
            {
                return declared.Options;
            }
        }

        throw new ArgumentException(
            $"Nothing declared the player setting '{EngineSettings.WindowModeId}', so the game has no window "
                + "modes to offer.",
            nameof(settings));
    }

    private static (int Width, int Height) SizeOf(string option)
    {
        var across = option.IndexOf('x', StringComparison.Ordinal);
        return (
            int.Parse(option.AsSpan(0, across), CultureInfo.InvariantCulture),
            int.Parse(option.AsSpan(across + 1), CultureInfo.InvariantCulture));
    }
}
