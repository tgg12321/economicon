// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The verb <c>econ hash-trail &lt;trail&gt; --out &lt;file&gt; [--json]</c>: writes one trail's exact results
/// to the file it is given, for CI to compare byte for byte between Windows, Linux, macOS and the native
/// build. The bytes go to the file and never to standard output: a shell redirect can change a line ending or
/// re-encode a stream, and a trail two machines compare may carry neither. <see cref="Program"/> dispatches to
/// it, and hands it the sections a mod declared.
/// </summary>
internal static class HashTrailCommand
{
    // What the summary's line ends with, whatever newline the writer it is handed would choose.
    private const char LineFeed = '\n';

    private const string Usage =
        "Usage: econ hash-trail <trail> --out <file> [--json]. Trails: " + EngineTrail.Name + ", "
        + ContentTrail.Name
        + ". Exit codes: 0 the trail was written, 2 a usage error, 3 the trail could not be written.";

    // The trail first, then the options, as the usage line says and as econ bench reads its suite: a word
    // starting with '-' in the trail's place is a mistyped option and not a trail nothing belongs to.
    internal static int Run(
        string[] options, TextWriter output, TextWriter error, ReadOnlySpan<HashTrailSection> mods)
    {
        if (options is not [var trail, .. var afterTheTrail] || SectionsOf(trail) is not { } sections)
        {
            return UsageError(error, options);
        }

        if (WhatItWasAskedToWrite(afterTheTrail) is not { } asked)
        {
            return UsageError(error, options);
        }

        return Write(trail, sections, asked, output, error, mods);
    }

    // The trails econ writes, by the word the verb is given, and none for a word that is no trail of its
    // own. A mod's sections follow whichever trail was asked for, as they followed the one trail there was.
    private static HashTrailSection[]? SectionsOf(string trail) => trail switch
    {
        EngineTrail.Name => EngineTrail.Sections(),
        ContentTrail.Name => ContentTrail.Sections(),
        _ => null,
    };

    /// <summary>
    /// What the options after the trail asked for, or none when one of them is not this verb's or the path is
    /// missing.
    /// </summary>
    private static TrailToWrite? WhatItWasAskedToWrite(string[] afterTheTrail)
    {
        string? path = null;
        var json = false;
        var rest = afterTheTrail.AsSpan();
        while (rest.Length > 0)
        {
            switch (rest)
            {
                case ["--out", var file, ..]:
                    path = file;
                    rest = rest[2..];
                    break;
                case ["--json", ..]:
                    json = true;
                    rest = rest[1..];
                    break;
                default:
                    return null;
            }
        }

        return path is null ? null : new TrailToWrite(path, json);
    }

    private static int Write(
        string trail,
        HashTrailSection[] sections,
        TrailToWrite asked,
        TextWriter output,
        TextWriter error,
        ReadOnlySpan<HashTrailSection> mods)
    {
        string summary;
        try
        {
            long bytes;
            using (var file = File.Create(asked.Path))
            {
                HashTrail.Write(file, [.. sections, .. mods]);
                bytes = file.Length;
            }

            summary = asked.Json
                ? JsonSerializer.Serialize(
                    TrailSummary.Of(trail, asked.Path, File.ReadAllBytes(asked.Path)),
                    EconJsonContext.Default.TrailSummary)
                : $"Trail {trail} written to {asked.Path} ({bytes} bytes)";
        }
        catch (IOException failure)
        {
            return CouldNotWrite(error, asked.Path, failure.Message);
        }
        catch (UnauthorizedAccessException failure)
        {
            return CouldNotWrite(error, asked.Path, failure.Message);
        }

        // The line ends with the one byte this program writes and not with the newline the writer or the
        // platform would choose, as econ info --json does: CI compares this output too (goal.md, *Done when*,
        // **Line endings**).
        output.Write(summary);
        output.Write(LineFeed);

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
