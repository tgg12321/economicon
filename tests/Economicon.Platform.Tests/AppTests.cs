// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;
using SDL;

namespace Economicon.Platform.Tests;

// SDL's state is process-wide and one App may exist at a time, so this fixture never runs beside another.
// It shares one App: creating a GPU device takes about 0.3 s on a quiet PC and was seen to take 7 to 17 s on
// a loaded one, and the fixture's set-up does not count towards a fast test's 1 s.
[NonParallelizable]
public class AppTests
{
    private App _app;

    [OneTimeSetUp]
    public void CreateApp() => _app = new App();

    [OneTimeTearDown]
    public void DisposeApp() => _app.Dispose();

    [Test]
    public void Create_OnThisMachine_StartsSdlsVideoSubsystem()
    {
        Assert.That(SDL3.SDL_WasInit(SDL_InitFlags.SDL_INIT_VIDEO), Is.EqualTo(SDL_InitFlags.SDL_INIT_VIDEO));
    }

    // Off the main thread, where tests run, also on macOS: its own video driver exists on the main thread only.
    [Test]
    public void Create_WithNoWindow_UsesSdlsOffscreenVideoDriverWhichNeedsNoDisplay()
    {
        Assert.That(SDL3.SDL_GetCurrentVideoDriver(), Is.EqualTo("offscreen"));
    }

    [Test]
    public void GpuBackend_OfTheApp_IsTheSdlBackendItsDeviceRunsOn()
    {
        TestContext.Out.WriteLine($"GPU backend: {_app.GpuBackend}");

        Assert.That(SdlGpu.Backends, Does.Contain(_app.GpuBackend));
    }

    [Test]
    public void GpuDevice_OfTheApp_IsTheNameTheDriverGivesTheDevice()
    {
        TestContext.Out.WriteLine($"GPU device: {_app.GpuDevice}");

        Assert.That(_app.GpuDevice, Is.Not.Empty);
    }

    [Test]
    public void SdlVersion_OfTheSdlInUse_IsItsVersionNumberAndItsRevision()
    {
        TestContext.Out.WriteLine($"SDL version: {App.SdlVersion}");

        Assert.That(App.SdlVersion, Does.Match(@"^3\.\d+\.\d+ \(.+\)$").And.Contain(SDL3.SDL_GetRevision()));
    }

    [Test]
    public void Create_WhileAnotherAppIsAlive_ThrowsSayingOnlyOneMayExist()
    {
        Assert.That(() => new App(), Throws.InvalidOperationException.With.Message.Contains("one App"));
    }
}
