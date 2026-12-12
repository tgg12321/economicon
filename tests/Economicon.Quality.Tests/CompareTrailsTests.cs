// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The comparing job's own code (<c>.github/compare-trails.ps1</c>), run the way CI runs it. The job is what
/// turns four uploaded trails into a verdict, so the ways it could pass while proving nothing - a file that
/// never arrived, a file that arrived empty - are tested here rather than left to one CI run to show.
/// </summary>
[Category("Slow")]
public class CompareTrailsTests
{
    private const int Same = 0;
    private const int Differs = 1;

    /// <summary>Starting pwsh takes about a second; half a minute means something is stuck.</summary>
    private static readonly TimeSpan RunTimeout = ChildProcessTimeout.Of(TimeSpan.FromSeconds(30));

    private const string Reference = "trail-linux-x64.txt";

    private static readonly string[] FourPlatforms =
        [Reference, "trail-windows-x64.txt", "trail-macos-arm64.txt", "trail-linux-x64-aot.txt"];

    // Line feeds spelled out: a checkout that stores this file with the platform's newline must not change
    // what the test compares, which is exactly the property the trail itself has.
    private const string FoldLine = "engine:fixed64 add fold 250000 ecb6333a521100d3";

    private const string Trail =
        "engine:fixed64 add 0000000000000001 0000000000000002 ok 0000000000000003\n"
        + "engine:fixed64 add 8000000000000001 fffffffe591f450e overflow -\n"
        + FoldLine + "\n";

    [Test]
    public async Task CompareTrails_WhenTheFourFilesAreTheSameBytes_ExitsZero_AndNamesTheReference()
    {
        using var folder = ScratchFolder.Create();
        WriteTrails(folder, FourPlatforms, Trail);

        var compare = await CompareAsync(folder, expected: 4);

        Assert.Multiple(() =>
        {
            Assert.That(compare.ExitCode, Is.EqualTo(Same), compare.Output);
            Assert.That(compare.StandardOutput, Does.Contain(Reference));
        });
    }

    // The risk goal.md names: a download that returns nothing, or a producing job that never uploaded, would
    // make "all equal" mean nothing. Three files that agree are not the four the comparison is for.
    [Test]
    public async Task CompareTrails_WhenOneFileNeverArrived_ExitsRed_AndSaysHowManyArrivedAndWhichTheyWere()
    {
        using var folder = ScratchFolder.Create();
        WriteTrails(folder, FourPlatforms[..3], Trail);

        var compare = await CompareAsync(folder, expected: 4);

        Assert.Multiple(() =>
        {
            Assert.That(compare.ExitCode, Is.EqualTo(Differs));
            Assert.That(compare.Output, Does.Contain("3 arrived").And.Contain("4 trail files"));
            Assert.That(compare.Output, Does.Contain("trail-windows-x64.txt"));
        });
    }

    [Test]
    public async Task CompareTrails_WhenAFileArrivedEmpty_ExitsRed_AndNamesThatFile()
    {
        using var folder = ScratchFolder.Create();
        WriteTrails(folder, FourPlatforms, Trail);
        File.WriteAllBytes(folder.PathOf("trail-windows-x64.txt"), []);

        var compare = await CompareAsync(folder, expected: 4);

        Assert.Multiple(() =>
        {
            Assert.That(compare.ExitCode, Is.EqualTo(Differs));
            Assert.That(compare.Output, Does.Contain("trail-windows-x64.txt").And.Contain("empty"));
        });
    }

    [Test]
    public async Task CompareTrails_WhenOneFileDiffers_ExitsRed_AndNamesItAndItsFirstDifferingLine()
    {
        using var folder = ScratchFolder.Create();
        WriteTrails(folder, FourPlatforms, Trail);
        folder.Write(
            "trail-windows-x64.txt",
            Trail.Replace("ok 0000000000000003", "ok 0000000000000004", StringComparison.Ordinal));

        var compare = await CompareAsync(folder, expected: 4);

        Assert.Multiple(() =>
        {
            Assert.That(compare.ExitCode, Is.EqualTo(Differs));
            Assert.That(compare.Output, Does.Contain("trail-windows-x64.txt").And.Contain("line 1"));
            Assert.That(compare.Output, Does.Contain("ok 0000000000000003").And.Contain("ok 0000000000000004"));
            // The two files that match the reference are not reported as differing from it.
            Assert.That(compare.Output, Does.Not.Contain("trail-macos-arm64.txt differs"));
        });
    }

    // A carriage return is one byte, and the whole point of the comparison is that it is never smoothed over.
    [Test]
    public async Task CompareTrails_WhenOneFileEndsItsLinesWithACarriageReturn_ExitsRed_AndNamesThatFile()
    {
        using var folder = ScratchFolder.Create();
        WriteTrails(folder, FourPlatforms, Trail);
        folder.Write("trail-windows-x64.txt", Trail.Replace("\n", "\r\n", StringComparison.Ordinal));

        var compare = await CompareAsync(folder, expected: 4);

        Assert.Multiple(() =>
        {
            Assert.That(compare.ExitCode, Is.EqualTo(Differs));
            Assert.That(compare.Output, Does.Contain("trail-windows-x64.txt").And.Contain("line 1"));
        });
    }

    [Test]
    public async Task CompareTrails_WhenAFileStopsEarly_ExitsRed_AndNamesTheLineItRanOutOn()
    {
        using var folder = ScratchFolder.Create();
        WriteTrails(folder, FourPlatforms, Trail);
        folder.Write("trail-macos-arm64.txt", Trail[..Trail.IndexOf(FoldLine, StringComparison.Ordinal)]);

        var compare = await CompareAsync(folder, expected: 4);

        Assert.Multiple(() =>
        {
            Assert.That(compare.ExitCode, Is.EqualTo(Differs));
            Assert.That(compare.Output, Does.Contain("trail-macos-arm64.txt").And.Contain("line 3"));
        });
    }

    [Test]
    public async Task CompareTrails_WhenTheReferenceNeverArrived_ExitsRed_AndNamesTheReferenceItWanted()
    {
        using var folder = ScratchFolder.Create();
        WriteTrails(folder, FourPlatforms, Trail);
        File.Delete(folder.PathOf(Reference));
        folder.Write("trail-linux-x64-extra.txt", Trail);

        var compare = await CompareAsync(folder, expected: 4);

        Assert.Multiple(() =>
        {
            Assert.That(compare.ExitCode, Is.EqualTo(Differs));
            Assert.That(compare.Output, Does.Contain(Reference));
        });
    }

    private static void WriteTrails(ScratchFolder folder, IEnumerable<string> names, string content)
    {
        foreach (var name in names)
        {
            folder.Write(name, content);
        }
    }

    private static Task<CommandResult> CompareAsync(ScratchFolder folder, int expected) =>
        Command.RunAsync(
            Worktree.Root,
            RunTimeout,
            "pwsh",
            "-NoProfile",
            "-File",
            Path.Combine(Worktree.Root, ".github", "compare-trails.ps1"),
            "-Folder",
            folder.Root,
            "-Expected",
            expected.ToString(CultureInfo.InvariantCulture),
            "-Reference",
            Reference);
}
