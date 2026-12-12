// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;
using SDL;

namespace Economicon.Platform.Tests;

// SDL's state is process-wide and one App may exist at a time, so this fixture never runs beside another.
// A test that creates a GPU device itself is slow: about 0.3 s each on a quiet PC, and 7 to 17 s was seen on
// a loaded one, against the fast tier's 1 s.
[NonParallelizable]
public class AppLifetimeTests
{
    // SDL_WasInit answers for every subsystem when asked about none.
    private const SDL_InitFlags EverySubsystem = default;
    private const SDL_InitFlags NoSubsystem = default;
    private const string GpuDriverVariable = "SDL_GPU_DRIVER";

    [Test]
    [Category("Slow")]
    public void Dispose_OfTheApp_ShutsSdlDown()
    {
        var app = new App();

        app.Dispose();

        Assert.That(SDL3.SDL_WasInit(EverySubsystem), Is.EqualTo(NoSubsystem));
    }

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

    [Test]
    [Category("Slow")]
    public void Create_AfterAnEarlierAppWasDisposed_GivesAWorkingAppOnTheSameBackend()
    {
        string? firstBackend;
        using (var first = new App())
        {
            firstBackend = first.GpuBackend;
        }

        using var second = new App();

        Assert.Multiple(() =>
        {
            Assert.That(SdlGpu.Backends, Does.Contain(firstBackend));
            Assert.That(second.GpuBackend, Is.EqualTo(firstBackend));
        });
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
    public void Create_WithAGpuDriver_AsksSdlForItOverADriverSdlWasToldOfElsewhere()
    {
        // The way SDL's environment variable names a driver, so a test run that forces a backend from outside
        // still gets the driver a caller names.
        SDL3.SDL_SetHint(SDL3.SDL_HINT_GPU_DRIVER, "named-elsewhere");

        Assert.That(
            () => new App(gpuDriver: "named-by-the-caller"),
            Throws.TypeOf<PlatformException>().With.Message.Contains("named-by-the-caller unsupported!"));
    }

    [Test]
    [Category("Slow")]
    public void Create_WithAGpuDriver_WinsOverTheDriverSdlsEnvironmentVariableNames()
    {
        string? backend;
        using (var found = new App())
        {
            backend = found.GpuBackend;
        }

        // The shell may have named a driver for the whole test run: later fixtures must still find it.
        var driverFromTheShell = SdlEnvironmentVariable(GpuDriverVariable);
        try
        {
            SetSdlEnvironmentVariable(GpuDriverVariable, "no-such-driver");
            using var app = new App(gpuDriver: backend);

            Assert.That(app.GpuBackend, Is.EqualTo(backend));
        }
        finally
        {
            SetSdlEnvironmentVariable(GpuDriverVariable, driverFromTheShell);
        }
    }

    [Test]
    public void Create_WhenSdlCannotStartItsVideoSubsystem_ThrowsSdlsErrorAndLeavesSdlShutDown()
    {
        // Set the way a driver named in SDL's environment variable is: over the App's own choice. A hint lasts
        // until SDL shuts down, which the failed App does.
        SDL3.SDL_SetHintWithPriority(SDL3.SDL_HINT_VIDEO_DRIVER, "no-such-driver", SDL_HintPriority.SDL_HINT_OVERRIDE);

        Assert.That(
            () => new App(),
            Throws.TypeOf<PlatformException>().With.Message.Contains("video subsystem: no-such-driver not available"));
        Assert.That(SDL3.SDL_WasInit(EverySubsystem), Is.EqualTo(NoSubsystem));
    }

    [Test]
    [Category("Slow")]
    public void Create_AfterAFailedCreate_Works()
    {
        Assert.That(() => new App(gpuDriver: "no-such-driver"), Throws.TypeOf<PlatformException>());

        using var app = new App();

        Assert.That(SdlGpu.Backends, Does.Contain(app.GpuBackend));
    }

    // SDL reads its hints from its own copy of the process's environment, not from .NET's.
    private static unsafe string? SdlEnvironmentVariable(string name) =>
        SDL3.SDL_GetEnvironmentVariable(SDL3.SDL_GetEnvironment(), name);

    private static unsafe void SetSdlEnvironmentVariable(string name, string? value)
    {
        var environment = SDL3.SDL_GetEnvironment();
        bool changed = value is null
            ? SDL3.SDL_UnsetEnvironmentVariable(environment, name)
            : SDL3.SDL_SetEnvironmentVariable(environment, name, value, overwrite: true);
        Assert.That(changed, Is.True, SDL3.SDL_GetError());
    }
}
