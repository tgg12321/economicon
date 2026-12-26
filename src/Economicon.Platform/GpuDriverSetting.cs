// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Platform;

/// <summary>
/// The player's choice of graphics driver, declared over the run's own settings registry: one of the drivers
/// this system offers, or the system's own pick, which is what a player who has chosen nothing stands at
/// (work/gpu-driver-choice/goal.md). A game declares it over <see cref="App.GpuDrivers"/> before it builds a
/// host and hands <see cref="Chosen"/> to the host as its chosen GPU driver.
/// </summary>
/// <remarks>
/// It stands apart from <see cref="EngineSettings"/>, which declares the engine's other settings, because
/// those are declared over the displays a host already has and this one has to be in hand before the host
/// exists: SDL takes the driver when the GPU device is created. That is also why a set to it only reaches the
/// device at the next start.
/// </remarks>
public sealed class GpuDriverSetting
{
    /// <summary>
    /// The option a player who chose no driver of their own stands at: the engine's own order for this
    /// platform, Direct3D 12 before Vulkan on Windows, and SDL's own pick everywhere else. No driver SDL names
    /// may collide with it, which a test holds.
    /// </summary>
    public const string TheSystemsOwnPick = "automatic";

    private readonly ChoiceSetting _setting;

    private GpuDriverSetting(ChoiceSetting setting) => _setting = setting;

    /// <summary>The setting's stable identity, <c>pack:name</c>.</summary>
    public static NamespacedId Id => new("economicon:gpu-driver");

    /// <summary>
    /// Declares the choice over <paramref name="settings"/>: the system's own pick, then one option for each
    /// of <paramref name="drivers"/>. The player's settings file is read after this and never before it, as
    /// it is for every other setting, so a saved choice is in the setting by the time <see cref="Chosen"/> is
    /// read.
    /// </summary>
    /// <param name="settings">The run's registry, which must not have this setting already.</param>
    /// <param name="drivers">
    /// The drivers the player may choose between, from <see cref="App.GpuDrivers"/>, which SDL answers with no
    /// App and no device running. A tool that cannot load SDL at all passes none, and the choice then stands
    /// alone at the system's own pick rather than keeping the player from reading their settings.
    /// </param>
    /// <exception cref="ArgumentNullException">Either argument is null.</exception>
    /// <exception cref="ArgumentException">Something already declared this ID.</exception>
    public static GpuDriverSetting Declare(PlayerSettings settings, IReadOnlyList<string> drivers)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(drivers);
        return new GpuDriverSetting(
            settings.DeclareChoice(
                Id, [TheSystemsOwnPick, .. drivers], TheSystemsOwnPick, SettingEffect.AtTheNextStart));
    }

    /// <summary>
    /// The driver to hand a host: SDL's name for the one the player chose, or null where they left the pick
    /// to the system. A choice this system cannot start still falls back, so what this answers is what the
    /// start-up asks SDL for first and not what the device ends up on.
    /// </summary>
    public string? Chosen => string.Equals(_setting.Chosen, TheSystemsOwnPick, StringComparison.Ordinal)
        ? null
        : _setting.Chosen;
}
