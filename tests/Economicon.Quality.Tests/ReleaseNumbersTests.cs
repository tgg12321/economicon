// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The one place a run says how big each download is and how long it took to draw its first frame
/// (<c>.github/release-numbers.ps1</c>), run the way CI runs it. Each packing job prints its own two numbers
/// in a log of its own, so the ways this report could be green having said nothing about a system - a job
/// whose numbers never arrived, a build that reported no size, a run that reported no time - are tested here
/// rather than left to one CI run to show.
/// </summary>
[Category("Slow")]
public class ReleaseNumbersTests
{
    private const int Reported = 0;
    private const int Missing = 1;

    /// <summary>Starting pwsh takes about a second; half a minute means something is stuck.</summary>
    private static readonly TimeSpan RunTimeout = ChildProcessTimeout.Of(TimeSpan.FromSeconds(30));

    private static readonly string[] ThreeSystems = ["win-x64", "linux-x64", "osx-arm64"];

    [Test]
    public async Task ReleaseNumbers_WhenEveryBuildReported_ExitsZero_AndNamesEverySystemWithItsSizeAndTime()
    {
        using var folder = ScratchFolder.Create();
        WriteNumbers(folder, ThreeSystems);

        var report = await ReportAsync(folder, expected: 3);

        Assert.Multiple(() =>
        {
            Assert.That(report.ExitCode, Is.EqualTo(Reported), report.Output);
            Assert.That(report.StandardOutput, Does.Contain("win-x64"));
            Assert.That(report.StandardOutput, Does.Contain("linux-x64"));
            Assert.That(report.StandardOutput, Does.Contain("osx-arm64"));

            // The two numbers the goal asks this report for, for a build of 85.9 MB that drew in 2.26 s.
            Assert.That(report.StandardOutput, Does.Contain("85.9"));
            Assert.That(report.StandardOutput, Does.Contain("2.26"));
        });
    }

    // A packing job that failed before it started the build uploads nothing, and the two that worked agree
    // about nothing: a report of two systems where three were packed would read as three green builds.
    [Test]
    public async Task ReleaseNumbers_WhenOneSystemNeverReported_ExitsRed_AndSaysHowManyArrivedAndWhichTheyWere()
    {
        using var folder = ScratchFolder.Create();
        WriteNumbers(folder, ThreeSystems[..2]);

        var report = await ReportAsync(folder, expected: 3);

        Assert.Multiple(() =>
        {
            Assert.That(report.ExitCode, Is.EqualTo(Missing));
            Assert.That(report.Output, Does.Contain("3"));
            Assert.That(report.Output, Does.Contain("win-x64"));
            Assert.That(report.Output, Does.Contain("linux-x64"));
        });
    }

    // Where every packing job failed before it uploaded, the download before this report brings back nothing
    // and may not even leave a folder: the report must still say that no system reported, rather than fail
    // over the folder and leave a reader to work out why.
    [Test]
    public async Task ReleaseNumbers_WhenNoSystemReportedAtAll_ExitsRed_AndSaysNoneArrived()
    {
        using var folder = ScratchFolder.Create();

        var report = await ReportAsync(folder, expected: 3, into: "never-downloaded");

        Assert.Multiple(() =>
        {
            Assert.That(report.ExitCode, Is.EqualTo(Missing));
            Assert.That(report.Output, Does.Contain("none"));
            Assert.That(report.Output, Does.Contain("3"));
        });
    }

    // A folder of no bytes is not a download, and a report saying so is the only place anybody would see it.
    [Test]
    public async Task ReleaseNumbers_WhenABuildReportedNoSize_ExitsRed_AndNamesThatSystem()
    {
        using var folder = ScratchFolder.Create();
        WriteNumbers(folder, ThreeSystems);
        folder.Write("release-osx-arm64.json", Numbers("osx-arm64", bytes: 0, startupSeconds: 2.26));

        var report = await ReportAsync(folder, expected: 3);

        Assert.Multiple(() =>
        {
            Assert.That(report.ExitCode, Is.EqualTo(Missing));
            Assert.That(report.Output, Does.Contain("osx-arm64"));
        });
    }

    // The start time is the other number the goal asks for: a build whose run drew nothing would report a
    // size and no time at all, and the report must not print a blank beside it as if it had.
    [Test]
    public async Task ReleaseNumbers_WhenABuildReportedNoStartTime_ExitsRed_AndNamesThatSystem()
    {
        using var folder = ScratchFolder.Create();
        WriteNumbers(folder, ThreeSystems);
        folder.Write(
            "release-linux-x64.json",
            """{"system":"linux-x64","version":"1.0.0","files":260,"bytes":90125000}""");

        var report = await ReportAsync(folder, expected: 3);

        Assert.Multiple(() =>
        {
            Assert.That(report.ExitCode, Is.EqualTo(Missing));
            Assert.That(report.Output, Does.Contain("linux-x64"));
        });
    }

    /// <summary>
    /// One build's numbers as <c>.github/release-start.ps1</c> writes them, beside the run report it writes
    /// under a name of its own: the report must read the numbers and not that, which holds a whole screen.
    /// </summary>
    private static void WriteNumbers(ScratchFolder folder, IEnumerable<string> systems)
    {
        foreach (var system in systems)
        {
            folder.Write($"release-{system}.json", Numbers(system, bytes: 90125000, startupSeconds: 2.26));
            folder.Write($"release-{system}-startup.json", """{"played":true,"frames":9,"tick":6}""");
        }
    }

    private static string Numbers(string system, long bytes, double startupSeconds) =>
        string.Format(
            CultureInfo.InvariantCulture,
            """{{"system":"{0}","version":"1.0.0","files":260,"bytes":{1},"startupSeconds":{2},"frames":9,"tick":6}}""",
            system,
            bytes,
            startupSeconds);

    /// <summary>
    /// The report over one folder of downloads, or over a folder of the scratch folder that was never made:
    /// the download step leaves no folder behind when its pattern matched nothing.
    /// </summary>
    private static Task<CommandResult> ReportAsync(ScratchFolder folder, int expected, string? into = null) =>
        Command.RunAsync(
            Worktree.Root,
            RunTimeout,
            "pwsh",
            "-NoProfile",
            "-File",
            Path.Combine(Worktree.Root, ".github", "release-numbers.ps1"),
            "-Folder",
            into is null ? folder.Root : folder.PathOf(into),
            "-Expected",
            expected.ToString(CultureInfo.InvariantCulture));
}
