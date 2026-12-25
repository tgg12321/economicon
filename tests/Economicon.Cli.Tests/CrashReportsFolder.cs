// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli.Tests;

/// <summary>
/// A new folder under the machine's temporary folder for a test's crash reports, removed on dispose, and
/// only if it holds nothing but report folders and what a report holds: a recursive delete cannot be undone.
/// </summary>
internal sealed class CrashReportsFolder : IDisposable
{
    private const string ReportFolderPrefix = "crash-";

    private CrashReportsFolder(string path) => Path = path;

    public string Path { get; }

    public static CrashReportsFolder Create()
    {
        var path = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), $"economicon-crash-reports-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return new CrashReportsFolder(path);
    }

    /// <summary>A report folder of <paramref name="id"/>, made and empty, as a crash leaves one.</summary>
    public string Report(string id) =>
        Directory.CreateDirectory(System.IO.Path.Combine(Path, id)).FullName;

    public void Dispose()
    {
        var strangers = Directory.GetFileSystemEntries(Path, "*", SearchOption.AllDirectories)
            .Where(entry => !IsUnderAReportFolder(entry))
            .ToArray();
        if (strangers.Length > 0)
        {
            throw new InvalidOperationException(
                $"Not deleting '{Path}': it holds more than crash reports: {string.Join(", ", strangers)}");
        }

        Directory.Delete(Path, recursive: true);
    }

    // The report folder itself, or anything inside one of them: nothing else may be here.
    private bool IsUnderAReportFolder(string entry)
    {
        for (var at = entry; at is not null; at = System.IO.Path.GetDirectoryName(at))
        {
            if (string.Equals(System.IO.Path.GetDirectoryName(at), Path, StringComparison.Ordinal))
            {
                return System.IO.Path.GetFileName(at)
                    .StartsWith(ReportFolderPrefix, StringComparison.Ordinal);
            }
        }

        return false;
    }
}
