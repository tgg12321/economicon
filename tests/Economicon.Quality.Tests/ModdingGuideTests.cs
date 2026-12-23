// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The modding guide, followed: an empty folder, every file the page writes, every command it gives, and the
/// pack the last of them checks (work/m6-sample-mod/goal.md, *Done when*). A step that goes stale turns this
/// red, so the page cannot drift away from the engine it documents.
/// </summary>
[Category("Slow")]
public class ModdingGuideTests
{
    private const string ModFolder = "the-mod";

    private static readonly TimeSpan StepTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(3));

    // The engine's command line, which the guide names as a modder has it on their path. Here it is the same
    // program as the .dll the gate built beside these tests.
    private static readonly string Econ = Path.Combine(AppContext.BaseDirectory, "econ.dll");

    /// <summary>The command of the page that checks the pack its earlier steps built.</summary>
    private const string TheCheck = "econ content validate";

    /// <summary>The command of the page that prints one def of that pack.</summary>
    private const string TheDefPrinted = "econ content def";

    private ScratchFolder _folder = null!;
    private List<(string Command, CommandResult Result)> _steps = null!;

    [OneTimeSetUp]
    public async Task FollowTheGuideFromAnEmptyFolderAsync()
    {
        var feed = await PackedFeed.OfThisCheckoutAsync();
        var guide = ModdingGuide.Read();

        _folder = ScratchFolder.CreateOutsideTheRepository();

        // Above the mod's folder, not in it: the guide's own NuGet.config says where the engine's packages are
        // and NuGet merges this one under it. It holds what a modder gets from the public source, which a test
        // has no network for, and it keeps the machine's package cache out of the way (RestoreSettings).
        _folder.Write("NuGet.config", RestoreSettings.FromTheDependencyFeedAlone(feed));

        foreach (var (path, text) in guide.Files)
        {
            _folder.Write(
                Path.Combine(ModFolder, path),
                text.Replace(ModdingGuide.EnginePackagesPlaceholder, feed.Folder, StringComparison.Ordinal));
        }

        _steps = [];
        foreach (var command in guide.Commands)
        {
            _steps.Add((command, await RunAsync(command)));
        }
    }

    [OneTimeTearDown]
    public void RemoveTheFolder() => _folder.Dispose();

    [Test]
    public void GuidesSteps_FromAnEmptyFolder_EachSucceed()
    {
        Assert.Multiple(() =>
        {
            Assert.That(_steps, Is.Not.Empty, "the guide gives no commands to run");
            foreach (var (command, result) in _steps)
            {
                Assert.That(result.ExitCode, Is.Zero, $"{command}{Environment.NewLine}{result.Output}");
            }
        });
    }

    [Test]
    public void GuidesSteps_LeaveThePackItsCheckAccepts()
    {
        // The page ends at a built pack folder, and one of its commands is the check a game runs on one.
        // Reading the pack's own ID out of that output is what says the folder the steps built is the pack,
        // and not some other folder the check happened to accept.
        var checking = TheStepRunning(TheCheck);

        Assert.Multiple(() =>
        {
            Assert.That(ThePack(), Is.Not.Empty, "the guide's steps laid out no pack");
            Assert.That(checking.StandardOutput, Does.Contain("sample.code"), checking.Output);
            Assert.That(checking.StandardOutput, Does.Contain("no faults"), checking.Output);
        });
    }

    [Test]
    public void GuidesSteps_PrintTheModsOwnDefFromThePackTheyBuilt()
    {
        // The def type that def is printed under is registered by the mod's own code and by nothing in the
        // program printing it, so this step says the pack's code was read and its own content checked against
        // it (goal.md, *Done when*).
        var printed = TheStepRunning(TheDefPrinted);

        Assert.Multiple(() =>
        {
            Assert.That(printed.StandardOutput, Does.Contain("sample.code:part"), printed.Output);
            Assert.That(printed.StandardOutput, Does.Contain("defs/parts.json"), printed.Output);
        });
    }

    /// <summary>What the page's command beginning with <paramref name="command"/> printed.</summary>
    private CommandResult TheStepRunning(string command)
    {
        var found = _steps
            .Where(step => step.Command.StartsWith(command, StringComparison.Ordinal))
            .ToArray();

        Assert.That(found, Has.Length.EqualTo(1), $"the page gives one '{command}' command");
        return found[0].Result;
    }

    [Test]
    public void GuidesFiles_AreTheCommittedSample()
    {
        // One sample, not two: every file the page writes is the committed mod's own file, so following the
        // page cannot produce a mod that differs from the one a modder reads afterwards. The restore settings
        // are the page's alone - the committed project names no path, which SampleCodeModTests holds.
        var committed = Path.Combine(Worktree.Root, "samples/SampleCodeMod");
        var written = ModdingGuide
            .Read()
            .Files
            .Where(file => !string.Equals(file.Path, "NuGet.config", StringComparison.Ordinal))
            .ToArray();

        Assert.That(written, Is.Not.Empty);
        Assert.Multiple(() =>
        {
            // Every file of the sample, not merely every file the page happens to write: a step dropped from
            // the page would otherwise leave a mod the page never finishes building.
            Assert.That(
                written.Select(file => file.Path.Replace('/', Path.DirectorySeparatorChar)),
                Is.EquivalentTo(SampleCodeModTests
                    .SourceFiles()
                    .Select(file => Path.GetRelativePath(committed, file))));

            foreach (var (path, text) in written)
            {
                var file = Path.Combine(committed, path);
                Assert.That(File.Exists(file), Is.True, path);

                // Line endings aside: .gitattributes decides those in the checkout, and a page cannot.
                Assert.That(
                    File.ReadAllText(file).ReplaceLineEndings("\n"), Is.EqualTo(text), path);
            }
        });
    }

    /// <summary>What the guide's steps laid out, as paths within the pack, in path order.</summary>
    private string[] ThePack()
    {
        var pack = _folder.PathOf(Path.Combine(ModFolder, "bin", "Debug", "net10.0", "pack"));
        return Directory.Exists(pack)
            ? [.. Directory
                .EnumerateFiles(pack, "*", SearchOption.AllDirectories)
                .Select(file => Path.GetRelativePath(pack, file))
                .Order(StringComparer.Ordinal)]
            : [];
    }

    // A command of the page, run in the mod's folder as the page says to. The words are split on spaces: the
    // guide writes none that need quoting, which the assertion below is here to keep true.
    private async Task<CommandResult> RunAsync(string command)
    {
        Assert.That(command, Does.Not.Contain("\""), "a command of the guide needs quoting");

        var words = command.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var isEcon = string.Equals(words[0], "econ", StringComparison.Ordinal);
        string[] arguments = isEcon ? [Econ, .. words[1..]] : [.. words[1..]];

        return await Command.RunAsync(
            _folder.PathOf(ModFolder), StepTimeout, isEcon ? "dotnet" : words[0], arguments);
    }
}
