// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.DrivenHost;
using Economicon.Host;
using Economicon.Render;
using Economicon.Session;
using Microsoft.Extensions.Logging;

namespace Economicon.RenderSmoke.Tests;

/// <summary>
/// A real offscreen host showing the host check's own screen, driven exactly as a controlled run drives it:
/// every frame the run draws lays the screen out and serves whatever a client asked of it. Built per test,
/// because the host belongs to the thread that made it.
/// </summary>
internal sealed class DrivenScreenRun : IDisposable
{
    /// <summary>Big enough that every widget of the screen is laid out with room of its own.</summary>
    internal const int Width = 160;
    internal const int Height = 200;

    private readonly JsonLinesLog _log = new(Stream.Null, 0, LogLevel.Information);
    private readonly MetricSampler _metrics = new(8);

    internal DrivenScreenRun()
    {
        Host = new GameHost(
            _log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), Width, Height);
        try
        {
            Host.StartSimulation(1, 16, 128, jobs => HostSmoke.OneWorldOnItsOwn(_log, _metrics, jobs));
            Host.Commands.Add(
                CheckWorldModule.Order,
                CheckWorldModule.Load,
                static payload => payload.WriteByte(CheckWorldModule.CratesOrdered));
            Screen = new CheckScreen(Host.Commands, CheckWorldModule.Order, Width, Height);
            Ticks = new DrivenTicks(Host, Clear, ServeTheScreen);
            Methods = ScreenControl.MethodsFor(
                () => Screen.Reads,
                () => Screen.AtMilliseconds,
                () => Ticks.Draw(Clear),
                Screen.ClickAndGiveWhatIsBound);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>What every frame of this run starts as.</summary>
    internal static Rgba Clear { get; } = new(32, 64, 128, 255);

    internal GameHost Host { get; }

    internal CheckScreen Screen { get; } = null!;

    internal DrivenTicks Ticks { get; } = null!;

    /// <summary>The UI methods this run answers, built once as a serve builds them.</summary>
    internal IReadOnlyList<(string Name, ControlMethod Method)> Methods { get; } = [];

    /// <summary>The methods a client of this run may ask for its ticks and pictures.</summary>
    internal IReadOnlyList<(string Name, ControlMethod Method)> TickMethods(string runFolder) =>
        HostControl.MethodsFor(Ticks, Host.RequestStop, runFolder);

    public void Dispose()
    {
        Host.Dispose();
        Screen?.Dispose();
        _metrics.Dispose();
        _log.Dispose();
    }

    private void ServeTheScreen() => Screen.Serve(Width, Height, Host.Report.HostFrame);
}
