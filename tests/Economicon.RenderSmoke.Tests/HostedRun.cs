// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Host;
using Economicon.Render;
using Microsoft.Extensions.Logging;

namespace Economicon.RenderSmoke.Tests;

/// <summary>
/// A real offscreen host running the one world a hosted run has, driven exactly as a controlled run drives
/// it. Built per test: the host belongs to the thread that made it, and NUnit may run a fixture's set-up on
/// another thread than its tests.
/// </summary>
internal sealed class HostedRun : IDisposable
{
    private readonly JsonLinesLog _log = new(Stream.Null, 0, LogLevel.Information);
    private readonly MetricSampler _metrics = new(8);

    internal HostedRun()
    {
        Host = new GameHost(_log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        Ticks = new DrivenTicks(Host, new Rgba(32, 64, 128, 255));
        Host.StartSimulation(1, 16, 128, jobs => HostSmoke.OneWorldOnItsOwn(_log, _metrics, jobs));
    }

    internal GameHost Host { get; }

    internal DrivenTicks Ticks { get; }

    public void Dispose()
    {
        Host.Dispose();
        _metrics.Dispose();
        _log.Dispose();
    }
}
