// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Host;
using Mercator.Platform;

namespace SampleScene.Run;

/// <summary>
/// Runs the sample and writes one line of JSON saying what it drew. It owns its main thread, which a test
/// does not (macOS creates a GPU device only there), so this is what shows the sample really renders.
/// <c>dotnet run -c Release --project samples/SampleScene.Run -- --capture scene.png</c> writes a picture;
/// <c>-- --window</c> opens one and draws until it is closed.
/// </summary>
internal static class Program
{
    /// <summary>How many frames a run draws before it reports, however early the scene is ready.</summary>
    public const int Frames = 4;

    /// <summary>How long a run waits for the figures' picture to reach the GPU before it gives up.</summary>
    public static TimeSpan LongestUploadWait => TimeSpan.FromSeconds(30);

    /// <summary>
    /// How much of the run's log a crash report may hold, in bytes and in lines. A start and the ticks around
    /// a crash, with room for what the engine says between them, and small enough that a dying process writes
    /// it in a moment.
    /// </summary>
    private const int RecentLogBytes = 64 * 1024;

    private const int RecentLogLines = 512;

    public static int Main(string[] args) => Run(args, Console.Out, Console.Error);

    /// <summary>
    /// Runs one command line, writing to the given streams, and returns the code it exits with. A run that did
    /// not draw the whole scene writes no picture, so a failure is never read as a scene that was empty. The
    /// packs are the ones beside the program unless <paramref name="content"/> names another folder of them.
    /// </summary>
    public static int Run(string[] args, TextWriter output, TextWriter error, string? content = null)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        if (SampleSceneArguments.Parse(args, out var refusal) is not { } arguments)
        {
            error.WriteLine(refusal);
            return ExitCode.UsageError;
        }

        // Before anything else the run does, so that a failure while its packs load leaves a report too. A
        // run whose line named no reports folder gets none, keeps none of its log in memory, and goes on
        // exactly as it did before.
        var ticks = new TheTickTheRunReached();
        var recentLog = arguments.Reports is null
            ? null
            : new Mercator.Core.RecentLines(RecentLogBytes, RecentLogLines);
        using var guard = TheCrashGuardOfTheSample.InstalledFor(arguments, output, ticks, recentLog);
        if (guard is null)
        {
            return WhatTheRunCameTo(arguments, output, error, content, guard: null, ticks, recentLog: null);
        }

        // The guard goes outside the program's own catches, not inside them: a failure this program answers
        // with a message and a code is no crash, and only what nothing here caught leaves a report naming the
        // frame thread and ends the process with it. OnThread returns only where the run came to a code.
        var code = ExitCode.CheckFailed;
        guard.OnThread(
            Mercator.Reports.EngineThread.Frame,
            () => code = WhatTheRunCameTo(arguments, output, error, content, guard, ticks, recentLog));
        return code;
    }

    // What one run of the sample comes to: the code it exits with, and the message for whatever it could not
    // do. The top of the program, where a failure it knows becomes a message and a code instead of a stack
    // trace.
    private static int WhatTheRunCameTo(
        SampleSceneArguments arguments,
        TextWriter output,
        TextWriter error,
        string? content,
        Mercator.Reports.CrashGuard? guard,
        TheTickTheRunReached ticks,
        Mercator.Core.RecentLines? recentLog)
    {
        try
        {
            // What a caller handed in wins over the line: a test harness names the content it copied, and a
            // run started from a command line names its own with --content.
            var where = content ?? arguments.Content ?? SampleSceneRun.BesideTheProgram;
            if (arguments.Record is not null)
            {
                return Recorded(SampleSceneRun.Record(arguments, where), output, error);
            }

            var drawn = SampleSceneRun.Draw(
                arguments, Frames, LongestUploadWait, error, where, guard, ticks, recentLog, ModeOf(arguments));
            return Reported(drawn, output, error);
        }
        catch (DllNotFoundException unavailable)
        {
            error.WriteLine($"The sample cannot render on this machine: {unavailable.Message}");
            return ExitCode.SdlFailed;
        }
        catch (PlatformException unavailable)
        {
            error.WriteLine($"The sample cannot render on this machine: {unavailable.Message}");
            return ExitCode.SdlFailed;
        }
        // Not a failure an engine thread handed over: those are crashes, and a run with a guard leaves a
        // report for them instead (SimulationDriver.Crashes, CrashOnPurpose). What is left is what this
        // program refuses itself - packs it could not load, a scene that was not ready in time.
        catch (InvalidOperationException refused)
            when (Mercator.Reports.ThreadAFailureCameFrom.Of(refused) is null)
        {
            error.WriteLine(refused.Message);
            return ExitCode.CheckFailed;
        }
        catch (IOException destination)
        {
            error.WriteLine(CouldNotWrite(arguments, destination));
            return ExitCode.CheckFailed;
        }
        catch (UnauthorizedAccessException destination)
        {
            error.WriteLine(CouldNotWrite(arguments, destination));
            return ExitCode.CheckFailed;
        }
    }

    // The run's mod-development mode, declared over a settings registry of this program's own and turned
    // on where the line asked for it. The launch option goes through the same engine call a game's settings
    // screen makes, so there is one switch and one reader of it (ModDevelopmentMode).
    private static int Recorded(RecordingStatus recording, TextWriter output, TextWriter error)
    {
        var finished = recording.State == RecordingState.Finished;
        (finished ? output : error).WriteLine(recording.ToString());
        return finished ? ExitCode.Ok : ExitCode.CheckFailed;
    }

    private static ModDevelopmentMode ModeOf(SampleSceneArguments arguments)
    {
        var mode = new ModDevelopmentMode(new PlayerSettings());
        if (arguments.ModDevelopment)
        {
            _ = mode.TurnOn();
        }

        return mode;
    }

    // What a run that drew says for itself: the report as one line of JSON, and a code saying whether the
    // scene it drew was whole.
    private static int Reported(SampleSceneReport report, TextWriter output, TextWriter error)
    {
        output.WriteLine(report.ToJson());
        if (report.Complete)
        {
            return ExitCode.Ok;
        }

        error.WriteLine(WhatItDrewInstead(report));
        return ExitCode.CheckFailed;
    }

    // What an incomplete run got as far as drawing, so a scene short a figure or a glyph can be told from one
    // that never started, and a scrubbing run that lost its recording from one that drew nothing.
    private static string WhatItDrewInstead(SampleSceneReport report) =>
        report.Scrubbing is { } playback
            ? $"The sample scrubbed '{playback.Recording}' as far as tick {playback.Tick} of "
                + $"{playback.LastTick}: {playback.Stopped ?? "no recording was opened."}"
            : WhatSceneItDrewInstead(report);

    private static string WhatSceneItDrewInstead(SampleSceneReport report) =>
        $"The sample drew {report.FiguresDrawn} of {SampleSceneReport.Figures} figures and "
        + $"{report.GlyphsDrawn} glyphs of tick {report.PublicationTick}, with {report.GlyphsPending} "
        + $"still to come, in {report.Frames} frames. No picture was written.";

    // Writing the picture is the last thing a run does, so a destination the file system refuses only once it
    // is opened (a file another program holds, a folder that denies the write) costs a drawn scene. Both
    // failures read the same, because to whoever asked for the picture they are the same failure.
    private static string CouldNotWrite(SampleSceneArguments arguments, Exception destination) =>
        $"The sample drew its scene but could not write '{arguments.Capture}': {destination.Message}";
}
