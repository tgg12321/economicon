// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.RenderSmoke.Tests;

/// <summary>
/// A new folder under the machine's temporary folder for one test's report. Dispose removes the report and
/// then the folder, which fails if anything else is in it: nothing is deleted that the test did not name.
/// </summary>
internal sealed class ReportFolder : IDisposable
{
    private readonly string _path =
        Path.Combine(Path.GetTempPath(), $"economicon-render-smoke-tests-{Guid.NewGuid():N}");

    /// <summary>Where the program is told to write. The folder does not exist until the program makes it.</summary>
    public string Report => Path.Combine(_path, "report.json");

    public void Dispose()
    {
        File.Delete(Report);
        Directory.Delete(_path);
    }
}
