// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;
using SDL;

namespace Economicon.Platform.Tests;

// SDL's state is process-wide and one App may exist at a time, so this fixture never runs beside another.
[NonParallelizable]
public class AppTests
{
    // The names SDL gives its GPU backends (the `name` of each bootstrap in SDL's src/gpu).
    private static readonly string[] SdlGpuBackends = ["direct3d12", "vulkan", "metal"];

    // SDL_WasInit answers for every subsystem when asked about none.
    private const SDL_InitFlags EverySubsystem = default;
    private const SDL_InitFlags NoSubsystem = default;

    [Test]
    public void Create_OnThisMachine_InitializesSdlAndReportsTheGpuBackendItGot()
    {
        using var app = new App();

        TestContext.Out.WriteLine($"GPU backend: {app.GpuBackend}");
        Assert.Multiple(() =>
        {
            Assert.That(SDL3.SDL_WasInit(SDL_InitFlags.SDL_INIT_VIDEO), Is.EqualTo(SDL_InitFlags.SDL_INIT_VIDEO));
            Assert.That(SdlGpuBackends, Does.Contain(app.GpuBackend));
        });
    }

    [Test]
    public void Dispose_OfTheApp_ShutsSdlDown()
    {
        var app = new App();

        app.Dispose();

        Assert.That(SDL3.SDL_WasInit(EverySubsystem), Is.EqualTo(NoSubsystem));
    }

    // Two devices in one test: about 0.6 s through Direct3D 12 on a quiet PC, too near the fast tier's 1 s.
    [Test]
    [Category("Slow")]
    public void Dispose_ASecondTime_LeavesALaterAppsSdlRunning()
    {
        var first = new App();
        first.Dispose();
        using var second = new App();

        first.Dispose();

        Assert.That(SDL3.SDL_WasInit(SDL_InitFlags.SDL_INIT_VIDEO), Is.EqualTo(SDL_InitFlags.SDL_INIT_VIDEO));
    }

    // Two devices in one test: about 0.6 s through Direct3D 12 on a quiet PC, too near the fast tier's 1 s.
    [Test]
    [Category("Slow")]
    public void Create_AfterAnEarlierAppWasDisposed_GivesAWorkingAppOnTheSameBackend()
    {
        string firstBackend;
        using (var first = new App())
        {
            firstBackend = first.GpuBackend;
        }

        using var second = new App();

        Assert.Multiple(() =>
        {
            Assert.That(SdlGpuBackends, Does.Contain(firstBackend));
            Assert.That(second.GpuBackend, Is.EqualTo(firstBackend));
        });
    }

    [Test]
    public void Create_WhileAnotherAppIsAlive_ThrowsSayingOnlyOneMayExist()
    {
        using var app = new App();

        Assert.That(() => new App(), Throws.InvalidOperationException.With.Message.Contains("one App"));
    }

    [Test]
    public void Create_WithAGpuDriverSdlDoesNotHave_ThrowsSdlsErrorAndLeavesSdlShutDown()
    {
        Assert.That(
            () => new App(gpuDriver: "no-such-driver"),
            Throws.TypeOf<PlatformException>().With.Message.Contains("SDL_HINT_GPU_DRIVER no-such-driver unsupported!"));
        Assert.That(SDL3.SDL_WasInit(EverySubsystem), Is.EqualTo(NoSubsystem));
    }

    [Test]
    public void Create_AfterAFailedCreate_Works()
    {
        Assert.That(() => new App(gpuDriver: "no-such-driver"), Throws.TypeOf<PlatformException>());

        using var app = new App();

        Assert.That(SdlGpuBackends, Does.Contain(app.GpuBackend));
    }
}
