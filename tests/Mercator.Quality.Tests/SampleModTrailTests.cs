// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Mercator.Quality.Tests;

/// <summary>
/// The sample mod job's own code (<c>.github/sample-mod-trail.ps1</c>), run the way CI runs it. It builds the
/// committed sample from the packed packages alone, plays its scenario and writes the file Windows, Linux and
/// macOS are then compared over (work/m6-sample-mod/goal.md, *Done when*, "the same state hash ... on all
/// three systems in CI"). So the ways it could pass while proving nothing - a run hashed at fewer ticks than
/// it was asked for, a line with no number on it, a file written with this machine's newline, half a file
/// left behind by a step that failed - are tested here rather than left to one CI run to show.
/// </summary>
// Slow: the script restores and builds the sample from the packed feed and then plays twelve ticks of it.
[Category("Slow")]
public class SampleModTrailTests
{
    private const int Wrote = 0;
    private const int Refused = 1;

    /// <summary>The ticks the script plays, which is the number of tick lines it must write.</summary>
    private const int Ticks = 12;

    /// <summary>A restore, a build of the sample and twelve ticks; five minutes means something is stuck.</summary>
    private static readonly TimeSpan RunTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(5));

    // econ.dll is beside these tests because the project references Mercator.Cli, so it is the one the
    // solution build produced in this configuration, with the module catalog the shipped binary has.
    private static readonly string Econ = Path.Combine(AppContext.BaseDirectory, "econ.dll");

    // A 64-bit hash as the engine prints one, in the two shapes this file's lines carry: the content hash
    // under no key at the end of its line, and a tick's hash as the run's report wrote it.
    private static readonly Regex Hash =
        new(
            @"^(?:0x[0-9A-F]{16}|[0-9a-f]{16})$",
            RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
            TimeSpan.FromSeconds(5));

    private ScratchFolder _folder = null!;
    private CommandResult _wrote = null!;
    private string _file = null!;

    /// <summary>
    /// One run of the script for the whole fixture: it builds the sample and plays it, which is more than a
    /// second of work, and every test below reads the one file that run wrote.
    /// </summary>
    [OneTimeSetUp]
    public async Task WriteTheTrailOnceAsync()
    {
        _folder = ScratchFolder.CreateOutsideTheRepository();
        _file = _folder.Write("samplemod-local.txt", "samplemod:kept 0000000000000001\n");
        _wrote = await WriteAsync(_folder.PathOf("work"), _file);
    }

    [OneTimeTearDown]
    public void RemoveTheFolder() => _folder.Dispose();

    /// <summary>
    /// The file the comparison reads: the content line first and then one line per tick of the run, oldest
    /// first, appended to whatever was already there. The bug this catches is a script that wrote a shorter
    /// trail than the run it played - a file of one line compares equal to another file of one line, and the
    /// job would be green having said nothing about the ticks in between.
    /// </summary>
    [Test]
    public void SampleModTrail_WritesTheContentLineAndOneLinePerTick_KeepingWhatWasThere()
    {
        var lines = File.ReadAllLines(_file);
        Assert.Multiple(() =>
        {
            Assert.That(_wrote.ExitCode, Is.EqualTo(Wrote), _wrote.Output);
            Assert.That(lines, Has.Length.EqualTo(Ticks + 2));
            Assert.That(lines[0], Is.EqualTo("samplemod:kept 0000000000000001"));
            Assert.That(lines[1], Does.StartWith(SampleModTrailLines.Content + " "));
            Assert.That(
                lines.Skip(2).Select(line => string.Join(' ', line.Split(' ').Take(2))),
                Is.EqualTo(Enumerable.Range(0, Ticks).Select(tick => $"{SampleModTrailLines.Tick} {tick}")),
                _wrote.Output);
        });
    }

    /// <summary>
    /// What the content line says: the packs of the load with their versions, and the hash over every
    /// resolved def as the line's last field - the shape compare-trails.ps1 finds a number in on a line that
    /// carries no fingerprint of its own. The whole fingerprint is deliberately absent: it folds in the bytes
    /// of the assembly each machine compiled for itself, which no two builds share.
    /// </summary>
    [Test]
    public void SampleModTrail_WritesTheContentLineWithThePacksAndTheHashOverTheDefs()
    {
        var content = LineOf(SampleModTrailLines.Content).Split(' ');
        Assert.Multiple(() =>
        {
            // Two packs: the pack the engine ships and the mod's own over it. No test but the mod's own may
            // name the mod (SamplePackNamesTests), so the count is what is checked.
            Assert.That(content.Count(piece => piece.StartsWith("pack=", StringComparison.Ordinal)), Is.EqualTo(2));
            Assert.That(content, Does.Contain("pack=sample/1.0.0"));
            Assert.That(content[^1], Does.Match(Hash));
            Assert.That(PiecesStartingWith(content, "value="), Is.Empty);
            Assert.That(PiecesStartingWith(content, "code="), Is.Empty);
        });
    }

    /// <summary>
    /// Every tick line carries the state the world reached, which is the number the three systems are
    /// compared over. The bug this catches is a line that kept its tick and lost its hash: it would be the
    /// same line in every machine's file, so they would agree about nothing.
    /// </summary>
    [Test]
    public void SampleModTrail_WritesEveryTicksHashWithIt()
    {
        var hashes = File.ReadAllLines(_file)
            .Where(line => line.StartsWith(SampleModTrailLines.Tick + " ", StringComparison.Ordinal))
            .Select(line => line.Split(' ')[^1])
            .ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(hashes, Has.Length.EqualTo(Ticks));
            Assert.That(hashes.Where(hash => !Hash.IsMatch(hash)), Is.Empty);

            // A world that stood still would hash the same every tick, and a trail of one number repeated
            // says nothing about the mod's system having run.
            Assert.That(hashes.Distinct(StringComparer.Ordinal).Count(), Is.EqualTo(Ticks));
        });
    }

    // The file is compared byte for byte between Windows, Linux and macOS, so a carriage return or a byte
    // order mark this machine would add is a difference the comparison would blame on the platform.
    [Test]
    public void SampleModTrail_EndsEveryLineWithALineFeedAlone_AndWritesNoByteOrderMark()
    {
        var bytes = File.ReadAllBytes(_file);
        Assert.Multiple(() =>
        {
            Assert.That(bytes, Does.Not.Contain((byte)'\r'));
            Assert.That(bytes[0], Is.EqualTo((byte)'s'));
            Assert.That(bytes[^1], Is.EqualTo((byte)'\n'));
        });
    }

    /// <summary>
    /// A machine the mod does not build on must stop the job and leave no half-written file: a trail of one
    /// line of fourteen would be compared as happily as a whole one. The restore is given a folder with no
    /// package in it, which is the shape that failure takes.
    /// </summary>
    [Test]
    public async Task SampleModTrail_WhenTheModCannotBeBuilt_ExitsRed_AndAppendsNothing()
    {
        using var folder = ScratchFolder.CreateOutsideTheRepository();
        var file = folder.Write("samplemod-local.txt", "samplemod:kept 0000000000000001\n");
        Directory.CreateDirectory(folder.PathOf("empty-feed"));

        var refused = await WriteAsync(
            folder.PathOf("work"), file, sources: folder.PathOf("empty-feed"));

        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(Refused));
            Assert.That(File.ReadAllText(file), Is.EqualTo("samplemod:kept 0000000000000001\n"));
        });
    }

    // The packed feed and the feed of what the engine's own packages depend on: a restore from these alone
    // needs no network, which a test has none of.
    private static async Task<CommandResult> WriteAsync(string work, string file, string? sources = null)
    {
        var feed = await PackedFeed.OfThisCheckoutAsync();
        using var turn = await BuildTurns.ForABuild.TakeAsync();
        return await Command.RunAsync(
            Worktree.Root,
            RunTimeout,
            "pwsh",
            [
                "-NoProfile",
                "-File",
                Path.Combine(Worktree.Root, ".github", "sample-mod-trail.ps1"),
                "-Econ",
                Econ,
                "-Sources",
                sources ?? $"{feed.Folder},{feed.DependencyFolder}",
                "-Folder",
                work,
                "-Out",
                file,
            ]);
    }

    private static string[] PiecesStartingWith(string[] pieces, string prefix) =>
        [.. pieces.Where(piece => piece.StartsWith(prefix, StringComparison.Ordinal))];

    private string LineOf(string name) =>
        Array.Find(File.ReadAllLines(_file), line => line.StartsWith(name + " ", StringComparison.Ordinal))
        ?? throw new InvalidOperationException($"No '{name}' line in:\n{File.ReadAllText(_file)}");
}
