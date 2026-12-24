// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.RenderSmoke;

/// <summary>
/// Draws without a window and says what it found: clears an offscreen target on the GPU, reads every pixel
/// back and writes a JSON report. It owns its main thread, which a test does not (macOS creates a GPU device
/// only there), so it is what a build server runs to show whether it can render. It then draws a textured
/// quad with the engine's first shader pair and checks that too. The report times each frame where the GPU
/// finishes it; <c>--clears</c> gives every frame of the clear's loop that many clears, heavy work for the GPU
/// alone.
/// <c>dotnet run -c Release --project src/Economicon.RenderSmoke</c>.
/// </summary>
public static class Program
{
    public static int Main(string[] args) => args switch
    {
        ["--host", .. var hosted] => RunHosted(hosted),
        _ => Run(args, Console.Out, Console.Error),
    };

    private static int RunHosted(string[] args)
    {
        if (HostOptions.Parse(args) is not { } options)
        {
            Console.Error.WriteLine($"{HostOptions.Usage}. Got: --host {string.Join(' ', args)}");
            return ExitCode.UsageError;
        }

        return HostSmoke.Run(options);
    }

    /// <summary>Runs one command line, writing to the given streams, and returns its exit code.</summary>
    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        if (SmokeOptions.Parse(args) is not { } options)
        {
            error.WriteLine($"{SmokeOptions.Usage}. Got: {string.Join(' ', args)}");
            return ExitCode.UsageError;
        }

        var report = SmokeRun.OnItsOwnApp(options.GpuDriver, options.Width, options.Height, options.ClearsPerFrame);
        var json = report.ToJson();
        var path = Path.GetFullPath(options.Report);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, json);

        if (report.Error is not null)
        {
            error.WriteLine(report.Error);
        }

        // The report itself too: a build server's log then shows it without the artifact being opened.
        output.WriteLine(json);
        output.WriteLine($"Report: {path}");
        return ExitCodeFor(report);
    }

    /// <summary>
    /// What a finished run's exit code is: 3 when SDL stopped it, 1 when a pixel was wrong or a frame
    /// allocated, of the clear or of the quad, else 0.
    /// </summary>
    public static int ExitCodeFor(SmokeReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        if (report.Error is not null)
        {
            return ExitCode.SdlFailed;
        }

        var clearIsRight = report.PixelChecks.All(check => check.Passed) && report.AllocatedBytesPerFrame == 0;
        var quadIsRight = report.Quad is not { } quad
            || (quad.PixelChecks.All(check => check.Passed) && quad.AllocatedBytesPerFrame == 0);
        return clearIsRight && quadIsRight ? ExitCode.Ok : ExitCode.CheckFailed;
    }
}
