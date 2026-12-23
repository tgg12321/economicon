// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using static SDL.SDL3;

namespace Economicon.Platform;

/// <summary>
/// The clipboard of the PC, which the person shares with every other application they have open. It belongs
/// to the thread its <see cref="App"/> was created on, as the rest of SDL does. No test makes one: a test
/// holds an <see cref="InMemoryClipboard"/> instead.
/// </summary>
public sealed unsafe class SystemClipboard : Clipboard
{
    private readonly App _app;

    /// <summary>Reaches the clipboard through the App that owns SDL.</summary>
    /// <param name="app">The App whose SDL the clipboard is read and written through.</param>
    public SystemClipboard(App app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.RequireOwningThread(nameof(SystemClipboard));

        _app = app;
    }

    /// <inheritdoc/>
    public override string ReadText()
    {
        _app.RequireOwningThread(nameof(ReadText));

        // SDL hands back a copy of its own, which is ours to free, and an empty string when the clipboard
        // holds no text (https://wiki.libsdl.org/SDL3/SDL_GetClipboardText).
        var text = Unsafe_SDL_GetClipboardText();
        if (text is null)
        {
            return string.Empty;
        }

        try
        {
            return Marshal.PtrToStringUTF8((nint)text) ?? string.Empty;
        }
        finally
        {
            SDL_free(text);
        }
    }

    /// <inheritdoc/>
    public override void WriteText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        _app.RequireOwningThread(nameof(WriteText));

        if (!SDL_SetClipboardText(text))
        {
            throw new PlatformException($"SDL would not put text on the clipboard: {SDL_GetError()}");
        }
    }
}
