// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Platform;

/// <summary>
/// A clipboard of its own, holding one text and reaching nothing outside the process: what a test, a tool or
/// a headless host uses, so that copying and pasting never touch the clipboard the person at the PC shares
/// with the rest of their work.
/// </summary>
public sealed class InMemoryClipboard : Clipboard
{
    private string _text = string.Empty;

    /// <inheritdoc/>
    public override string ReadText() => _text;

    /// <inheritdoc/>
    public override void WriteText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        _text = text;
    }
}
