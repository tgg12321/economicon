// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Cli.Tests;

/// <summary>
/// A save written and loaded through <c>econ run</c> (goal.md, "Visible load result"): the run saves the
/// world its last tick left, loads one back into the world its packs build, and reports the packs the save
/// was made with beside the packs it loaded now. A pack the save was made with that nothing in its state
/// needs is not content the load needs, and a save the run cannot read at all is a wrong command line, not
/// an answer about a world. The refusal a save of missing content earns is tested beside the pack whose
/// content goes missing.
/// </summary>
public class RunSaveTests
{
    private const int Ok = 0;

    // A save the run cannot read, or a command line that cannot be run as asked: nothing about the world.
    private const int UsageError = 2;

    private static string TheBasePack => BasePack.Folder;

    private SaveRuns _saves = null!;

    [SetUp]
    public void MakeTheRunsFolder() => _saves = new SaveRuns();

    [TearDown]
    public void RemoveTheRunsFolder() => _saves.Dispose();

    [Test]
    public void Run_WithNoSaveToLoad_LeavesThePacksItWasSavedWithOutOfItsAnswer()
    {
        var exitCode = _saves.RunOverThePacks(out var output, out var error, [TheBasePack], "--json");

        using var summary = JsonDocument.Parse(output);
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok), error);
            Assert.That(summary.RootElement.GetProperty("savedWith").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    // The item goal.md calls "Removing an unused pack permits loading": a pack whose content nothing in the
    // state refers to is not content the load needs, so taking it away changes nothing about reading the
    // save. The bug this catches is a load that compares pack lists instead of the content the state names.
    [Test]
    public void Run_WithASaveMadeWithAPackNothingInItsStateNeeds_LoadsItAnyway()
    {
        using var files = PackFolder.Create();
        var spare = files.Pack("spare", PackFolder.Manifest("spare"));
        var save = files.PathOf("state.esav");
        _saves.SaveOfTheWorldOf(save, TheBasePack, spare);

        var exitCode = _saves.RunOverThePacks(out var output, out var error, [TheBasePack], "--load", save);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok), error);
            Assert.That(output, Does.Contain("Save made with 2 packs: sample 1.0.0, spare 1.0.0"));
        });
    }

    // A run that loads a save plays its own ticks on top of the ticks the save already held, so the world
    // has seen more ticks than this run played. The report counts the run's own: the bug this catches is a
    // two-tick scenario reporting "4 of 2 ticks", which reads as a run that played twice the ticks it asked
    // for and leaves the owner's save demo looking wrong.
    [Test]
    public void Run_WithASaveOfAWorldThatHasAlreadyTicked_CountsTheTicksThisRunPlayed()
    {
        using var files = PackFolder.Create();
        var save = files.PathOf("state.esav");
        _saves.SaveOfTheWorldOf(save, TheBasePack);

        var exitCode = _saves.RunOverThePacks(
            out var output, out var error, [TheBasePack], "--load", save, "--json");

        using var summary = JsonDocument.Parse(output);
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok), error);
            Assert.That(
                summary.RootElement.GetProperty("ticksRun").GetInt64(),
                Is.EqualTo(SaveRuns.TicksOfTheScenario));
        });
    }

    [Test]
    public void Run_WithASaveFileThatIsNotThere_ExitsWithTheUsageError()
    {
        using var files = PackFolder.Create();

        var exitCode = _saves.RunOverThePacks(
            out _, out var error, [TheBasePack], "--load", files.PathOf("no-such-save.esav"));

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain("no-such-save.esav"));
        });
    }

    [Test]
    public void Run_WithAFileThatIsNotASave_ExitsWithTheUsageError()
    {
        using var files = PackFolder.Create();
        var notASave = files.PathOf("not-a-save.esav");
        File.WriteAllText(notASave, "this is not a save");

        var exitCode = _saves.RunOverThePacks(out _, out var error, [TheBasePack], "--load", notASave);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain("not-a-save.esav"));
        });
    }

    [Test]
    public void Run_AsPeersWithASaveToLoad_ExitsWithTheUsageError()
    {
        using var files = PackFolder.Create();

        var exitCode = _saves.RunOverThePacks(
            out _, out var error, [TheBasePack], "--peers", "2", "--load", files.PathOf("state.esav"));

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain("--load"));
        });
    }
}
