// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;
using Mercator.Host;
using Mercator.Samples;
using Microsoft.Extensions.Logging;

namespace SampleScene.Run;

internal static partial class SampleSceneRun
{
    private const int LargestVideoMegabytes = 30;

    /// <summary>Records the scene from its first tick, at the speed a player sees it.</summary>
    public static RecordingStatus Record(SampleSceneArguments arguments, string content)
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information, LogLinesPerTick);
        using var metrics = new MetricSampler(8);
        using var packs = OpenPacks(arguments.Modded, content, inModDevelopment: false);
        using var host = TheHost(log, arguments, packs, windowed: false, inModDevelopment: false);
        var (_, view, loaded) = ThePresentationOfTheScene(packs, log, host.Bindings, sounds: null, inModDevelopment: false);
        using var loading = new GlyphWorkThread(() => view.SendGlyphsToTheGpu());
        host.StartSimulation(
            1, 16, 128,
            jobs => Start(
                host, view, log, metrics, jobs, arguments.Seed, loaded, clock: null, crash: null, guard: null,
                reportsFolder: null, moments: null, whileTheWorldIsBuilt: null),
            new RecordingClock());

        var settings = new RecordingSettings { LargestFileMegabytes = LargestVideoMegabytes };
        return host.RecordFrames(new FramesToRecord
        {
            Path = arguments.Record!,
            Frames = (long)arguments.Seconds * settings.PicturesPerSecond,
            Clear = Background,
            Settings = settings,
            StillWaitingFor = () =>
            {
                loading.WakeAndWait();
                ThrowIfTheGlyphsFailed(loading);
                return view.TextReport.GlyphsPending > 0 ? "letters of the scene's text" : null;
            },
        });
    }
}
