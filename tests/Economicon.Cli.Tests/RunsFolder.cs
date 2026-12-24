// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli.Tests;

/// <summary>
/// A new folder under the machine's temporary folder for a test's runs, removed on dispose, and only if it
/// holds nothing but run folders: a recursive delete cannot be undone. A sweep's folder holds a folder per
/// world under it, so a run folder may be one level further down (<c>SweepRun</c>).
/// </summary>
internal sealed class RunsFolder : IDisposable
{
    private static readonly string[] RunFiles =
    [
        "commands.ecmd", "control.json", "failure.ebun", "log.jsonl", "metrics.json", "replay.erpl",
        "report.json", "trace.json", "world.snapshot",
    ];

    private RunsFolder(string path) => Path = path;

    public string Path { get; }

    public static RunsFolder Create()
    {
        var path = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), $"economicon-cli-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return new RunsFolder(path);
    }

    /// <summary>The run folders made so far, by name.</summary>
    public string[] Runs() => [.. Directory.GetDirectories(Path).Order(StringComparer.Ordinal)];

    public void Dispose()
    {
        var strangers = Directory.GetFileSystemEntries(Path, "*", SearchOption.AllDirectories)
            .Where(entry => !IsRunFolder(entry) && !IsRunFile(entry))
            .ToArray();
        if (strangers.Length > 0)
        {
            throw new InvalidOperationException(
                $"Not deleting '{Path}': it holds more than run folders: {string.Join(", ", strangers)}");
        }

        Directory.Delete(Path, recursive: true);
    }

    // A folder of the runs folder, or a world's folder under one of those: nothing deeper.
    private bool IsRunFolder(string entry) =>
        Directory.Exists(entry)
        && (IsUnderTheRunsFolder(entry) || IsUnderTheRunsFolder(System.IO.Path.GetDirectoryName(entry)));

    private bool IsUnderTheRunsFolder(string? entry) =>
        string.Equals(System.IO.Path.GetDirectoryName(entry), Path, StringComparison.Ordinal);

    private bool IsRunFile(string entry) =>
        File.Exists(entry)
        && IsRunFolder(System.IO.Path.GetDirectoryName(entry)!)
        && IsARunsFileName(System.IO.Path.GetFileName(entry));

    // A snapshot and a picture are named after what a client asked for, so a run folder may hold any number
    // of them under names this list cannot spell out (RunFiles.SnapshotAt, RunFiles.FieldImageOf).
    private static bool IsARunsFileName(string name) =>
        RunFiles.Contains(name, StringComparer.Ordinal)
        || IsNamed(name, "snapshot-", ".esnap")
        || IsNamed(name, "field-", ".png")
        || IsNamed(name, "screenshot-", ".png");

    private static bool IsNamed(string name, string start, string end) =>
        name.StartsWith(start, StringComparison.Ordinal) && name.EndsWith(end, StringComparison.Ordinal);
}
