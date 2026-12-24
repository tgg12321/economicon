// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Platform;

/// <summary>What one event in a frame's ordered keyboard buffer was.</summary>
public enum InputEventKind
{
    /// <summary>Text the system made of the keys the player pressed, which a field inserts.</summary>
    TypedText,

    /// <summary>An input method's text in progress, which replaces whatever it said last.</summary>
    Composition,

    /// <summary>A key going down, in its place among the frame's text.</summary>
    KeyPress,

    /// <summary>The system's own repeat of a key held down, which is not a new press.</summary>
    KeyRepeat,
}
