// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Mercator.Quality.Tests;

/// <summary>
/// The modding guide, followed: an empty folder, every file the page writes, every command it gives, the pack
/// its check accepts, the run that loads that pack, and the data-only pack a last step mods it with
/// (work/m6-sample-mod/goal.md, *Done when*). A step that goes stale turns this red, so the page cannot drift
/// away from the engine it documents.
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

    /// <summary>The command of the page that runs the mod's own pack alone.</summary>
    private const string TheRun = "econ run tally.json";

    /// <summary>The command of the page that runs it with the pack that mods it.</summary>
    private const string TheRunWithThePatch = "econ run tally-and-patch.json";

    /// <summary>
    /// The files the page writes that no sample commits: the restore settings, which the committed project
    /// names no path for, and the scenarios, which name a pack folder only a build makes
    /// (work/m6-sample-mod/questions.md, A2). Everything else the page writes is a committed file, which
    /// <see cref="GuidesFiles_AreTheCommittedSampleAndThePackThatModsIt"/> holds it to.
    /// </summary>
    private static readonly string[] ThePagesOwnFiles =
        ["NuGet.config", "tally.json", "tally-and-patch.json"];

    /// <summary>
    /// What the page says the watched tally does over the run: the first part's def starts it at nothing and
    /// every tick adds that def's step. Held here as numbers of their own, so a run whose tally grew by
    /// anything else is a page whose output no longer matches the engine.
    /// </summary>
    private const long TheStart = 0;

    private const long TheStep = 3;

    /// <summary>
    /// What the pack that mods the mod patches that step to. It is not the step the mod ships, so a run
    /// growing by it is a run the patch reached.
    /// </summary>
    private const long ThePatchedStep = 7;

    /// <summary>The ticks the page's scenarios run, as both of them write it.</summary>
    private const int Ticks = 4;

    /// <summary>The value the page watches, as a state query (docs/formats/state-query.md).</summary>
    private const string TheWatchedTally = "sample.code:tallies/0/0";

    /// <summary>The system the mod's own module registers, which is what the watch names as the writer.</summary>
    private const string TheModsSystem = "sample.code:tallying";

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
        _folder.Write(ModRestoreSettings.FileName, ModRestoreSettings.FromTheDependencyFeedAlone(feed));

        // A path of the page may leave the mod's folder: the pack that mods the mod is somebody else's pack,
        // and the page says to make it beside the mod rather than inside it.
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

    [Test]
    public void GuidesRun_ShowsTheModsOwnStoreGrowingByItsDefsStepEveryTick()
    {
        // The page's scenario names one module, which is in no binary this runs: it came out of the pack the
        // page's own build laid out, so a run that ticks at all is a run the mod loader brought the mod into.
        // The watch lines are the page's own output, tick by tick, naming the mod's system as the writer - a
        // store nobody wrote, or one filled from no def, would print none of them.
        var run = TheStepRunning(TheRun);

        Assert.That(run.StandardOutput, Does.Contain(TheWatchLinesGrowingBy(TheStep)), run.Output);
    }

    [Test]
    public void GuidesRunWithThePackThatModsTheMod_ShowsThePatchedStepInTheModsStore()
    {
        // A mod can be modded: the page's last pack carries no code at all, and the tally the page watches
        // grows by its number instead of the mod's own (goal.md, *Done when*). The run without it is the
        // control - the same scenario, the same watch, the mod's own step - so these lines are the patch's
        // doing and not the mod's.
        var patched = TheStepRunning(TheRunWithThePatch);

        Assert.Multiple(() =>
        {
            Assert.That(
                patched.StandardOutput, Does.Contain(TheWatchLinesGrowingBy(ThePatchedStep)), patched.Output);
            Assert.That(
                patched.StandardOutput,
                Does.Not.Contain(TheWatchLinesGrowingBy(TheStep)),
                "the patched run printed the step the mod ships");
        });
    }

    /// <summary>
    /// The page's watch lines for a tally starting at <see cref="TheStart"/> and growing by
    /// <paramref name="step"/>, as one block: the run prints them one after another, so the whole run's
    /// arithmetic is one substring of its output and a missing or reordered tick fails.
    /// </summary>
    private static string TheWatchLinesGrowingBy(long step) =>
        string.Join(Environment.NewLine, Enumerable.Range(0, Ticks).Select(tick => TheWatchLine(tick, step)));

    // A run counts its ticks from 0, so the first line of a watch is the first tick's own number.
    private static string TheWatchLine(int tick, long step)
    {
        var was = TheStart + (tick * step);
        return FormattableString.Invariant(
            $"Watch {TheWatchedTally} at tick {tick} in '{TheModsSystem}': {TheWatchedTally} {was} -> {was + step}");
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
    public void GuidesFiles_AreTheCommittedSampleAndThePackThatModsIt()
    {
        // One sample, not two: every file the page writes but its own scaffolding is a committed file, so
        // following the page cannot produce a mod, or a pack modding it, that differs from the one a modder
        // reads afterwards. Every file of both, not merely every file the page happens to write: a step
        // dropped from the page would otherwise leave a mod the page never finishes building.
        var written = ThePagesFiles();

        Assert.That(written, Is.Not.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(
                written.Select(file => file.Path.Replace('/', Path.DirectorySeparatorChar)),
                Is.EquivalentTo(TheCommittedFiles()));

            foreach (var (path, text) in written)
            {
                var file = TheCommittedFileOf(path);
                Assert.That(File.Exists(file), Is.True, path);

                // Line endings aside: .gitattributes decides those in the checkout, and a page cannot.
                Assert.That(
                    File.ReadAllText(file).ReplaceLineEndings("\n"), Is.EqualTo(text), path);
            }
        });
    }

    /// <summary>Every file the page writes that a sample commits, as the page writes its path.</summary>
    private static (string Path, string Text)[] ThePagesFiles() =>
        [.. ModdingGuide
            .Read()
            .Files
            .Where(file => !ThePagesOwnFiles.Contains(file.Path, StringComparer.Ordinal))];

    /// <summary>
    /// Every committed file the page is expected to write, as the page would write its path: the mod's own,
    /// and the pack that mods it under the folder the page makes beside the mod.
    /// </summary>
    private static string[] TheCommittedFiles()
    {
        var mod = Path.Combine(Worktree.Root, "samples/SampleCodeMod");
        return
        [
            .. SampleCodeModTests.SourceFiles().Select(file => Path.GetRelativePath(mod, file)),
            .. ModOfTheSampleMod.Files().Select(file => Path.Combine(ThePatchFolder, "pack", file)),
        ];
    }

    /// <summary>
    /// The committed file the page writes at <paramref name="path"/>. A path reaching out of the mod's folder
    /// is the pack that mods it, whose own folder the page names and this does not
    /// (<see cref="SamplePackNamesTests"/>); the rest are the mod's own.
    /// </summary>
    private static string TheCommittedFileOf(string path) =>
        path.StartsWith("../", StringComparison.Ordinal)
            ? Path.Combine(ModOfTheSampleMod.Pack(), string.Join('/', path.Split('/')[3..]))
            : Path.Combine(Worktree.Root, "samples/SampleCodeMod", path);

    /// <summary>The folder beside the mod the page writes that pack's files into, as the page names it.</summary>
    private static string ThePatchFolder =>
        ThePagesFiles()
            .Select(file => file.Path)
            .Where(path => path.StartsWith("../", StringComparison.Ordinal))
            .Select(path => Path.Combine("..", path.Split('/')[1]))
            .Distinct(StringComparer.Ordinal)
            .Single();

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

        using var turn = isEcon ? null : await BuildTurns.ForABuild.TakeAsync();
        return await Command.RunAsync(
            _folder.PathOf(ModFolder), StepTimeout, isEcon ? "dotnet" : words[0], arguments);
    }
}
