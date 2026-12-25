// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Platform;
using Microsoft.Extensions.Logging;

namespace Economicon.Host;

/// <summary>
/// The player's own settings on the frame path: a change to the window reaches the system at the top of a
/// frame, so the picture that frame draws is already of the window's new size, and the change is handed to
/// the file to be written off this thread (work/window-settings/goal.md, *Settings are declared*).
/// </summary>
public sealed partial class GameHost
{
    private EngineSettings? _playerSettings;
    private SettingsFile? _settingsFile;

    /// <summary>
    /// Takes the player's settings between frames. From the next frame on, a change to the window mode or
    /// the display is in force before anything is drawn, every view reads the player's interface scale, and
    /// a change of any kind is handed to <paramref name="file"/> to be written on its own thread. A host
    /// drawing offscreen has no window to put in a mode or on a display; the interface scale still reaches
    /// its views.
    /// </summary>
    /// <param name="settings">The engine's own settings, declared over the run's registry.</param>
    /// <param name="file">
    /// Where a change is written, if anywhere. A host given none puts changes into force but saves nothing,
    /// which is what a test and a tool that never outlives its run want.
    /// </param>
    public void UsePlayerSettings(EngineSettings settings, SettingsFile? file = null)
    {
        RequireOwner();
        ArgumentNullException.ThrowIfNull(settings);
        _playerSettings = settings;
        _settingsFile = file;
    }

    /// <summary>
    /// The displays the system lists now: what a game declares its display setting over
    /// (<see cref="EngineSettings"/>). Read when a window opens or a settings screen is drawn, never on a
    /// frame, so the list is a fresh one each time rather than one kept and refreshed.
    /// </summary>
    public Display[] ListDisplays()
    {
        RequireOwner();
        return _app.ListDisplays();
    }

    // Window units and pixels differ on a scaled display: a window reports both, and an offscreen target has
    // no window, so its units are its pixels at the display scale the host was told, which is the size a
    // window on such a display would report.
    private (int Width, int Height) WindowUnitSize =>
        _window is not null
            ? (_window.Width, _window.Height)
            : (AtLeastOneUnit(_offscreen!.Width), AtLeastOneUnit(_offscreen.Height));

    private int AtLeastOneUnit(int pixels) => Math.Max(1, (int)MathF.Round(pixels / DisplayScale));

    private int InterfaceScalePercent =>
        _playerSettings?.InterfaceScalePercent ?? EngineSettings.InterfaceScaleWhenUnchanged;

    private void PutAnyPlayerSettingChangeIntoForce()
    {
        if (_playerSettings is null)
        {
            return;
        }

        if (_window is not null)
        {
            _playerSettings.ApplyAnyChange(_window);
        }

        if (_settingsFile is null)
        {
            return;
        }

        try
        {
            _settingsFile.SaveAnyChange();
        }
        catch (IOException refused)
        {
            // A disk that refused one save is no reason to stop the game: the file keeps the whole file the
            // last save left, and the next change is written again (work/window-settings/goal.md, *A bad
            // file never stops the game*).
            _logger.Write(LogLevel.Warning, "The player settings could not be saved: {Why}", refused.Message);
        }
    }
}
