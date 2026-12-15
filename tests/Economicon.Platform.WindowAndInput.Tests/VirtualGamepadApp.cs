// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using SDL;
using static SDL.SDL3;

namespace Economicon.Platform.WindowAndInput.Tests;

internal static unsafe class VirtualGamepadApp
{
    internal static App Create()
    {
        var app = new App(createGpuDevice: false, readGamepads: true);

        // Attached hardware must not enter these fixtures' input state. Linux has no backend-disable hint
        // (disabling udev still scans /dev/input), so filter arrivals by SDL's virtual-device identity on
        // every platform. Filter the queued startup arrivals too; all later virtual events stay intact.
        SDL_SetEventFilter(&OnlyVirtualDeviceArrivals, IntPtr.Zero);
        SDL_FilterEvents(&OnlyVirtualDeviceArrivals, IntPtr.Zero);
        return app;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static SDLBool OnlyVirtualDeviceArrivals(IntPtr userdata, SDL_Event* waiting) =>
        (SDL_EventType)waiting->type switch
        {
            SDL_EventType.SDL_EVENT_JOYSTICK_ADDED => SDL_IsJoystickVirtual(waiting->jdevice.which),
            SDL_EventType.SDL_EVENT_GAMEPAD_ADDED => SDL_IsJoystickVirtual(waiting->gdevice.which),
            _ => true,
        };
}
