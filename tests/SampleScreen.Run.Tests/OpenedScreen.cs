// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Platform;
using Economicon.Sim;
using Economicon.UI;
using Microsoft.Extensions.Logging;
using SampleScreen.Presentation;
using SampleScreenPack;

namespace SampleScreen.Run.Tests;

/// <summary>
/// The sample's screen opened over a world of the sample's own module, the way the program opens it: the
/// pack beside the program, the screens it declares, its font, and a view subscribed to all three of its
/// publications. One place, so a fixture over this screen says what it is testing and not how the sample is
/// composed.
/// </summary>
internal sealed class OpenedScreen : IDisposable
{
    private readonly JsonLinesLog _log;
    private readonly MetricSampler _metrics;
    private readonly JobScheduler _jobs;
    private readonly PackSet _packs;

    /// <summary>
    /// Opens the screen and the world behind it, with <paramref name="stepTheLines"/> as what a click on the
    /// screen's bound button orders, over the base pack alone or with the sample's data mod over it.
    /// </summary>
    public OpenedScreen(Action stepTheLines, bool modded = false)
    {
        _log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        _metrics = new MetricSampler(8);
        _jobs = new JobScheduler(1);
        _packs = SampleScreenRun.OpenPacks(modded, SampleScreenRun.BesideTheProgram);
        this.Keys = new InputBindings();
        var (screens, themes, _) = SampleScreenRun.TheScreensOf(_packs, this.Keys);
        var fonts = new FontLibrary(
            TrueTypeFonts.Read, SampleScreenRun.LargestFontBytes, _log.CreateLogger("engine:text"));
        var font = SampleScreenRun.TheFontOf(_packs, fonts);
        this.View = new ScreenView(
            screens,
            new NamespacedId(SampleScreenArguments.DefaultScreen),
            SampleScreenRun.TheFaceOf(fonts, font),
            SampleScreenRun.PixelSize,
            SampleScreenModule.DefaultLines,
            SampleScreenModule.DefaultEntries,
            PublicationHandover<PublishedLine>.MinimumBufferCount,
            themes.Resolve(SampleScreenRun.ScreenTheme),
            stepTheLines);
        this.World = new WorldBuilder([new SampleScreenModule()])
        {
            // One seed: nothing the sample's lines do is drawn from the world's randomness, so every run of
            // the same world reads the same values.
            Seed = new WorldSeed(1),
            Time = TimeProvider.System,
            Log = _log,
            Metrics = _metrics,
            Profiler = new Profiler(TimeProvider.System, 8),
            Jobs = _jobs,
            ChunkSize = 16,
            MaximumLiveEntityIds = SampleScreenModule.DefaultLines,
            TimedTickCapacity = 1,
        }.Build();
        this.View.SubscribeToLines(this.World);
        this.View.SubscribeToEntries(this.World);
        this.View.SubscribeToTheRange(this.World);
    }

    /// <summary>The screen as a frame lays it out, which a test reads and drives.</summary>
    public ScreenView View { get; }

    /// <summary>The keys the loaded packs bind, which say what each key of the keyboard means.</summary>
    public InputBindings Keys { get; }

    /// <summary>The world the screen's publications come out of.</summary>
    public World World { get; }

    public void Dispose()
    {
        _jobs.Dispose();
        _metrics.Dispose();
        _packs.Dispose();
        _log.Dispose();
    }
}
