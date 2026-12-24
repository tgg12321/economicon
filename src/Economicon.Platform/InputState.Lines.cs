// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Microsoft.Extensions.Logging;
using SDL;
using static SDL.SDL3;

namespace Economicon.Platform;

/// <summary>
/// What the input state says as it reads a frame's events: the lines themselves, their levels, and the
/// little that has to be worked out for them. Every line goes through a method the build writes, so that a
/// line costs no allocation even on a frame of play (design section 9).
/// </summary>
public sealed unsafe partial class InputState
{

    // The level of a line a frame of play writes over and over. Microsoft's own guidance for it is "the most
    // detailed messages ... disabled by default and should not be enabled in production"
    // (work/m4-platform-input/progress.md, T5), which is what a line per key and per mouse motion is.
    private const LogLevel VerboseLevel = LogLevel.Trace;

    // The window's own events say nothing but which one they were, so one helper writes them all. A static
    // method group becomes a delegate the compiler holds in a field of its own, so no frame allocates for it.
    private void Say(Action<JsonLinesLogger, long> line)
    {
        if (_log is not null)
        {
            line(_log, Frame);
        }
    }

    private void SayTheWindowWasResized(SDL_WindowEvent* resized)
    {
        if (_log is not null)
        {
            WindowResized(_log, resized->data1, resized->data2, Frame);
        }
    }

    // The event carries no scale, so it is read back from the window the event names (SDL_video.c, every
    // caller of SDL_EVENT_WINDOW_DISPLAY_SCALE_CHANGED passes 0 for both of its numbers). As a whole
    // percent, because a log line holds integers and strings alone; the exact scale is the window's to read.
    private void SayTheDisplayScaleChanged(SDL_WindowEvent* scaled)
    {
        if (_log is not null)
        {
            var scale = SDL_GetWindowDisplayScale(SDL_GetWindowFromID(scaled->windowID));
            DisplayScaleChanged(_log, (long)MathF.Round(scale * 100), Frame);
        }
    }

    // Once, as the device arrives: reading its name and SDL's error text each allocate a string, which is why
    // neither is read in a frame that is only reading input.
    private void SayTheDeviceIsIgnored(GamepadId device, string why)
    {
        if (_log is not null)
        {
            DeviceIgnored(
                _log, SDL_GetJoystickNameForID((SDL_JoystickID)device.Number) ?? UnnamedPad, device.Number, Frame, why);
        }
    }

    [LogMessage(LogLevel.Warning, "Ignoring the device {Device} (id {DeviceId}) in frame {Frame}: {Why}")]
    private static partial void DeviceIgnored(
        JsonLinesLogger log, string device, long deviceId, long frame, string why);

    [LogMessage(LogLevel.Information, "Window was asked to close, in frame {Frame}")]
    private static partial void CloseRequested(JsonLinesLogger log, long frame);

    [LogMessage(LogLevel.Information, "Window gained the keyboard, in frame {Frame}")]
    private static partial void FocusGained(JsonLinesLogger log, long frame);

    [LogMessage(LogLevel.Information, "Window lost the keyboard, in frame {Frame}")]
    private static partial void FocusLost(JsonLinesLogger log, long frame);

    [LogMessage(LogLevel.Information, "Window resized to {Width} by {Height}, in frame {Frame}")]
    private static partial void WindowResized(JsonLinesLogger log, long width, long height, long frame);

    [LogMessage(LogLevel.Information, "Window display scale is now {Percent}%, in frame {Frame}")]
    private static partial void DisplayScaleChanged(JsonLinesLogger log, long percent, long frame);

    [LogMessage(LogLevel.Information, "Gamepad {Pad} \"{Name}\" was plugged in, in frame {Frame}")]
    private static partial void GamepadPluggedIn(JsonLinesLogger log, long pad, string name, long frame);

    [LogMessage(LogLevel.Information, "Gamepad {Pad} was pulled out, in frame {Frame}")]
    private static partial void GamepadPulledOut(JsonLinesLogger log, long pad, long frame);

    [LogMessage(
        LogLevel.Warning,
        "The frame's keyboard buffer of {Most} events overflowed in frame {Frame}: the oldest were kept and the rest dropped")]
    private static partial void EventsOverflowed(JsonLinesLogger log, long most, long frame);

    [LogMessage(VerboseLevel, "Key {Key} went down, in frame {Frame}")]
    private static partial void KeyWentDown(JsonLinesLogger log, string key, long frame);

    [LogMessage(VerboseLevel, "Key {Key} came up, in frame {Frame}")]
    private static partial void KeyCameUp(JsonLinesLogger log, string key, long frame);

    [LogMessage(VerboseLevel, "Key {Key} repeated, in frame {Frame}")]
    private static partial void KeyRepeated(JsonLinesLogger log, string key, long frame);

    [LogMessage(VerboseLevel, "Mouse moved to {X}, {Y}, in frame {Frame}")]
    private static partial void MouseMoved(JsonLinesLogger log, long x, long y, long frame);

    [LogMessage(VerboseLevel, "Mouse button {Button} went down at {X}, {Y}, in frame {Frame}")]
    private static partial void MouseButtonWentDown(JsonLinesLogger log, string button, long x, long y, long frame);

    [LogMessage(VerboseLevel, "Mouse button {Button} came up at {X}, {Y}, in frame {Frame}")]
    private static partial void MouseButtonCameUp(JsonLinesLogger log, string button, long x, long y, long frame);

    [LogMessage(VerboseLevel, "Wheel turned {X}, {Y} notches, in frame {Frame}")]
    private static partial void WheelTurned(JsonLinesLogger log, long x, long y, long frame);

    // A log line holds integers and strings alone, so a place in the window is rounded to whole logical
    // units for it. Whoever needs the exact place reads the frame's state, or its JSON.
    private static long WholeUnits(float position) => (long)MathF.Round(position);
}
