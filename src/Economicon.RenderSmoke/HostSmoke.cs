// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.DrivenHost;
using Economicon.Host;
using Economicon.Net;
using Economicon.Platform;
using Economicon.Render;
using Economicon.Session;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.RenderSmoke;

internal static class HostSmoke
{
    private static readonly Rgba FirstClear = new(32, 64, 128, 255);

    public static int Run(HostOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        using var log = new JsonLinesLog(Console.OpenStandardOutput(), 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        var settings = new RendererSettings(1, 1, RendererSettings.DefaultUploadBytesPerFrame);
        using var host = new GameHost(
            log, settings, 320, 180, "Economicon host check", options.Visible, focusable: false);
        // Every frame the run draws goes through here, and control only ever runs between two of them: a
        // client that gets an answer has had its request run on the thread that draws, not beside it.
        host.StartSimulation(4, 16, 128, jobs => OneWorldOnItsOwn(log, metrics, jobs));

        // The screen a client reads and drives, and only then: a run nobody is driving shows none, which is
        // also what lets the UI methods refuse a host with no screen open by name.
        using var screen = TheScreenOf(host, options.ControlFolder is not null);

        // Every frame the run draws serves the screen, the ones drawn while a request waits among them, so a
        // client that asked for the tree is answered however the run came to draw its next frame.
        var ticks = new DrivenTicks(
            host, FirstClear, screen is null ? null : () => Serve(host, screen));
        using var control = HostControl.AskedFor(
            options.ControlFolder,
            folder => MethodsOfAControlledRun(ticks, host, screen, folder),
            Console.Error);
        var frames = options.Visible ? 45 : 1;
        if (!CheckPicture(host, ticks, FirstClear, frames))
        {
            return ExitCode.CheckFailed;
        }

        if (options.Visible)
        {
            var before = host.Size;
            host.Resize(640, 360);
            if (!CheckPicture(host, ticks, new Rgba(32, 160, 112, 255), frames) || host.Size == before)
            {
                return ExitCode.CheckFailed;
            }
        }

        // A controlled host keeps drawing until a client stops it: the picture checks above have already
        // shown the frame path works, and from here the run is the client's to drive.
        return control is null ? CheckInputAndClose(host) : ServeUntilStopped(host, control, ticks);
    }

    /// <summary>
    /// The screen a controlled run serves, built over the host's own command map so a click on its bound
    /// button gives this world's command, or null for a run nobody drives.
    /// </summary>
    private static CheckScreen? TheScreenOf(GameHost host, bool controlled)
    {
        if (!controlled)
        {
            return null;
        }

        // After the simulation has started, which is what gives the host a command map at all, and before
        // the screen binds a button to the action this maps.
        host.Commands.Add(
            CheckWorldModule.Order,
            CheckWorldModule.Load,
            static payload => payload.WriteByte(CheckWorldModule.CratesOrdered));
        var (width, height) = host.Size;
        return new CheckScreen(host.Commands, CheckWorldModule.Order, width, height);
    }

    /// <summary>What a client of a controlled run may ask it: its ticks and pictures, and its screen.</summary>
    private static IReadOnlyList<(string Name, ControlMethod Method)> MethodsOfAControlledRun(
        DrivenTicks ticks, GameHost host, CheckScreen? screen, string runFolder) =>
        screen is not { } showing
            ? HostControl.MethodsFor(ticks, host.RequestStop, runFolder)
            :
            [
                .. HostControl.MethodsFor(ticks, host.RequestStop, runFolder),
                .. ScreenControl.MethodsFor(
                    () => showing.Reads,
                    () => showing.AtMilliseconds,
                    () => ticks.Draw(FirstClear),
                    showing.ClickAndGiveWhatIsBound),
            ];

    // The screen is laid out and served after each frame the run draws, which is where it stands still.
    private static void Serve(GameHost host, CheckScreen screen)
    {
        var (width, height) = host.Size;
        screen.Serve(width, height, host.Report.HostFrame);
    }

    /// <summary>The one world a hosted run plays, built as the run itself builds it.</summary>
    public static SessionPort OneWorldOnItsOwn(JsonLinesLog log, MetricSampler metrics, Core.Jobs.JobScheduler jobs)
    {
        var world = new WorldBuilder([new CheckWorldModule()])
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
        var network = new LoopbackNetwork(1, PlaySessionBuilder.DefaultMessageByteLimit,
            LoopbackNetwork.DefaultInboxByteCapacity);
        var session = new PlaySessionBuilder(world, network.PeerAt(0))
        {
            SlotCount = 1,
            TurnDelay = 1,
            CommandTypes = [CheckWorldModule.Load],
        }.Build();
        return new SessionPort(session.TryAdvance, session.Submit, () => session.Tick, world.StateHashNow);
    }

    private static int ServeUntilStopped(GameHost host, ControlServer control, DrivenTicks ticks)
    {
        while (!host.StopRequested && control.Failed is null)
        {
            ticks.Draw(FirstClear);
            control.RunWhatArrived();
        }

        if (control.Failed is null)
        {
            return ExitCode.Ok;
        }

        Console.Error.WriteLine(control.Failed);
        return ExitCode.CheckFailed;
    }

    private static int CheckInputAndClose(GameHost host)
    {
        using (var marker = new InputMarker(host))
        {
            if (!marker.CheckInput() || host.StopRequested)
            {
                return ExitCode.CheckFailed;
            }
        }

        if (!CheckTextInput(host))
        {
            return ExitCode.CheckFailed;
        }

        host.Injection.RequestClose();
        host.NextFrame(default);
        return host.StopRequested ? ExitCode.Ok : ExitCode.CheckFailed;
    }

    /// <summary>
    /// That the host starts text input on its real window while its interface says a field is being typed in,
    /// and stops it again the moment the player leaves the field: the system sends text only to a window that
    /// has asked for it, and an input method opens its composition window wherever it is on. This is the one
    /// check only a host with a window can make, which is why it lives in this program and not in the tests
    /// (work/m5-keyboard-text-entry/progress.md, T7).
    /// </summary>
    private static bool CheckTextInput(GameHost host)
    {
        var beingTyped = false;
        host.InputStep = _ => new TakenInput { TextIsBeingTyped = beingTyped };
        try
        {
            host.NextFrame(default);
            if (host.TextInputStarted)
            {
                Console.WriteLine("text input: FAIL, started before any field was typed in");
                return false;
            }

            beingTyped = true;
            host.NextFrame(default);
            if (!host.TextInputStarted)
            {
                Console.WriteLine("text input: FAIL, not started while a field is typed in");
                return false;
            }

            beingTyped = false;
            host.NextFrame(default);
            if (host.TextInputStarted)
            {
                Console.WriteLine("text input: FAIL, still started after the field was left");
                return false;
            }

            Console.WriteLine("text input: started with the field and stopped when it was left");
            return true;
        }
        finally
        {
            host.InputStep = null;
        }
    }

    private static bool CheckPicture(GameHost host, DrivenTicks ticks, Rgba colour, int frames)
    {
        for (var i = 0; i < frames; i++)
        {
            ticks.Draw(colour);
        }

        var (width, height) = host.Size;
        var pixels = new byte[width * height * OffscreenTarget.BytesPerPixel];
        host.ReadPixels(pixels);
        var check = PixelCheck.OfOneColour(
            $"{width}x{height}", pixels, colour.Red, colour.Green, colour.Blue, colour.Alpha);
        Console.WriteLine(check);
        return check.Passed;
    }
}
