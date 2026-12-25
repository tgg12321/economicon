// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Economicon.DrivenHost;
using Economicon.Host;
using Economicon.Platform;
using Economicon.Render;

namespace Economicon.RenderSmoke;

// The window modes a player picks between, on the host's real window, and how long each change takes.
internal static partial class HostSmoke
{
    /// <summary>
    /// That a change the player makes to the engine's own window setting is in force on the next frame: the
    /// picture the host draws and reads back is of the window's new size, and the simulation keeps ticking
    /// across the change. Only a host with a real window can show it, which is why it lives here
    /// (work/window-settings/plan.json, T4).
    /// </summary>
    private static int CheckThePlayersWindowSettings(GameHost host, DrivenTicks ticks, bool visible, int frames)
    {
        var settings = new PlayerSettings();
        host.UsePlayerSettings(new EngineSettings(settings, host.ListDisplays()));
        var windowed = host.Size;
        var tickBefore = host.Tick;
        bool ChangesTo(string mode, Rgba colour) =>
            ChangeModeAndCheckThePicture(host, ticks, settings, mode, colour, visible, frames);

        if (!ChangesTo("borderless-fullscreen", new Rgba(128, 32, 64, 255)))
        {
            return ExitCode.CheckFailed;
        }

        var fullscreen = host.Size;
        var ticked = WaitForTheSimulation(host, tickBefore);

        // Out of fullscreen, then through the third mode and back, so every mode a player can pick is timed.
        if (!ChangesTo("windowed", new Rgba(32, 64, 128, 255))
            || !ChangesTo("maximized", new Rgba(96, 64, 32, 255))
            || !ChangesTo("windowed", new Rgba(32, 64, 128, 255)))
        {
            return ExitCode.CheckFailed;
        }

        Console.WriteLine(
            $"window settings: windowed {windowed.Width}x{windowed.Height}, fullscreen "
            + $"{fullscreen.Width}x{fullscreen.Height}, back to {host.Size.Width}x{host.Size.Height}, "
            + $"sim tick {tickBefore} -> {host.Tick}");
        if (!ticked)
        {
            Console.WriteLine("window settings: FAIL, the simulation stopped across the mode change");
            return ExitCode.CheckFailed;
        }

        if (host.Size != windowed)
        {
            Console.WriteLine("window settings: FAIL, the window did not come back to the size it had");
            return ExitCode.CheckFailed;
        }

        // A window the system has not shown keeps a fullscreen request pending, so only a visible run can
        // say that the picture followed the window onto the whole display.
        if (visible && fullscreen == windowed)
        {
            Console.WriteLine("window settings: FAIL, the picture is still the window's old size");
            return ExitCode.CheckFailed;
        }

        return ExitCode.Ok;
    }

    /// <summary>
    /// Asks for one window mode as a player's click does, times it to the first picture at the new size, and
    /// draws on to see that size hold. The time ends when that picture has been read back from the GPU, so
    /// the frame was submitted to the window and finished; what the display adds after that is not in it.
    /// </summary>
    private static bool ChangeModeAndCheckThePicture(
        GameHost host, DrivenTicks ticks, PlayerSettings settings, string mode, Rgba colour, bool visible, int frames)
    {
        var before = host.Size;
        var asked = Stopwatch.GetTimestamp();
        settings.SetChoice(EngineSettings.WindowModeId, mode);
        ticks.Draw(colour);

        // A window the system has not shown may keep its size, so only a visible one is waited for.
        while (visible && host.Size == before && Stopwatch.GetElapsedTime(asked) < WindowModeChange.Limit)
        {
            ticks.Draw(colour);
        }

        var first = host.Size;
        var pixels = new byte[first.Width * first.Height * OffscreenTarget.BytesPerPixel];
        host.ReadPixels(pixels);
        var took = Stopwatch.GetElapsedTime(asked);
        var right = PixelCheck.OfOneColour(
            mode, pixels, colour.Red, colour.Green, colour.Blue, colour.Alpha).Passed;

        var held = CheckPicture(host, ticks, colour, frames);
        var change = new WindowModeChange(mode, before, first, host.Size, took, right);
        Console.WriteLine($"window mode: {change.Said}");

        // A hidden window's change is not one a player waits for, so its time and size are said, not judged.
        if (!held || (visible && change.Fault is not null))
        {
            Console.WriteLine($"window mode: FAIL, {change.Fault ?? "the picture is wrong"}");
            return false;
        }

        return true;
    }
}
