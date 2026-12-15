// SPDX-License-Identifier: AGPL-3.0-only

using static SDL.SDL3;

namespace Economicon.Platform.WindowAndInput.Tests;

/// <summary>
/// Turns off every backend SDL reads a real pad through, so a fixture sees the devices it plugged in itself
/// and no others. The owner plays games on this PC while agents work (docs/agents/workflow.md), and a
/// controller plugged in there arrives in the input state beside the injected pad through the same
/// process-wide pump: the gamepad tests passed on CI, where nothing is plugged in, and failed on his machine
/// with a DualSense in it. The virtual joystick an <see cref="InjectedDevice"/> attaches has a driver of its
/// own and is not one of these.
/// </summary>
internal static class OnlyInjectedPads
{
    /// <summary>
    /// Called by every fixture here just before it creates an App that reads gamepads. Not once for the whole
    /// run: SDL forgets every hint when the last App is disposed, so the next App would read the machine's own
    /// pads again (measured here - a second App in one process lists the DualSense this one lists nothing of).
    /// </summary>
    public static void ShutOutThePadsTheMachineItselfHas()
    {
        // SDL reads a hint when the subsystem it belongs to starts, so these are set before the App starts the
        // gamepad one. Each names the driver it turns off (SDL_hints.h); Linux's own devices have no such
        // hint, and a pad plugged into a Linux machine is still seen here.
        SDL_SetHint(SDL_HINT_JOYSTICK_HIDAPI, "0"u8);
        SDL_SetHint(SDL_HINT_JOYSTICK_RAWINPUT, "0"u8);
        SDL_SetHint(SDL_HINT_JOYSTICK_WGI, "0"u8);
        SDL_SetHint(SDL_HINT_JOYSTICK_GAMEINPUT, "0"u8);
        SDL_SetHint(SDL_HINT_JOYSTICK_DIRECTINPUT, "0"u8);
        SDL_SetHint(SDL_HINT_JOYSTICK_IOKIT, "0"u8);
        SDL_SetHint(SDL_HINT_JOYSTICK_MFI, "0"u8);
        SDL_SetHint(SDL_HINT_XINPUT_ENABLED, "0"u8);
    }
}
