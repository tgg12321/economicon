// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Platform;

/// <summary>
/// Whether a run is in mod-development mode: the one switch that decides whether a game composes the engine's
/// development tools over its own screens and watches its unpacked packs for an edit. A game declares it over
/// its settings registry, turns it on from its launch line (<see cref="LaunchOption"/>) or from its settings
/// screen (<see cref="TurnOn"/>), and reads <see cref="IsOn"/> once, where its program composes its host.
/// </summary>
/// <remarks>
/// A set reaches the next start and not the run that is going: the tools' packs join the load order where the
/// program composes, and a load that has already happened cannot take another pack
/// (work/m5-mod-dev-mode/questions.md, A1). The setting says so, so a settings screen tells the player the
/// same thing and a reader of <c>econ settings</c> learns it too.
/// </remarks>
public sealed class ModDevelopmentMode
{
    /// <summary>The launch option every game on this engine turns the mode on with.</summary>
    public const string LaunchOption = "--mod-development";

    // What the setting stands at. Written out rather than taken from an enum, because these are the words
    // the saved file, a settings screen and econ name the two states by.
    private const string Off = "off";
    private const string On = "on";

    private readonly PlayerSettings _settings;
    private readonly ChoiceSetting _setting;

    /// <summary>
    /// Declares the mode over <paramref name="settings"/>, off until something turns it on: a player who has
    /// never asked for it gets the game exactly as it ships.
    /// </summary>
    /// <param name="settings">The run's registry, which must not have this setting already.</param>
    /// <exception cref="ArgumentException">Something has already declared <see cref="SettingId"/>.</exception>
    public ModDevelopmentMode(PlayerSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings;
        _setting = settings.DeclareChoice(SettingId, [Off, On], Off, SettingEffect.AtTheNextStart);
    }

    /// <summary>The mode's stable identity, which a saved file, a settings screen and econ name it by.</summary>
    public static NamespacedId SettingId => new("economicon:mod-development");

    /// <summary>
    /// Whether the mode is on. Read where a program composes its host, which is before a frame has been
    /// drawn: nothing reads it per frame.
    /// </summary>
    public bool IsOn => string.Equals(_setting.Chosen, On, StringComparison.Ordinal);

    /// <summary>
    /// Turns the mode on and says when it reaches whoever reads it, which is at the next start. This is what
    /// a game's settings screen calls, and what a game's launch option does.
    /// </summary>
    /// <returns>When the new value reaches whoever reads the mode.</returns>
    public SettingEffect TurnOn() => _settings.SetChoice(SettingId, On);
}
