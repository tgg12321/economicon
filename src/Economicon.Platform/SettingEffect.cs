// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Platform;

/// <summary>
/// When a setting the player just changed reaches whoever reads it. A set answers with this, so a screen can
/// tell the player that the change is in force or that it waits for the next start, and an agent reading the
/// same answer learns the same thing (work/window-settings/goal.md, *Settings are declared*).
/// </summary>
public enum SettingEffect
{
    /// <summary>
    /// The reader sees the new value at once, with no restart: the window mode, the interface scale.
    /// </summary>
    AtOnce,

    /// <summary>
    /// The value is saved and read when the game next starts, because putting it into force means building
    /// again what was built at the last start: the language, which every wording was loaded in.
    /// </summary>
    AtTheNextStart,
}
