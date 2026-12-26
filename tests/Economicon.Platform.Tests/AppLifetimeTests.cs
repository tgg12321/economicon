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

    // The one door to SDL's own account of a failing driver: a fault inside the driver (the Windows software
    // driver's uniform push, work/m4-frame-bench/progress.md T11) leaves nothing behind unless SDL is in debug
    // mode and its driver's messages are being written somewhere a dead run keeps.
    [Test]
    [Category("Slow")]
    public void Create_WithTheDriverDiagnosticsHintSet_PutsTheDeviceInSdlsDebugModeAndRaisesItsDriverLog()
    {
        SDL3.SDL_SetHintWithPriority(App.DriverDiagnosticsHint, "1", SDL_HintPriority.SDL_HINT_OVERRIDE);
        try
        {
            using var app = new App();

            Assert.Multiple(() =>
            {
                Assert.That(app.DriverDiagnostics, Is.True);
                Assert.That(
                    SDL3.SDL_GetLogPriority(SDL_LogCategory.SDL_LOG_CATEGORY_GPU),
                    Is.EqualTo(SDL_LogPriority.SDL_LOG_PRIORITY_VERBOSE));
            });
        }
        finally
        {
            SDL3.SDL_ResetHint(App.DriverDiagnosticsHint);
            SDL3.SDL_ResetLogPriorities();
        }
    }

    [Test]
    [Category("Slow")]
    public void Create_WithNoDriverDiagnosticsHint_LeavesTheDriversOwnMessagesWhereSdlHadThem()
    {
        SDL3.SDL_ResetHint(App.DriverDiagnosticsHint);
        var before = SDL3.SDL_GetLogPriority(SDL_LogCategory.SDL_LOG_CATEGORY_GPU);

        using var app = new App();

        Assert.Multiple(() =>
        {
            Assert.That(app.DriverDiagnostics, Is.False);
            Assert.That(SDL3.SDL_GetLogPriority(SDL_LogCategory.SDL_LOG_CATEGORY_GPU), Is.EqualTo(before));
        });
    }

    // A message SDL writes while the device is failing has to outlive the run: standard error is what a
    // process killed mid-frame still leaves in a log, whether or not its standard output is a console.
    [Test]
    [Category("Slow")]
    public unsafe void DriverDiagnostics_WhenSdlWritesAboutTheGpu_PutTheMessageOnStandardError()
    {
        SDL3.SDL_SetHintWithPriority(App.DriverDiagnosticsHint, "1", SDL_HintPriority.SDL_HINT_OVERRIDE);
        var standardError = Console.Error;
        var written = new StringWriter();
        try
        {
            using var app = new App();
            var writing = default(delegate* unmanaged[Cdecl]<IntPtr, int, SDL_LogPriority, byte*, void>);
            IntPtr given;
            SDL3.SDL_GetLogOutputFunction(&writing, &given);
            Console.SetError(written);
            fixed (byte* message = "the driver said something\0"u8)
            {
                writing(given, (int)SDL_LogCategory.SDL_LOG_CATEGORY_GPU, SDL_LogPriority.SDL_LOG_PRIORITY_ERROR, message);
            }
        }
        finally
        {
            Console.SetError(standardError);
            SDL3.SDL_ResetHint(App.DriverDiagnosticsHint);
            SDL3.SDL_ResetLogPriorities();
            SDL3.SDL_SetLogOutputFunction(SDL3.SDL_GetDefaultLogOutputFunction(), IntPtr.Zero);
        }

        Assert.That(written.ToString(), Does.Contain("the driver said something"));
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

    // With nothing chosen, the engine names the first driver of its own order rather than leaving SDL to
    // pick: Direct3D 12 on Windows, which the owner chose as the default (goal.md, *Why*).
    [Test]
    [Category("Slow")]
    public void Create_WithNoDriverNamed_UsesTheFirstDriverTheEngineNamesAndRecordsNoFallback()
    {
        // The shell may have named a driver for the whole test run, which wins over the engine's own order.
        var driverFromTheShell = SdlEnvironmentVariable(GpuDriverVariable);
        try
        {
            SetSdlEnvironmentVariable(GpuDriverVariable, null);
            using var app = new App();

            Assert.Multiple(() =>
            {
                Assert.That(app.GpuStart!.AskedFor, Is.EqualTo(SdlGpu.OrderTheEngineNames[0]));
                Assert.That(app.GpuStart.Used, Is.EqualTo(app.GpuBackend));
                Assert.That(app.GpuStart.FellBack, Is.False);
                Assert.That(app.GpuStart.Tried, Has.Length.EqualTo(1));
            });
        }
        finally
        {
            SetSdlEnvironmentVariable(GpuDriverVariable, driverFromTheShell);
        }
    }

    [Test]
    [Category("Slow")]
    public void Create_WhenADriverCannotPrepare_FallsBackToTheNextAndKeepsTheReasonSdlGave()
    {
        using var app = new App(gpuDriverOrder: ["no-such-driver", null]);

        Assert.Multiple(() =>
        {
            Assert.That(app.GpuStart!.AskedFor, Is.EqualTo("no-such-driver"));
            Assert.That(app.GpuStart.Tried[0].Failure, Does.Contain("no-such-driver unsupported!"));
            Assert.That(app.GpuStart.FellBack, Is.True);
            Assert.That(SdlGpu.Backends, Does.Contain(app.GpuStart.Used));
            Assert.That(app.GpuStart.Used, Is.EqualTo(app.GpuBackend));
        });
    }

    [Test]
    public void Create_WhenNoDriverStarts_ThrowsNamingEveryDriverTriedAndLeavesSdlShutDown()
    {
        Assert.That(
            () => new App(gpuDriverOrder: ["no-such-driver", "no-driver-either"]),
            Throws.TypeOf<PlatformException>().With.Message
                .Contains("no-such-driver: SDL_HINT_GPU_DRIVER no-such-driver unsupported!")
                .And.Message.Contains("no-driver-either: SDL_HINT_GPU_DRIVER no-driver-either unsupported!"));
        Assert.That(SDL3.SDL_WasInit(EverySubsystem), Is.EqualTo(NoSubsystem));
    }

    // A measured run names its backend in SDL's own environment variable, and nothing behind it may take over
    // (questions.md A1): a benchmark that cannot reach the driver it named has to fail, not measure another.
    [Test]
    public void Create_WhenSdlsEnvironmentVariableNamesADriverThatCannotStart_DoesNotFallBackToThePlayersChoice()
    {
        var driverFromTheShell = SdlEnvironmentVariable(GpuDriverVariable);
        try
        {
            SetSdlEnvironmentVariable(GpuDriverVariable, "no-such-driver");

            Assert.That(
                () => new App(chosenGpuDriver: SdlGpu.BackendsOfThisSystem[0]),
                Throws.TypeOf<PlatformException>().With.Message.Contains(
                    "SDL_HINT_GPU_DRIVER no-such-driver unsupported!"));
        }
        finally
        {
            SetSdlEnvironmentVariable(GpuDriverVariable, driverFromTheShell);
        }
    }

    [Test]
    [Category("Slow")]
    public void Create_WhenSdlsEnvironmentVariableNamesADriver_UsesItWhateverThePlayerChoseAndSaysSoInTheRecord()
    {
        var driverFromTheShell = SdlEnvironmentVariable(GpuDriverVariable);
        try
        {
            SetSdlEnvironmentVariable(GpuDriverVariable, SdlGpu.BackendsOfThisSystem[0]);
            using var app = new App(chosenGpuDriver: "no-such-driver");

            Assert.Multiple(() =>
            {
                Assert.That(app.GpuStart!.Used, Is.EqualTo(SdlGpu.BackendsOfThisSystem[0]));
                Assert.That(app.GpuStart.AskedFor, Is.EqualTo(SdlGpu.BackendsOfThisSystem[0]));
                Assert.That(app.GpuStart.AskedForByTheEnvironment, Is.True);
                Assert.That(app.GpuStart.FellBack, Is.False);
            });
        }
        finally
        {
            SetSdlEnvironmentVariable(GpuDriverVariable, driverFromTheShell);
        }
    }

    [Test]
    [Category("Slow")]
    public void Create_WithAChosenDriverThisSystemOffers_UsesItAndSaysTheEnvironmentDidNotAskForIt()
    {
        var driverFromTheShell = SdlEnvironmentVariable(GpuDriverVariable);
        try
        {
            SetSdlEnvironmentVariable(GpuDriverVariable, null);
            using var app = new App(chosenGpuDriver: SdlGpu.BackendsOfThisSystem[0]);

            Assert.Multiple(() =>
            {
                Assert.That(app.GpuStart!.AskedFor, Is.EqualTo(SdlGpu.BackendsOfThisSystem[0]));
                Assert.That(app.GpuStart.Used, Is.EqualTo(SdlGpu.BackendsOfThisSystem[0]));
                Assert.That(app.GpuStart.AskedForByTheEnvironment, Is.False);
                Assert.That(app.GpuStart.FellBack, Is.False);
            });
        }
        finally
        {
            SetSdlEnvironmentVariable(GpuDriverVariable, driverFromTheShell);
        }
    }

    // A saved choice that this system does not offer - a player who moved his settings to another PC, or a
    // driver the engine no longer builds - must never keep the game from starting (goal.md, *Done when*).
    [Test]
    [Category("Slow")]
    public void Create_WithAChosenDriverThisSystemDoesNotOffer_StartsOnAnotherAndNamesTheUnknownOne()
    {
        var driverFromTheShell = SdlEnvironmentVariable(GpuDriverVariable);
        try
        {
            SetSdlEnvironmentVariable(GpuDriverVariable, null);
            using var app = new App(chosenGpuDriver: "no-such-driver");

            Assert.Multiple(() =>
            {
                Assert.That(app.GpuStart!.AskedFor, Is.EqualTo("no-such-driver"));
                Assert.That(app.GpuStart.Tried[0].Failure, Does.Contain("no-such-driver unsupported!"));
                Assert.That(app.GpuStart.FellBack, Is.True);
                Assert.That(app.GpuStart.Used, Is.EqualTo(SdlGpu.BackendsOfThisSystem[0]));
                Assert.That(App.GpuDrivers, Does.Not.Contain("no-such-driver"));
            });
        }
        finally
        {
            SetSdlEnvironmentVariable(GpuDriverVariable, driverFromTheShell);
        }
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
