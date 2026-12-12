// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;
using SDL;

namespace Economicon.Platform.WindowAndInput.Tests;

// SDL's state is process-wide and one App may exist at a time, so this fixture never runs beside another.
[NonParallelizable]
public class AppWithoutAGpuDeviceTests
{
    private App _app;

    [OneTimeSetUp]
    public void CreateApp() => _app = new App(createGpuDevice: false);

    [OneTimeTearDown]
    public void DisposeApp() => _app.Dispose();

    [Test]
    public void Create_WithoutAGpuDevice_StartsSdlsVideoSubsystemAllTheSame()
    {
        Assert.That(SDL3.SDL_WasInit(SDL_InitFlags.SDL_INIT_VIDEO), Is.EqualTo(SDL_InitFlags.SDL_INIT_VIDEO));
    }

    // The build servers are why: Linux has no GPU driver of its own and macOS creates a device only on a
    // program's main thread, where no test runs, so a window test that needed one could not run there.
    [Test]
    public void GpuBackend_OfAnAppWithoutAGpuDevice_IsNotThere()
    {
        Assert.That(_app.GpuBackend, Is.Null);
    }

    [Test]
    public void GpuDevice_OfAnAppWithoutAGpuDevice_IsNotThere()
    {
        Assert.That(_app.GpuDevice, Is.Null);
    }

    // An App not asked to read gamepads does not start SDL's gamepad subsystem, which is why a device cannot
    // be plugged in under it. Saying so loudly beats a host wondering why its pad does nothing.
    [Test]
    public void Create_OfAnInjectedDeviceUnderAnAppThatReadsNoGamepads_IsRefused()
    {
        Assert.That(
            () => new InjectedDevice(_app, "Economicon unreadable pad"),
            Throws.InvalidOperationException.With.Message.Contains("reads no gamepads"));
    }

    [Test]
    public void WasInit_OfAnAppThatReadsNoGamepads_SaysTheGamepadSubsystemIsNotRunning()
    {
        Assert.That(SDL3.SDL_WasInit(SDL_InitFlags.SDL_INIT_GAMEPAD), Is.EqualTo(default(SDL_InitFlags)));
    }
}
