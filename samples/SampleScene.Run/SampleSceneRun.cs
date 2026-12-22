// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Host;
using Economicon.Net;
using Economicon.Render;
using Economicon.Session;
using Economicon.Sim;
using SampleBasePack;
using SampleScene.Presentation;

namespace SampleScene.Run;

/// <summary>
/// The sample game, composed the way a game's own executable composes one: the packs beside the program, a
/// world holding the sample's scene module, a session the sim advances through, and a host whose view draws
/// the figures the scene publishes as sprites out of those packs.
/// </summary>
internal static class SampleSceneRun
{
    /// <summary>How wide the picture is, in pixels: the scene's box with room to walk out of it.</summary>
    public const int Width = 256;

    /// <summary>How tall the picture is, in pixels.</summary>
    public const int Height = 128;

    /// <summary>What the picture is painted over where no figure stands.</summary>
    public static Rgba Background => new(12, 12, 12, 255);

    /// <summary>
    /// Where the program's content sits: beside the program itself, never relative to the folder it was
    /// started from, so a run from anywhere finds the same packs.
    /// </summary>
    public static string ContentRoot => Path.Combine(AppContext.BaseDirectory, "samples", "SampleBasePack", "pack");

    /// <summary>
    /// Runs the sample without a window for <paramref name="frames"/> frames and says what it drew. It draws
    /// on until the figures' picture has reached the GPU or <paramref name="longestWait"/> has passed, so a
    /// report of no sprites means the picture never arrived and not that the frame was early.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Fewer than one frame.</exception>
    /// <exception cref="InvalidOperationException">The packs beside the program could not be loaded.</exception>
    public static SampleSceneReport Draw(int frames, TimeSpan longestWait)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(frames, 1);
        using var log = new JsonLinesLog(Stream.Null, 0, Microsoft.Extensions.Logging.LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var packs = PackSet.Open([ContentRoot]);
        if (!packs.Ok)
        {
            throw new InvalidOperationException(
                $"The sample's packs under '{ContentRoot}' could not be loaded: "
                + string.Join("; ", packs.Errors.Select(error => error.Message)));
        }

        var view = new SceneView(SampleSceneModule.DefaultFigures, PublicationHandover<PublishedSceneFigure>.MinimumBufferCount);
        using var host = new GameHost(
            log,
            new RendererSettings(FramesInFlight: 2, SpritesPerFrame: SampleSceneModule.DefaultFigures, RendererSettings.DefaultUploadBytesPerFrame),
            Width,
            Height,
            art: new PackArt(packs.Lookup).Open);
        host.StartSimulation(1, 16, 128, jobs => Start(host, view, log, metrics, jobs));
        var report = DrawUntilDrawn(host, view, frames, longestWait);
        return new SampleSceneReport(
            ContentRoot,
            [.. packs.Packs.Select(pack => pack.Manifest.Id)],
            Width,
            Height,
            frames,
            report.SpritesDrawn,
            report.SpritesSkipped,
            view.ShownTick);
    }

    // The view is opened where the world is built, on the thread that owns it, which is where a module's own
    // connect hook runs: the subscription has to be in place before the world's first publish.
    private static SessionPort Start(GameHost host, SceneView view, JsonLinesLog log, MetricSampler metrics, JobScheduler jobs)
    {
        var world = new WorldBuilder([new SampleSceneModule()])
        {
            Seed = new WorldSeed(1),
            Time = TimeProvider.System,
            Log = log,
            Metrics = metrics,
            Jobs = jobs,
            Profiler = new Profiler(TimeProvider.System, 8),
            ChunkSize = 16,
            MaximumLiveEntityIds = SampleSceneModule.DefaultFigures,
            TimedTickCapacity = 1,
        }.Build();
        view.Open(host, world);
        var network = new LoopbackNetwork(
            1, PlaySessionBuilder.DefaultMessageByteLimit, LoopbackNetwork.DefaultInboxByteCapacity);
        var session = new PlaySessionBuilder(world, network.PeerAt(0))
        {
            SlotCount = 1,
            TurnDelay = 1,
            CommandTypes = [SampleSceneModule.Recolour],
        }.Build();
        return new SessionPort(session.TryAdvance, session.Submit, () => session.Tick);
    }

    private static FrameReport DrawUntilDrawn(GameHost host, SceneView view, int frames, TimeSpan longestWait)
    {
        var waited = Stopwatch.StartNew();
        FrameReport report;
        var drawn = 0;
        do
        {
            report = host.NextFrame(Background);
            drawn++;
        }
        while ((drawn < frames || report.SpritesDrawn == 0 || view.ShownTick is null)
            && report.TexturesFailed == 0
            && waited.Elapsed < longestWait);

        return report;
    }
}
