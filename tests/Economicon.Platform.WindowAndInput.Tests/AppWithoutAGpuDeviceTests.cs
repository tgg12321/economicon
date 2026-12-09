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
}
