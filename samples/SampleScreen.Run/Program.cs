// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Platform;

namespace SampleScreen.Run;

/// <summary>
/// Runs the sample screen and writes one line of JSON saying what it drew. It owns its main thread, which a
/// test does not (macOS creates a GPU device only there), so this is what shows the screen really renders.
/// <c>dotnet run -c Release --project samples/SampleScreen.Run -- --capture screen.png</c> writes a picture;
/// <c>-- --window --show</c> opens one and draws until it is closed.
/// </summary>
internal static class Program
{
    /// <summary>How long a run waits for the screen's first publication before it gives up.</summary>
    public static TimeSpan LongestWait => TimeSpan.FromSeconds(30);

    public static int Main(string[] args) => Run(args, Console.Out, Console.Error);

    /// <summary>
    /// Runs one command line, writing to the given streams, and returns the code it exits with. A run that
    /// did not draw the screen writes no picture, so a failure is never read as a screen that was empty. The
    /// pack is the one beside the program unless <paramref name="content"/> names another folder of packs.
    /// </summary>
    public static int Run(string[] args, TextWriter output, TextWriter error, string? content = null)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        if (SampleScreenArguments.Parse(args, out var refusal) is not { } arguments)
        {
            error.WriteLine(refusal);
            return ExitCode.UsageError;
        }

        // The top of the program, where a failure becomes a message and a code instead of a stack trace.
        try
        {
            var report = SampleScreenRun.Draw(
                arguments, LongestWait, content ?? SampleScreenRun.BesideTheProgram, error);
            output.WriteLine(report.ToJson());
            if (report.Complete)
            {
                return ExitCode.Ok;
            }

            error.WriteLine(WhatItDrewInstead(report));
            return ExitCode.CheckFailed;
        }
        catch (DllNotFoundException unavailable)
        {
            error.WriteLine($"The sample screen cannot render on this machine: {unavailable.Message}");
            return ExitCode.SdlFailed;
        }
        catch (PlatformException unavailable)
        {
            error.WriteLine($"The sample screen cannot render on this machine: {unavailable.Message}");
            return ExitCode.SdlFailed;
        }
        catch (InvalidOperationException refused)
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

    // What an incomplete run got as far as drawing, so a screen that opened without widgets or never saw a
    // publication can be told from one that never started.
    private static string WhatItDrewInstead(SampleScreenReport report) =>
        $"The sample laid out {report.Widgets} widgets of screen '{report.Screen}' showing tick "
        + $"{report.PublicationTick?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "none"}, "
        + $"and tick {report.RequestedTick} was asked for, in {report.Frames} frames. No picture was written.";

    // Writing the picture is the last thing a run does, so a destination the file system refuses only once it
    // is opened (a file another program holds, a folder that denies the write) costs a drawn screen. Both
    // failures read the same, because to whoever asked for the picture they are the same failure.
    private static string CouldNotWrite(SampleScreenArguments arguments, Exception destination) =>
        $"The sample drew its screen but could not write '{arguments.Capture}': {destination.Message}";
}
