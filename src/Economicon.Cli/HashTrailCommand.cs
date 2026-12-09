// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The verb <c>econ hash-trail &lt;trail&gt; --out &lt;file&gt;</c>: writes one trail's exact results to the
/// file it is given, for CI to compare byte for byte between Windows, Linux, macOS and the native build. The
/// bytes go to the file and never to standard output: a shell redirect can change a line ending or re-encode
/// a stream, and a trail two machines compare may carry neither. <see cref="Program"/> dispatches to it.
/// </summary>
internal static class HashTrailCommand
{
    private const string Usage =
        "Usage: econ hash-trail <trail> --out <file>. Trails: " + EngineTrail.Name
        + ". Exit codes: 0 the trail was written, 2 a usage error, 3 the trail could not be written.";

    // The trail first, then the options, as the usage line says and as econ bench reads its suite: a word
    // starting with '-' in the trail's place is a mistyped option and not a trail nothing belongs to.
    internal static int Run(string[] options, TextWriter output, TextWriter error)
    {
        if (options is not [var trail, .. var afterTheTrail]
            || !string.Equals(trail, EngineTrail.Name, StringComparison.Ordinal))
        {
            return UsageError(error, options);
        }

        if (WhereItWasAskedToWrite(afterTheTrail) is not { } path)
        {
            return UsageError(error, options);
        }

        return Write(trail, path, output, error);
    }

    /// <summary>
    /// The path <c>--out</c> named, or none when an option is not one of this verb's or the path is missing.
    /// </summary>
    private static string? WhereItWasAskedToWrite(string[] afterTheTrail)
    {
        string? path = null;
        var rest = afterTheTrail.AsSpan();
        while (rest.Length > 0)
        {
            switch (rest)
            {
                case ["--out", var file, ..]:
                    path = file;
                    rest = rest[2..];
                    break;
                default:
                    return null;
            }
        }

        return path;
    }

    private static int Write(string trail, string path, TextWriter output, TextWriter error)
    {
        long bytes;
        try
        {
            using var file = File.Create(path);
            HashTrail.Write(file, EngineTrail.Sections());
            bytes = file.Length;
        }
        catch (IOException failure)
        {
            return CouldNotWrite(error, path, failure.Message);
        }
        catch (UnauthorizedAccessException failure)
        {
            return CouldNotWrite(error, path, failure.Message);
        }

        output.WriteLine($"Trail {trail} written to {path} ({bytes} bytes)");

        return ExitCode.Ok;
    }

    private static int UsageError(TextWriter error, string[] options)
    {
        error.WriteLine($"{Usage} Got: econ hash-trail {string.Join(' ', options)}");

        return ExitCode.UsageError;
    }

    private static int CouldNotWrite(TextWriter error, string path, string reason)
    {
        error.WriteLine($"The trail could not be written to '{path}': {reason}");

        return ExitCode.EngineError;
    }
}
