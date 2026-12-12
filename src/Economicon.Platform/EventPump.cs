// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using SDL;
using static SDL.SDL3;

namespace Economicon.Platform;

/// <summary>
/// The event pump: one call of <see cref="NextFrame"/> takes every event waiting and builds the frame's
/// <see cref="InputState"/> from it. It belongs to the thread its <see cref="App"/> was created on.
/// </summary>
public sealed unsafe class EventPump
{
    private readonly App _app;

    /// <summary>Creates the pump for the App that owns SDL.</summary>
    /// <param name="app">The App whose SDL the pump takes its events from.</param>
    /// <param name="log">
    /// Where the pump says what it saw, or null for a pump that says nothing: a device it had to ignore, and
    /// from a later task the window and gamepad events of each frame.
    /// </param>
    public EventPump(App app, JsonLinesLogger? log = null)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.RequireOwningThread(nameof(EventPump));

        _app = app;
        Input = new InputState(app, log);
    }

    /// <summary>
    /// The state the last frame produced; before the first frame, a state with nothing in it. It is one state
    /// the pump keeps and rewrites, not a state per frame, so that a frame allocates nothing: whoever reads a
    /// field after the next frame has begun reads that later frame.
    /// </summary>
    public InputState Input { get; }

    /// <summary>Begins a frame and drains every event waiting into its input state.</summary>
    public void NextFrame()
    {
        _app.RequireOwningThread(nameof(EventPump));

        _app.BeginFrame();
        Input.BeginFrame();
        SDL_PumpEvents();

        SDL_Event waiting;
        while (SDL_PollEvent(&waiting))
        {
            Input.Apply(&waiting);
        }
    }
}
