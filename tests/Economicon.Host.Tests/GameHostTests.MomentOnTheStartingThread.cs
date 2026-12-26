// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Core.Tests;
using Economicon.Moments;
using Economicon.Net;
using Economicon.Persistence;
using Economicon.Platform;
using Economicon.Render;
using Economicon.Reports;
using Economicon.Session;
using Economicon.Sim;
using Economicon.UI;
using Economicon.UI.Tests;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using TestMod;
using TestMod.Presentation;

namespace Economicon.Host.Tests;

/// <summary>
/// One whole moment report collected by a hosted game on the process's own starting thread, and read back
/// through <c>econ</c> from the bundle it left. This project's entry point runs the case there on every
/// system CI checks, macOS included, which makes a GPU device only on that thread
/// (<c>GameHostTests.Orders.Main</c>): a report's picture is read off that device, so this is the one place
/// the whole of it can be proven on all three (goal.md, <i>Gates and handoff</i>).
/// </summary>
public partial class GameHostTests
{
    /// <summary>The note the game submits, which the bundle and the CLI both have to carry back.</summary>
    private const string TheNoteOfTheMoment = "the floor went warm around the stove";

    /// <summary>What the game calls itself in the report, standing for a game's own version.</summary>
    private const string TheGameReporting = "the floor 1.0.0";

    /// <summary>How many ticks the floor is heated for before the moment is reported.</summary>
    private const int TicksBeforeTheMoment = 3;

    /// <summary>
    /// A report of a moment of the floor's own: the key the engine's report pack binds is pressed in a
    /// hosted game, the note is submitted, and the bundle the report's thread published is then read with
    /// <c>econ report list</c> and <c>econ report read</c>. The picture is decoded and the cell the floor
    /// drew is read out of its pixels, and the save is restored into a world of the same modules and stands
    /// at the tick the manifest says the copy was taken at: a bundle of four empty files would pass none of
    /// it.
    /// </summary>
    [Test]
    public void AMomentReported_ByAHostedGame_IsReadBackThroughEconWithTheCellsItDrewAndTheWorldItCopied()
    {
        var reports = Path.Combine(Path.GetTempPath(), "host-moment-" + Path.GetRandomFileName());
        Directory.CreateDirectory(reports);
        try
        {
            TheMomentReportedAndRead(reports);
        }
        finally
        {
            Directory.Delete(reports, recursive: true);
        }
    }

    // The case itself, with the reports folder a run of it writes into. Split from the test so the folder is
    // removed however the assertions end, and so the entry point can run the case with a folder of its own.
    private static void TheMomentReportedAndRead(string reports)
    {
        var limits = new MomentReportLimits();
        var recentLog = limits.NewRecentLog();
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information, 64, recentLog);
        using var metrics = new MetricSampler(8);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim(initialState: true);
        using var host = new GameHost(
            log, new RendererSettings(2, 64, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        var probe = new Probe(entered, release);
        var floor = new FloorView(3);
        probe.Connect = world => floor.Open(host, world);
        World? copied = null;
        PlaySession? playing = null;
        using var jobs = new JobScheduler(1);
        var network = new LoopbackNetwork(
            1, PlaySessionBuilder.DefaultMessageByteLimit, LoopbackNetwork.DefaultInboxByteCapacity);

        var (screens, themes) = TheReportPackLoadedInto(host, probe);
        using var requests = new MomentRequests(reports, TimeProvider.System, limits, recentLog);
        var box = new NoteBox(screens, themes, TimeProvider.System, new FixedAdvanceFontFace(), 13);
        var reporting = new MomentReporting(
            host,
            requests,
            box,
            new RunFacts { Game = TheGameReporting },
            new MachineFacts { System = "the system this case runs on" },
            tick => TheWorldCopied(tick, copied, playing),
            log.CreateLogger("economicon.moments"));
        host.InputStep = reporting.WhatTheReportTook;
        host.StartSimulation(
            1,
            1,
            1,
            scheduler =>
            {
                var (port, world, session) = TheFloorsWorld(log, metrics, scheduler, network.PeerAt(0), probe);
                (copied, playing) = (world, session);
                return port;
            },
            new Clock());
        host.QueueSpeed(0);
        Applied(host, 0, 0);
        host.QueueStep(TicksBeforeTheMoment);
        Stepped(host, TicksBeforeTheMoment);

        // Frames before the press, so the floor it drew is what the picture of the moment holds.
        AFrame(host);
        AFrame(host);
        host.Injection.PressKey(TheKeyTheReportPackBinds(host));
        AFrame(host);
        Assert.That(reporting.Collecting, Is.Not.Null, reporting.Refused ?? "the press began no report");
        var folder = reporting.Collecting!.Report.Folder;
        reporting.Submit(TheNoteOfTheMoment);
        FramesUntilTheReportEnds(host, reporting);

        Assert.That(reporting.TheReport?.Ended, Is.EqualTo(HowAMomentEnded.Published), reporting.TheReport?.Why);
        TheBundleHoldsTheMoment(folder);
        EconReadsTheMoment(reports, Path.GetFileName(folder));
    }

    // The engine's report pack, loaded into the host's own bindings the way a game loads it: the def types
    // registered through modules, and the theme and screen libraries' stages attached to the load. The key a
    // report is collected on is written down in that pack and nowhere in code.
    private static (ScreenLibrary Screens, ThemeLibrary Themes) TheReportPackLoadedInto(GameHost host, Probe probe)
    {
        var views = new ViewModelTypes();
        NoteBox.RegisterTheViewModel(views);
        var screens = new ScreenLibrary(new WidgetTypes(), views);
        var themes = new ThemeLibrary();
        using var packs = PackSet.Open([MomentReporting.PackFolder]);
        var load = ContentLoad.Of(
            packs,
            ModuleDefTypes.Of(probe, new UI.Tests.ScreenModule(), new ThemeModule()),
            new RuleValueCatalogue([]),
            themes.Load,
            screens.Load,
            host.Bindings.Load);
        Assert.That(
            load.Errors.Select(fault => fault.Message),
            Is.Empty,
            "the engine's report pack loads into a game's own libraries");
        return (screens, themes);
    }

    // The world the moment is of: the mod's floor, which heats cell by cell and publishes what each has
    // reached, so the picture of the moment holds numbers a reader can check against the floor's own
    // arithmetic. The world and the session are answered beside the port, because the copy a report carries
    // is taken from them on the thread that advances them.
    private static (SessionPort Port, World World, PlaySession Session) TheFloorsWorld(
        JsonLinesLog log, MetricSampler metrics, JobScheduler jobs, ITransport transport, Probe probe)
    {
        var world = new WorldBuilder([probe, new FloorModule()])
        {
            Seed = new WorldSeed(1),
            Time = TimeProvider.System,
            Log = log,
            Metrics = metrics,
            Profiler = new Profiler(TimeProvider.System, 8),
            Jobs = jobs,
            ChunkSize = 16,
            MaximumLiveEntityIds = 16,
            TimedTickCapacity = 1,
        }.Build();
        probe.Connect?.Invoke(world);
        var session = new PlaySessionBuilder(world, transport)
        {
            SlotCount = 1,
            TurnDelay = 1,
            CommandTypes = [probe.Id],
        }.Build();
        return (
            new SessionPort(session.TryAdvance, session.Submit, () => session.Tick, world.StateHashNow),
            world,
            session);
    }

    // The copy of the world a report carries, taken on the simulation's own thread between two ticks: the
    // snapshot and the saved stores are copies and the writing is left to the report's thread.
    private static StateOfTheMoment TheWorldCopied(long tick, World? world, PlaySession? session)
    {
        if (world is null || session is null)
        {
            return new StateOfTheMoment(tick, Write: null, NotCopied: "the game had not built its world yet");
        }

        var contents = new SaveContents
        {
            Snapshot = WorldSnapshot.Of(world),
            Modules = SavedModule.AllOf(world),
            Stores = SavedStoreVersion.AllOf(world),
            Session = session.StateToSave(),
        };
        return new StateOfTheMoment(tick, to => SaveWriter.Write(to, contents), NotCopied: null);
    }

    // What the bundle holds: the picture decoded cell by cell against the floor's own warmth, and the save
    // restored into a world of the same modules at the tick the manifest names.
    private static void TheBundleHoldsTheMoment(string folder)
    {
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, MomentReport.FileName)));
        var picture = manifest.RootElement.GetProperty("picture");
        var shown = picture.GetProperty("shownTick").GetInt64();
        var drawn = PngFile.Read(File.ReadAllBytes(Path.Combine(folder, MomentReport.PictureFileName)));
        var warmth = FloorModule.WarmthAfter(shown + 1);

        Assert.Multiple(() =>
        {
            Assert.That((drawn.Width, drawn.Height), Is.EqualTo((8, 8)));
            Assert.That(manifest.RootElement.GetProperty("note").GetString(), Is.EqualTo(TheNoteOfTheMoment));
            Assert.That(
                drawn.Pixels[0],
                Is.EqualTo(byte.CreateSaturating(warmth[0])),
                "the first cell of the floor, in the red its own arithmetic says it had reached");
            Assert.That(warmth[0], Is.GreaterThan(0), "the floor had been heating before the moment");
        });

        TheSaveRestores(folder, manifest.RootElement.GetProperty("save").GetProperty("tick").GetInt64());
    }

    // The save in the bundle, restored into a world of the same modules: it stands at the tick the manifest
    // says the copy was taken at, which a save of nothing would not.
    private static void TheSaveRestores(string folder, long tick)
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var jobs = new JobScheduler(1);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim(initialState: true);
        var restored = new WorldBuilder([new Probe(entered, release), new FloorModule()])
        {
            Seed = new WorldSeed(1),
            Time = TimeProvider.System,
            Log = log,
            Metrics = metrics,
            Profiler = new Profiler(TimeProvider.System, 8),
            Jobs = jobs,
            ChunkSize = 16,
            MaximumLiveEntityIds = 16,
            TimedTickCapacity = 1,
        }.Build();
        using var save = File.OpenRead(Path.Combine(folder, MomentReport.SaveFileName));
        var load = new SaveLoad(save, restored, new SaveReadLimits());

        Assert.That(load.ReadTheSave(), Is.Null, "nothing the save needs is missing");
        load.RestoreTheWorld();
        Assert.That(restored.Tick, Is.EqualTo(tick), "the restored world stands at the copy's own tick");
    }

    // The same bundle through the path an agent takes: econ's own report commands, run in this process with
    // no graphics and no game behind them.
    private static void EconReadsTheMoment(string reports, string id)
    {
        var listed = EconSaid("report", "list", "--reports", reports, "--json");
        var read = EconSaid("report", "read", id, "--reports", reports, "--json");

        using var listing = JsonDocument.Parse(listed);
        using var one = JsonDocument.Parse(read);
        var only = listing.RootElement.GetProperty("shown").EnumerateArray().Single();
        var manifest = one.RootElement.GetProperty("manifest");
        var artifacts = one.RootElement.GetProperty("artifacts").EnumerateArray().ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(only.GetProperty("id").GetString(), Is.EqualTo(id));
            Assert.That(only.GetProperty("kind").GetString(), Is.EqualTo("moment"));
            Assert.That(only.GetProperty("game").GetString(), Is.EqualTo(TheGameReporting));
            Assert.That(only.GetProperty("note").GetString(), Is.EqualTo(TheNoteOfTheMoment));
            Assert.That(one.RootElement.GetProperty("finished").GetBoolean(), Is.True);
            Assert.That(
                manifest.GetProperty("note").GetString(),
                Is.EqualTo(TheNoteOfTheMoment),
                "reading the report gives the whole note");
            Assert.That(
                manifest.GetProperty("save").GetProperty("ticksAfterThePicture").GetInt64(),
                Is.EqualTo(
                    manifest.GetProperty("save").GetProperty("tick").GetInt64()
                    - manifest.GetProperty("picture").GetProperty("shownTick").GetInt64()),
                "the picture's publication and the copy's tick are kept apart");
            Assert.That(
                artifacts.Select(artifact => artifact.GetProperty("name").GetString()),
                Has.Member(MomentReport.PictureFileName));
            Assert.That(
                artifacts.Select(artifact => artifact.GetProperty("path").GetString()),
                Has.All.StartsWith(Path.Combine(reports, id)),
                "the picture and the save are named by their paths and never printed");
        });
    }

    private static string EconSaid(params string[] arguments)
    {
        var output = new StringWriter();
        var error = new StringWriter();

        var code = Cli.Program.Run(arguments, output, error, TimeProvider.System);

        Assert.That(code, Is.Zero, $"econ {string.Join(' ', arguments)}: {error}{output}");
        return output.ToString();
    }

    private static Key TheKeyTheReportPackBinds(GameHost host) =>
        host.Bindings.TryKey(MomentReporting.ReportAction, out var key)
            ? key
            : throw new InvalidOperationException(
                $"No loaded pack binds a key to {MomentReporting.ReportAction}, so there is none to press.");

    private static void AFrame(GameHost host)
    {
        host.NextFrame(new Rgba(0, 0, 0, 255));
        host.WaitForFrame();
    }

    // Frames until the report's own thread has published the bundle or given it up. A report takes
    // milliseconds on a quiet PC; the bound is far past what one takes on a build server.
    private static void FramesUntilTheReportEnds(GameHost host, MomentReporting reporting)
    {
        var waited = System.Diagnostics.Stopwatch.StartNew();
        while (reporting.TheReport?.Ended is null && waited.Elapsed < TimeSpan.FromSeconds(60))
        {
            AFrame(host);
        }
    }
}
