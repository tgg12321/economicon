// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;
using SDL;

namespace Economicon.Platform.WindowAndInput.Tests;

// SDL's state is process-wide and one App may exist at a time, so this fixture never runs beside another.
// A video driver is chosen when SDL's video subsystem starts, so each test needs an App of its own.
[NonParallelizable]
public class AppVideoDriverTests
{
    // Not the offscreen driver an App asks for by itself, and one every system has: naming a driver is how a
    // host puts a window on a screen, where the system's own driver is the one to name.
    [Test]
    public void Create_WithAVideoDriverNamed_StartsSdlOnThatDriver()
    {
        using var app = new App(createGpuDevice: false, videoDriver: "dummy");

        Assert.That(SDL3.SDL_GetCurrentVideoDriver(), Is.EqualTo("dummy"));
    }

    [Test]
    public void Create_WithAVideoDriverSdlDoesNotHave_ThrowsSdlsErrorAndLeavesSdlShutDown()
    {
        Assert.That(
            () => new App(createGpuDevice: false, videoDriver: "no-such-driver"),
            Throws.TypeOf<PlatformException>().With.Message.Contains("no-such-driver not available"));
        Assert.That(SDL3.SDL_WasInit(default), Is.EqualTo(default(SDL_InitFlags)));
    }
}
