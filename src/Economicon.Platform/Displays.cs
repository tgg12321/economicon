// SPDX-License-Identifier: AGPL-3.0-only

using SDL;
using static SDL.SDL3;

namespace Economicon.Platform;

/// <summary>
/// Reads the displays out of SDL: the list <see cref="App.ListDisplays"/> hands out and the one display a
/// window reports. SDL's own number for a display lasts one run, so nothing of it leaves this file.
/// </summary>
internal static unsafe class Displays
{
    internal static Display[] OnTheSystem()
    {
        int count;
        var ids = SDL_GetDisplays(&count);
        if (ids is null)
        {
            throw new PlatformException($"SDL could not list the displays: {SDL_GetError()}");
        }

        try
        {
            var displays = new Display[count];
            for (var i = 0; i < count; i++)
            {
                displays[i] = Describe(ids[i]);
            }

            return displays;
        }
        finally
        {
            SDL_free(ids);
        }
    }

    internal static Display Describe(SDL_DisplayID id)
    {
        SDL_Rect bounds;
        if (!SDL_GetDisplayBounds(id, &bounds))
        {
            throw new PlatformException($"SDL could not read the bounds of display {(uint)id}: {SDL_GetError()}");
        }

        var name = SDL_GetDisplayName(id)
            ?? throw new PlatformException($"SDL did not name display {(uint)id}: {SDL_GetError()}");

        return new Display(name, new WindowPlace(bounds.x, bounds.y, bounds.w, bounds.h));
    }
}
