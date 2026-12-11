// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// The folder a benchmark pass writes its run folders into: a new folder under this machine's temporary
/// folder, removed when the suite is disposed. A scenario that measures the <c>econ run</c> path has to
/// write what a run writes - the report, the log - and what is nobody's work belongs in the temporary
/// folder, not in the runs folder a reader looks in for runs of his own.
/// </summary>
internal sealed class BenchRunsFolder : IDisposable
{
    private BenchRunsFolder(string path) => Path = path;

    /// <summary>The folder, which exists until this is disposed.</summary>
    public string Path { get; }

    /// <summary>Makes the folder, under a name no other process is using.</summary>
    /// <exception cref="IOException">The folder cannot be made.</exception>
    public static BenchRunsFolder New()
    {
        var path = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), FormattableString.Invariant($"economicon-bench-runs-{Guid.NewGuid():N}"));
        Directory.CreateDirectory(path);
        return new BenchRunsFolder(path);
    }

    /// <summary>
    /// Removes the folder and the run folders in it. A folder this made and nothing else: the path is the
    /// one <see cref="New"/> created under a name of its own, so nothing a reader wrote is ever under it.
    /// </summary>
    public void Dispose()
    {
        if (Directory.Exists(Path))
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}
