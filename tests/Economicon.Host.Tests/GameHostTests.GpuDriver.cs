// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using SDL;

namespace Economicon.Host.Tests;

public partial class GameHostTests
{
    private const string GpuDriverVariable = "SDL_GPU_DRIVER";

    // A name SDL has no backend for, which is how a saved choice this system does not offer reaches a start
    // on any machine: no real driver fails to prepare on demand (work/gpu-driver-choice/progress.md, T2).
    private const string NoSuchDriver = "no-such-driver";

    private const string GpuStartLine = "GPU device on";

    [Test]
    public void GpuDrivers_ReadThroughTheHost_AreTheOnesSdlOffers()
    {
        Assert.That(GameHost.GpuDrivers, Is.EqualTo(App.GpuDrivers));
        Assert.That(GameHost.GpuDrivers, Is.Not.Empty);
    }

    [Test]
    public void GameHost_WithAChosenGpuDriverThisSystemOffers_ComesUpOnItAndLogsWhatItAskedForAndUsed()
    {
        var driverFromTheShell = SdlEnvironmentVariable(GpuDriverVariable);
        try
        {
            SetSdlEnvironmentVariable(GpuDriverVariable, null);
            var chosen = App.GpuDrivers[0];
            var started = StartAHostOn(chosen);

            Assert.Multiple(() =>
            {
                Assert.That(started.Start.AskedFor, Is.EqualTo(chosen));
                Assert.That(started.Start.Used, Is.EqualTo(chosen));
                Assert.That(started.Start.FellBack, Is.False);
                Assert.That(started.Backend, Is.EqualTo(chosen));
                Assert.That(started.Logged, Is.EqualTo(new[] { $"{GpuStartLine} {chosen}, asked for {chosen}" }));
            });
        }
        finally
        {
            SetSdlEnvironmentVariable(GpuDriverVariable, driverFromTheShell);
        }
    }

    // A choice this system does not offer must never keep the game from starting (goal.md, *Done when*), and
    // the one place anyone can see why the driver is not the one chosen is this line of the log.
    [Test]
    public void GameHost_WithAChosenGpuDriverThisSystemDoesNotOffer_StartsOnAnotherAndLogsTheFallback()
    {
        var driverFromTheShell = SdlEnvironmentVariable(GpuDriverVariable);
        try
        {
            SetSdlEnvironmentVariable(GpuDriverVariable, null);
            var started = StartAHostOn(NoSuchDriver);
            var line = started.Logged.Single();

            Assert.Multiple(() =>
            {
                Assert.That(started.Start.AskedFor, Is.EqualTo(NoSuchDriver));
                Assert.That(started.Start.FellBack, Is.True);
                Assert.That(started.Start.Used, Is.EqualTo(App.GpuDrivers[0]));
                Assert.That(
                    line,
                    Does.StartWith(
                        $"{GpuStartLine} {started.Start.Used}, asked for {NoSuchDriver}, after {NoSuchDriver} failed: "));
                Assert.That(line, Does.Contain($"{NoSuchDriver} unsupported!"));
            });
        }
        finally
        {
            SetSdlEnvironmentVariable(GpuDriverVariable, driverFromTheShell);
        }
    }

    // Every host writes the line, chosen driver or not: a report of a run that came up on an unexpected
    // backend is read off the log of a game nobody configured.
    [Test]
    public void GameHost_WithNoChosenGpuDriver_StillLogsTheDriverItCameUpOn()
    {
        var started = StartAHostOn(null);
        var line = started.Logged.Single();

        Assert.Multiple(() =>
        {
            Assert.That(started.Backend, Is.EqualTo(started.Start.Used));
            Assert.That(line, Does.StartWith($"{GpuStartLine} {started.Start.Used}, asked for "));
        });
    }

    // Starts a host on one chosen driver and closes it again, giving back what it reported and what it wrote:
    // the log is read once the host and the log are closed, and closing them here rather than in a test keeps
    // a failed assertion from leaving SDL running for the next test.
    private static (GpuStart Start, string? Backend, string?[] Logged) StartAHostOn(string? chosen)
    {
        using var stream = new MemoryStream();
        GpuStart start;
        string? backend;
        using (var log = new JsonLinesLog(stream, 0, LogLevel.Information))
        using (var host = new GameHost(
            log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8,
            chosenGpuDriver: chosen))
        {
            start = host.GpuStart;
            backend = host.GpuBackend;
        }

        return (start, backend, Messages(stream, GpuStartLine));
    }

    // SDL reads its hints from its own copy of the process's environment, not from .NET's, so a driver named
    // in the shell is taken away and put back here the way App itself reads it.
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
