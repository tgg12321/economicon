// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Cli;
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

    // The lines .github/sample-fingerprints.ps1 appends, in the shape it appends them.
    private const string BasePackLine = SampleFingerprintLines.BasePack
        + " value=0a1b2c3d4e5f6071 pack=sample/1.0.0 module=sample/1.0.0 hash=1122334455667788";

    private const string ModdedLine = SampleFingerprintLines.BasePackAndDataMod
        + " value=7160f5e4d3c2b1a0 pack=sample/1.0.0 pack=sample-data-mod/1.0.0"
        + " module=sample/1.0.0 hash=8877665544332211";

    // The code pack's line carries one part more: the hash of the file whose bytes became an assembly.
    private const string CodePackLine = SampleFingerprintLines.CodePack
        + " value=00ff11ee22dd33cc pack=testcode/1.0.0 module=sample/1.0.0 hash=4455667788990011"
        + " code=testcode/code/mod.dll/0x00112233445566AA";

    private const string TrailWithSamples =
        Trail + BasePackLine + "\n" + ModdedLine + "\n" + CodePackLine + "\n";

    // The two lines PackRulesTrail writes, in the shape it writes them: the load's name, what it loaded, and
    // the state it ended on as the line's last field.
    private static readonly string PackRulesLines =
        PackRulesTrail.SectionName + " base-pack packs=1 defs=10 ticks=16 ok 1122334455667788\n"
        + PackRulesTrail.SectionName + " base-pack-and-mods packs=2 defs=11 ticks=16 ok 8877665544332211\n";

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

    [Test]
    public async Task CompareTrails_WhenEveryRequiredLineCarriesAValue_ExitsZero()
    {
        using var folder = ScratchFolder.Create();
        WriteTrails(folder, FourPlatforms, TrailWithSamples);

        var compare = await CompareAsync(folder, expected: 4, required: SampleFingerprintLines.Required);

        Assert.That(compare.ExitCode, Is.EqualTo(Same), compare.Output);
    }

    // The shape econ really prints, which no fixture above carries: the fingerprint lines write their value
    // as 0x and sixteen upper-case digits (src/Economicon.Cli/ContentTrail.cs:65) while the pack-rules lines
    // write sixteen lower-case digits under no key (src/Economicon.Cli/TrailRow.cs:62). A hash check that
    // knew only one of the two would redden CI's comparison over trails that are perfectly good.
    [Test]
    public async Task CompareTrails_WhenARequiredLineCarriesTheHashInTheShapeEconPrints_ExitsZero()
    {
        using var folder = ScratchFolder.Create();
        WriteTrails(
            folder,
            FourPlatforms,
            TrailWithSamples.Replace("value=0a1b2c3d4e5f6071", "value=0x0A1B2C3D4E5F6071", StringComparison.Ordinal));

        var compare = await CompareAsync(folder, expected: 4, required: SampleFingerprintLines.Required);

        Assert.That(compare.ExitCode, Is.EqualTo(Same), compare.Output);
    }

    // The way the comparison could pass while proving nothing about the shipped sample packs: four trails
    // that never had the sample lines appended are the same bytes as each other, so the byte comparison is
    // happy and the packs the comparison exists for were never fingerprinted at all.
    [Test]
    public async Task CompareTrails_WhenARequiredLineIsInNoneOfTheFiles_ExitsRed_AndNamesTheLineAndTheFile()
    {
        using var folder = ScratchFolder.Create();
        WriteTrails(folder, FourPlatforms, Trail);

        var compare = await CompareAsync(folder, expected: 4, required: SampleFingerprintLines.Required);

        Assert.Multiple(() =>
        {
            Assert.That(compare.ExitCode, Is.EqualTo(Differs));
            Assert.That(compare.Output, Does.Contain("does not carry samples:base-pack"));
            Assert.That(compare.Output, Does.Contain("does not carry samples:base-pack-and-data-mod"));
            Assert.That(compare.Output, Does.Contain($"does not carry {SampleFingerprintLines.CodePack}"));
            Assert.That(compare.Output, Does.Contain(Reference));
        });
    }

    // A line whose fingerprint went missing is a line that compares equal to the same empty line everywhere.
    [Test]
    public async Task CompareTrails_WhenARequiredLineCarriesNoValue_ExitsRed_AndNamesThatLine()
    {
        using var folder = ScratchFolder.Create();
        WriteTrails(
            folder,
            FourPlatforms,
            TrailWithSamples.Replace("value=0a1b2c3d4e5f6071", "value=", StringComparison.Ordinal));

        var compare = await CompareAsync(folder, expected: 4, required: SampleFingerprintLines.Required);

        Assert.Multiple(() =>
        {
            Assert.That(compare.ExitCode, Is.EqualTo(Differs));
            Assert.That(compare.Output, Does.Contain("samples:base-pack with no value"));
            Assert.That(compare.Output, Does.Not.Contain("samples:base-pack-and-data-mod with no value"));
        });
    }

    // The other shape a trail line has: the pack-rules lines end on their hash under no key at all, where
    // the sample fingerprints carry theirs as value=. A required line is a line that carries something, so
    // the check must take both shapes or the one section CI has to require would be reported as empty.
    [Test]
    public async Task CompareTrails_WhenARequiredLineCarriesItsValueAsItsLastField_ExitsZero()
    {
        using var folder = ScratchFolder.Create();
        WriteTrails(folder, FourPlatforms, Trail + PackRulesLines);

        var compare = await CompareAsync(folder, expected: 4, required: PackRulesTrail.RequiredLines);

        Assert.That(compare.ExitCode, Is.EqualTo(Same), compare.Output);
    }

    // The fingerprint itself is the number the comparison exists for: a line that lost its value= key still
    // names its packs, its modules and its content hash, so it reads as a line carrying plenty while the one
    // number that moves between machines is gone from every trail alike.
    [Test]
    public async Task CompareTrails_WhenARequiredLineLostItsFingerprintKey_ExitsRed_AndNamesThatLine()
    {
        using var folder = ScratchFolder.Create();
        WriteTrails(
            folder,
            FourPlatforms,
            TrailWithSamples.Replace("value=0a1b2c3d4e5f6071 ", string.Empty, StringComparison.Ordinal));

        var compare = await CompareAsync(folder, expected: 4, required: SampleFingerprintLines.Required);

        Assert.Multiple(() =>
        {
            Assert.That(compare.ExitCode, Is.EqualTo(Differs));
            Assert.That(compare.Output, Does.Contain("samples:base-pack with no hash"));
            Assert.That(compare.Output, Does.Not.Contain("samples:base-pack-and-data-mod with no hash"));
        });
    }

    // The same gap in the other shape: a pack-rules line whose world hash is gone ends on the word every one
    // of its lines carries, so it still has fields after its name and still says nothing about the state the
    // world reached.
    [Test]
    public async Task CompareTrails_WhenARequiredLineLostTheHashItEndsOn_ExitsRed_AndNamesThatLine()
    {
        using var folder = ScratchFolder.Create();
        WriteTrails(
            folder,
            FourPlatforms,
            Trail + PackRulesLines.Replace(" ok 1122334455667788", " ok", StringComparison.Ordinal));

        var compare = await CompareAsync(folder, expected: 4, required: PackRulesTrail.RequiredLines);

        Assert.Multiple(() =>
        {
            Assert.That(compare.ExitCode, Is.EqualTo(Differs));
            Assert.That(compare.Output, Does.Contain("base-pack with no hash"));
            Assert.That(compare.Output, Does.Not.Contain("base-pack-and-mods with no hash"));
        });
    }

    private static void WriteTrails(ScratchFolder folder, IEnumerable<string> names, string content)
    {
        foreach (var name in names)
        {
            folder.Write(name, content);
        }
    }

    private static Task<CommandResult> CompareAsync(ScratchFolder folder, int expected, string? required = null) =>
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
            Reference,
            "-Required",
            required ?? string.Empty);
}
