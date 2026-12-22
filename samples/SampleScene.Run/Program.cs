// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Platform;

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

    public static int Main(string[] args) => Run(args, Console.Out, Console.Error);

    /// <summary>
    /// Runs one command line, writing to the given streams, and returns the code it exits with. A run that did
    /// not draw the whole scene writes no picture, so a failure is never read as a scene that was empty.
    /// </summary>
    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        if (SampleSceneArguments.Parse(args, out var refusal) is not { } arguments)
        {
            error.WriteLine(refusal);
            return ExitCode.UsageError;
        }

        // The top of the program, where a failure becomes a message and a code instead of a stack trace.
        try
        {
            var report = SampleSceneRun.Draw(arguments, Frames, LongestUploadWait);
            output.WriteLine(report.ToJson());
            if (report.Complete)
            {
                return ExitCode.Ok;
            }

            error.WriteLine(
                $"The sample drew {report.FiguresDrawn} of {SampleSceneReport.Figures} figures and "
                + $"{report.GlyphsDrawn} glyphs of tick {report.PublicationTick}, with {report.GlyphsPending} "
                + $"still to come, in {report.Frames} frames. No picture was written.");
            return ExitCode.CheckFailed;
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
        catch (InvalidOperationException content)
        {
            error.WriteLine(content.Message);
            return ExitCode.CheckFailed;
        }
        catch (IOException destination)
        {
            error.WriteLine(
                $"The sample drew its scene but could not write '{arguments.Capture}': {destination.Message}");
            return ExitCode.CheckFailed;
        }
    }
}
