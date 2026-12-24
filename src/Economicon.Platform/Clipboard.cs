// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Platform;

/// <summary>
/// Where text copied out of the game goes and where a paste comes from. A host holds one of these: a game
/// holds a <see cref="SystemClipboard"/>, the PC's own, and a test holds an <see cref="InMemoryClipboard"/>,
/// because the real one is shared with whatever the person at the PC is doing.
/// </summary>
public abstract class Clipboard
{
    /// <summary>The text on it, or an empty string when it holds none.</summary>
    public abstract string ReadText();

    /// <summary>Puts text on it, in place of whatever was there.</summary>
    /// <param name="text">What to put there.</param>
    public abstract void WriteText(string text);
}
