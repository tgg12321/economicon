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
    /// packs are the ones beside the program unless the line named another folder of them.
    /// </summary>
    public static int Run(string[] args, TextWriter output, TextWriter error)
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
            return WhatItDrew(arguments, output, error);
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
        catch (ArgumentException shortage)
        {
            // A frame of the screen the loaded packs declare did not fit the draw list this program sized
            // for it. The room comes from the screen that was opened, so a pack reaches this only by drawing
            // more of something than the sample counted - more table rows than its own row height gives, say.
            // The engine names what fell short and by how much; the sample says whose failure it is, because
            // a stack trace tells whoever wrote the pack nothing about their pack.
            error.WriteLine($"The sample screen could not draw the packs it loaded: {shortage.Message}");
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

    // One run of the screen, and the code whoever started it reads: what it drew on the output stream as one
    // line of JSON, and a run that did not draw the whole screen named on the error stream beside it.
    private static int WhatItDrew(SampleScreenArguments arguments, TextWriter output, TextWriter error)
    {
        var report = SampleScreenRun.Draw(
            arguments, LongestWait, arguments.Content ?? SampleScreenRun.BesideTheProgram, error);
        output.WriteLine(report.ToJson());
        if (report.Complete)
        {
            return ExitCode.Ok;
        }

        error.WriteLine(report.WhatItDrewInstead);
        return ExitCode.CheckFailed;
    }

    // Writing the picture is the last thing a run does, so a destination the file system refuses only once it
    // is opened (a file another program holds, a folder that denies the write) costs a drawn screen. Both
    // failures read the same, because to whoever asked for the picture they are the same failure.
    private static string CouldNotWrite(SampleScreenArguments arguments, Exception destination) =>
        $"The sample drew its screen but could not write '{arguments.Capture}': {destination.Message}";
}
