// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>How far a registered font has got towards being a font the engine can draw with.</summary>
public enum FontState
{
    /// <summary>Registered, and its file not read into a face yet: its glyphs count as pending.</summary>
    Loading,

    /// <summary>Read, with a face that lays out and rasterizes its glyphs.</summary>
    Ready,

    /// <summary>
    /// Its file is not a font the rasterizer can read. The error is in the log with the font's ID, and
    /// nothing is drawn for it.
    /// </summary>
    Unreadable,
}
