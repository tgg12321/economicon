// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The producing jobs' own code (<c>.github/sample-fingerprints.ps1</c>), run the way CI runs it. It is what
/// puts the fingerprint of every pack folder committed in this checkout into the files machines are then
/// compared over: the sample base pack with and without the sample data mod, and - in a file of its own,
/// which only a build that loads mod code writes - the pack that carries a mod's code
/// (work/m3-fingerprint/goal.md, *Done when*, "The same fingerprint on every machine";
/// work/m6-code-fingerprint/goal.md, *Done when*, "The same file gives the same fingerprint"). So the ways
/// it could pass while proving nothing - a line that carries no number, a line written with this machine's
/// newline, two lines that are the same load twice - are tested here rather than left to one CI run to show.
/// </summary>
[Category("Slow")]
public class SampleFingerprintsTests
{
    private const int Wrote = 0;
    private const int Refused = 1;

    /// <summary>Two loads of the sample packs and starting pwsh; two minutes means something is stuck.</summary>
    private static readonly TimeSpan RunTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(2));

    // econ.dll is beside these tests because the project references Economicon.Cli, so it is the one the
    // solution build produced in this configuration, with the module catalog the shipped binary has.
    private static readonly string Econ = Path.Combine(AppContext.BaseDirectory, "econ.dll");

    private const string BasePackLine = SampleFingerprintLines.BasePack;
    private const string ModdedLine = SampleFingerprintLines.BasePackAndDataMod;
    private const string CodePackLine = SampleFingerprintLines.CodePack;

    // What a fingerprint reads as in the file: the 16 upper-case hex digits the trail writes it with.
    // The one pack a load of the base pack alone carries.
    private static readonly string[] TheBasePack = ["pack=sample/1.0.0"];

    private static readonly Regex Fingerprint =
        new(@"^value=0x[0-9A-F]{16}$", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(5));

    [Test]
    public async Task SampleFingerprints_OverTheSamplePacks_AppendsOneLinePerLoad_KeepingWhatWasThere()
    {
        using var folder = ScratchFolder.Create();
        var file = folder.Write("fingerprint-local.txt", "content:one-pack value=0x0000000000000001\n");

        var wrote = await WriteAsync(file);

        var lines = File.ReadAllText(file).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Multiple(() =>
        {
            Assert.That(wrote.ExitCode, Is.EqualTo(Wrote), wrote.Output);
            Assert.That(lines, Has.Length.EqualTo(3));
            Assert.That(lines[0], Is.EqualTo("content:one-pack value=0x0000000000000001"));
            Assert.That(lines[1], Does.StartWith(BasePackLine + " value=0x"));
            Assert.That(lines[2], Does.StartWith(ModdedLine + " value=0x"));
        });
    }

    // The number is what four machines are compared over, and the parts beside it are what says which of the
    // three moved when they disagree (ContentTrail writes the engine's own lines the same way).
    [Test]
    public async Task SampleFingerprints_WritesEachLineWithItsNumberAndTheThreeParts()
    {
        using var folder = ScratchFolder.Create();
        var file = folder.PathOf("fingerprint-local.txt");

        await WriteAsync(file);

        var modded = LineOf(file, ModdedLine).Split(' ');
        var packsOfTheBase = PiecesStartingWith(LineOf(file, BasePackLine), "pack=");
        var packsOfTheModded = PiecesStartingWith(LineOf(file, ModdedLine), "pack=");
        Assert.Multiple(() =>
        {
            Assert.That(modded[1], Does.Match(Fingerprint));
            Assert.That(packsOfTheBase, Is.EqualTo(TheBasePack));

            // The mod loads as a pack of its own over that one. No test but the mod's own may name it
            // (SamplePackNamesTests), so it is checked for as the piece the base load does not carry.
            Assert.That(packsOfTheModded, Has.Length.EqualTo(2).And.SupersetOf(packsOfTheBase));
            Assert.That(modded, Does.Contain("module=sample:base/1.0.0"));
            Assert.That(modded[^1], Does.StartWith("hash=0x"));
        });
    }

    // The code pack's line goes into the file of its own -CodeOut names, and carries one part the sample
    // lines cannot: the hash of the file its bytes became an assembly from. A machine whose build wrote
    // other bytes writes another hash here, and the comparison names the file rather than only a whole
    // number nothing in the line explains.
    [Test]
    public async Task SampleFingerprints_WithACodeFileAsked_WritesTheCodePacksLineThereWithTheHashOfItsAssembly()
    {
        using var folder = ScratchFolder.Create();
        var file = folder.PathOf("fingerprint-local.txt");
        var codeFile = folder.PathOf("codefingerprint-local.txt");

        await WriteAsync(file, codeFile);

        var lines = File.ReadAllLines(codeFile);
        Assert.Multiple(() =>
        {
            Assert.That(lines, Has.Length.EqualTo(1));
            Assert.That(lines[0], Does.StartWith(CodePackLine + " value=0x"));
            Assert.That(
                PiecesStartingWith(lines[0], "code="),
                Is.EqualTo(new[] { TheCodeThatPackCarries }));

            // The sample file is the one every build writes, the native one included, and no line of it may
            // hold a hash that build could not take.
            Assert.That(File.ReadAllLines(file), Has.Length.EqualTo(2));
            Assert.That(PiecesStartingWith(LineOf(file, BasePackLine), "code="), Is.Empty);
        });
    }

    // A build that loads no mod code is asked for no code file, and then reads no pack that carries code:
    // the one that would fail on the build games ship as.
    [Test]
    public async Task SampleFingerprints_WithNoCodeFileAsked_WritesTheSampleLinesAlone()
    {
        using var folder = ScratchFolder.Create();
        var file = folder.PathOf("fingerprint-local.txt");

        await WriteAsync(file);

        Assert.Multiple(() =>
        {
            Assert.That(File.ReadAllLines(file), Has.Length.EqualTo(2));
            Assert.That(Directory.GetFiles(folder.Root), Has.Length.EqualTo(1));
        });
    }

    /// <summary>The committed pack's one hashed file, in the piece the script writes it as.</summary>
    private static readonly string TheCodeThatPackCarries =
        $"code={CommittedCodePack.Id}/{CommittedCodePack.AssemblyPath}/{CommittedCodePack.HashAsPrinted}";

    // The bug this catches: a second line that loads the base pack again. The mod patches the world settings
    // it ships over, so the two loads are different content and their numbers must differ.
    [Test]
    public async Task SampleFingerprints_GivesTheModdedLoadItsOwnNumber()
    {
        using var folder = ScratchFolder.Create();
        var file = folder.PathOf("fingerprint-local.txt");

        await WriteAsync(file);

        Assert.That(ValueIn(LineOf(file, ModdedLine)), Is.Not.EqualTo(ValueIn(LineOf(file, BasePackLine))));
    }

    // The file is compared byte for byte between Windows, Linux and macOS, so a carriage return or a byte
    // order mark this machine would add is a difference the comparison would blame on the platform.
    [Test]
    public async Task SampleFingerprints_EndsEveryLineWithALineFeedAlone_AndWritesNoByteOrderMark()
    {
        using var folder = ScratchFolder.Create();
        var file = folder.PathOf("fingerprint-local.txt");

        await WriteAsync(file);

        var bytes = File.ReadAllBytes(file);
        Assert.Multiple(() =>
        {
            Assert.That(bytes, Does.Not.Contain((byte)'\r'));
            Assert.That(bytes[0], Is.EqualTo((byte)'s'));
            Assert.That(bytes[^1], Is.EqualTo((byte)'\n'));
        });
    }

    // A build that cannot read the packs must stop the job, not leave half a file: a fingerprint file with
    // one line of two would be compared as happily as a whole one.
    [Test]
    public async Task SampleFingerprints_WhenTheBuildCannotRun_ExitsRed_AndAppendsNothing()
    {
        using var folder = ScratchFolder.Create();
        var file = folder.Write("fingerprint-local.txt", "content:one-pack value=0x0000000000000001\n");

        var refused = await Command.RunAsync(
            Worktree.Root,
            RunTimeout,
            "pwsh",
            "-NoProfile",
            "-File",
            Path.Combine(Worktree.Root, ".github", "sample-fingerprints.ps1"),
            "-Econ",
            "dotnet",
            "-Assembly",
            folder.PathOf("no-such-econ.dll"),
            "-Out",
            file);

        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(Refused));
            Assert.That(File.ReadAllText(file), Is.EqualTo("content:one-pack value=0x0000000000000001\n"));
        });
    }

    private static Task<CommandResult> WriteAsync(string file, string? codeFile = null)
    {
        string[] codeOut = codeFile is null ? [] : ["-CodeOut", codeFile];
        return Command.RunAsync(
            Worktree.Root,
            RunTimeout,
            "pwsh",
            [
                "-NoProfile",
                "-File",
                Path.Combine(Worktree.Root, ".github", "sample-fingerprints.ps1"),
                "-Econ",
                "dotnet",
                "-Assembly",
                Econ,
                "-Out",
                file,
                .. codeOut,
            ]);
    }

    private static string LineOf(string file, string name) =>
        Array.Find(File.ReadAllLines(file), line => line.StartsWith(name + " ", StringComparison.Ordinal))
            ?? throw new AssertionException($"No '{name}' line in {File.ReadAllText(file)}");

    private static string ValueIn(string line) => line.Split(' ')[1];

    private static string[] PiecesStartingWith(string line, string prefix) =>
        [.. line.Split(' ').Where(piece => piece.StartsWith(prefix, StringComparison.Ordinal))];
}
