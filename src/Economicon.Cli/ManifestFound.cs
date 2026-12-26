// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Reports;

namespace Economicon.Cli;

/// <summary>
/// A report's manifest as a reader found it: the JSON of it, or why there is none and what a verb asked for
/// that one report leaves behind for the shell.
/// </summary>
/// <param name="Manifest">The manifest, or null where none could be read.</param>
/// <param name="Problem">Why there is none, and null where there is one.</param>
/// <param name="Code">
/// The code a verb asked for this one report leaves behind. A manifest that is not there at all is a report
/// whose run died before it finished writing it, which is an answer and not a failure, so it leaves
/// <see cref="ExitCode.Ok"/>; bytes that are no manifest of this shape are the file the command line named,
/// which is a usage error as a replay file this build cannot read is; and a manifest that could not be
/// opened at all is an engine error.
/// </param>
internal sealed record ManifestFound(JsonElement? Manifest, string? Problem, int Code)
{
    /// <summary>The manifest of <paramref name="report"/>, or what stands in the way of reading it.</summary>
    public static ManifestFound Of(ReportOnDisk report)
    {
        // A folder renamed by hand that holds no manifest of either kind: nothing says which report it was,
        // which is the same answer as a manifest that is not there.
        if (report.Manifest is not { } path || report.Kind is not { } kind)
        {
            return NoManifestAtAll(report);
        }

        byte[] written;
        try
        {
            written = File.ReadAllBytes(path);
        }
        catch (FileNotFoundException)
        {
            return NotThere(report, path);
        }
        catch (DirectoryNotFoundException)
        {
            return NotThere(report, path);
        }
        catch (IOException cannotBeRead)
        {
            return new ManifestFound(null, cannotBeRead.Message, ExitCode.EngineError);
        }
        catch (UnauthorizedAccessException cannotBeRead)
        {
            return new ManifestFound(null, cannotBeRead.Message, ExitCode.EngineError);
        }

        return Parsed(path, kind, written);
    }

    private static ManifestFound NotThere(ReportOnDisk report, string file) => new(
        null,
        $"{report.Id} holds no {Path.GetFileName(file)}: the run that wrote it did not finish the report",
        ExitCode.Ok);

    private static ManifestFound NoManifestAtAll(ReportOnDisk report) => new(
        null,
        $"{report.Id} holds no manifest of any report: whoever wrote it did not finish the report",
        ExitCode.Ok);

    // The shape is checked before anything is read out of it, as a start checks a marker's (RunMarker): a
    // reports folder may be shared with another build of the engine, and a manifest of a shape this one
    // does not know is not a report it may read.
    private static ManifestFound Parsed(string file, ReportKind kind, byte[] written)
    {
        JsonDocument manifest;
        try
        {
            manifest = JsonDocument.Parse(written);
        }
        catch (JsonException notJson)
        {
            return new ManifestFound(
                null, $"{file} is no report of this engine: {notJson.Message}", ExitCode.UsageError);
        }

        using (manifest)
        {
            if (manifest.RootElement.ValueKind is not JsonValueKind.Object
                || WhatTheManifestSays.Shape(manifest.RootElement) is not { } shape)
            {
                return new ManifestFound(
                    null,
                    $"{file} is no report of this engine: it says no format version",
                    ExitCode.UsageError);
            }

            var read = ReportOnDisk.FormatVersionOf(kind);
            if (shape != read)
            {
                return new ManifestFound(
                    null,
                    $"{file} is a report of shape {shape}; this build reads shape "
                        + FormattableString.Invariant($"{read}"),
                    ExitCode.UsageError);
            }

            // Cloned out of the document, which is let go here: what a reader is handed outlives the bytes
            // it was parsed from.
            return new ManifestFound(manifest.RootElement.Clone(), null, ExitCode.Ok);
        }
    }
}
