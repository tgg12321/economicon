// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Platform;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// The load the <c>input-frame</c> scenario measures: a hidden window, a gamepad plugged in before the first
/// measured frame, a pack of bindings loaded before it, and a frame of play's burst of events waiting for
/// every pump. The burst is injected between frames, outside the time a frame is measured by; one frame is
/// one call of the pump, which drains everything waiting into that frame's input state, and then the
/// resolving of every bound action from it.
/// </summary>
internal sealed class InputFrameLoad : IDisposable
{
    /// <summary>
    /// The events <see cref="InjectAFrameOfPlay"/> pushes before every frame: more than the 32 the goal asks
    /// for, and one of every kind a frame of play reaches. A gamepad arriving or leaving is not among them -
    /// a pad arrives once, and reading its name is the one managed string a device costs - so the pad is
    /// plugged in before the pass.
    /// </summary>
    public const int EventsPerFrame = 34;

    private const string Title = "Economicon input-frame";

    // A window small enough to cost nothing and large enough that the mouse moves inside it.
    private const int Width = 320;
    private const int Height = 180;

    /// <summary>The name the injected gamepad of every pass carries, which its frame's state reads back.</summary>
    public const string PadName = "Economicon input-frame pad";

    // Where the mouse is pushed to, and how far it moves between two readings: a place inside the window.
    private const float MouseX = 64;
    private const float MouseY = 28;
    private const float MouseStep = 4;

    private readonly App _app;
    private readonly JsonLinesLog _log;
    private readonly Window _window;
    private readonly EventPump _pump;
    private readonly InjectedInput _injected;
    private readonly InjectedDevice _pad;
    private readonly InputBindings _bindings;

    private long _frames;

    /// <summary>
    /// Starts SDL with no GPU device, opens the hidden window, plugs the gamepad in and runs the one frame
    /// its arrival is read in. The log is the one a host runs with: the window's and the device's lines are
    /// written, the key and mouse lines are not, and the lines go nowhere, because what a frame costs is what
    /// its own thread does and the log's lines are written by a thread of the log's.
    /// </summary>
    public InputFrameLoad()
    {
        _app = new App(createGpuDevice: false, readGamepads: true);
        _log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var logger = _log.CreateLogger("economicon.platform.input");
        _window = new Window(_app, Title, Width, Height, log: logger);
        _pump = new EventPump(_app, logger);
        _injected = new InjectedInput(_window);
        _pad = new InjectedDevice(_app, PadName);

        // The bindings are loaded here, where nothing is timed: a frame resolves the table the load built.
        _bindings = InputFrameBindings.Loaded();

        // The pad has to have arrived before the measured frames: the frame it arrives in reads its name,
        // which is one managed string a device costs once rather than every frame.
        _pump.NextFrame();
    }

    /// <summary>The frames this load has pumped, the one its gamepad arrived in left out.</summary>
    public long Frames => _frames;

    /// <summary>
    /// The last frame's input state as the compact JSON line the engine writes anywhere a frame's input is
    /// looked at: what the burst came to, for the report to carry. Read after the pass, never in a frame.
    /// </summary>
    public string LastFrameJson()
    {
        using var line = new MemoryStream();
        InputStateJson.Write(_pump.Input, _bindings, line);
        return System.Text.Encoding.UTF8.GetString(line.GetBuffer(), 0, (int)line.Length);
    }

    /// <summary>
    /// Pushes a frame of play's events: the window's three, the keys of a player holding one key and tapping
    /// others, the mouse moving, clicking and scrolling, and the pad's button and sticks. A device that
    /// reports the same thing twice sends nothing, so the pad's button and axes follow
    /// <paramref name="frame"/>: every frame carries a real button and axis event.
    /// </summary>
    public void InjectAFrameOfPlay(long frame)
    {
        _injected.GainFocus();
        _injected.ChangeDisplayScale();

        InjectTheKeys();
        InjectTheMouse();
        InjectThePad(down: frame % 2 == 0);

        // The window's own last two left for last, so the frame that drains them ends as a frame of a window
        // asked to close just after it lost the keyboard: every held key and button then reads released.
        _injected.RequestClose();
        _injected.LoseFocus();
    }

    /// <summary>
    /// One frame: the pump drains everything waiting into this frame's input state, and the bindings the
    /// pack declared are resolved from it, which is what a host does once a frame.
    /// </summary>
    public void RunFrame()
    {
        _pump.NextFrame();
        _bindings.Resolve(_pump.Input);
        _frames++;
    }

    /// <summary>Unplugs the pad, closes the window and shuts SDL down, so a later pass may start it again.</summary>
    public void Dispose()
    {
        _pad.Unplug();
        _log.Dispose();
        _window.Dispose();
        _app.Dispose();
    }

    // A player holding one key while tapping others, with the system repeating the held one.
    private void InjectTheKeys()
    {
        _injected.PressKey(Key.W);
        _injected.PressKey(Key.LeftShift);
        _injected.RepeatKey(Key.W);
        _injected.PressKey(Key.A);
        _injected.ReleaseKey(Key.A);
        _injected.PressKey(Key.Space);
        _injected.ReleaseKey(Key.Space);
        _injected.ReleaseKey(Key.LeftShift);
        _injected.PressKey(Key.D);
        _injected.ReleaseKey(Key.D);
        _injected.PressKey(Key.S);
        _injected.ReleaseKey(Key.S);
        _injected.PressKey(Key.Q);
        _injected.ReleaseKey(Key.Q);
    }

    // The mouse crossing the window, clicking and scrolling two notches.
    private void InjectTheMouse()
    {
        _injected.MoveMouse(MouseX - (5 * MouseStep), MouseY - 5, MouseStep, 1);
        _injected.MoveMouse(MouseX - (4 * MouseStep), MouseY - 4, MouseStep, 1);
        _injected.MoveMouse(MouseX - (3 * MouseStep), MouseY - 3, MouseStep, 1);
        _injected.MoveMouse(MouseX - (2 * MouseStep), MouseY - 2, MouseStep, 1);
        _injected.MoveMouse(MouseX - MouseStep, MouseY - 1, MouseStep, 1);
        _injected.MoveMouse(MouseX, MouseY, MouseStep, 1);
        _injected.PressMouseButton(MouseButton.Left, MouseX, MouseY);
        _injected.PressMouseButton(MouseButton.Right, MouseX, MouseY);
        _injected.ReleaseMouseButton(MouseButton.Right, MouseX, MouseY);
        _injected.ScrollWheel(0, 1);
        _injected.ScrollWheel(0, 1);
    }

    // A device that reports the same thing twice sends nothing, so the pad's button and sticks follow the
    // frame: every frame carries a real button and axis event.
    private void InjectThePad(bool down)
    {
        if (down)
        {
            _pad.PressButton(GamepadButton.South);
        }
        else
        {
            _pad.ReleaseButton(GamepadButton.South);
        }

        _pad.MoveAxis(GamepadAxis.LeftX, down ? -1f : 1f);
        _pad.MoveAxis(GamepadAxis.LeftY, down ? 1f : -1f);
        _pad.MoveAxis(GamepadAxis.RightX, down ? -1f : 1f);
        _pad.MoveAxis(GamepadAxis.RightTrigger, down ? 0f : 1f);
    }
}
