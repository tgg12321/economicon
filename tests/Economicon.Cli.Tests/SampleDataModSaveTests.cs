// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core.Jobs;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Cli.Tests;

/// <summary>
/// A save of a world the sample data mod helped build, loaded through <c>econ run</c> over the base pack
/// alone (goal.md, "Save after a needed mod is removed" and "Visible load result"): the load reads nothing
/// and names every missing pack and every missing <c>pack:name</c> with how many references the state holds
/// to each, bounded a page at a time. With the mod loaded again the same save goes through, and the report
/// lists the packs it was made with beside the packs loaded now.
/// </summary>
public class SampleDataModSaveTests
{
    private const int Ok = 0;

    // Design section 9: a save whose state names content this run's packs have not, as a replay over other
    // content is refused with the same code and for the same reason - the command line was right and the
    // load is what cannot be done.
    private const int SaveContentMissing = 3;

    private const string TheMod = "sample.mod";
    private const string TheDefTheModAdds = "sample.mod:thing-added";
    private const string TheDefTheModGates = "sample.mod:thing-gated";

    /// <summary>How many references the two rows of the sample pack's store hold to each of those defs.</summary>
    private const int ReferencesToEach = 1;

    private static string TheBasePack => BasePack.Folder;

    /// <summary>Where the mod's files are: copied beside these tests, since it carries no code.</summary>
    private static string TheModPack =>
        Path.Combine(AppContext.BaseDirectory, "samples", "SampleDataMod", "pack");

    private SaveRuns _saves = null!;

    [SetUp]
    public void MakeTheRunsFolder() => _saves = new SaveRuns();

    [TearDown]
    public void RemoveTheRunsFolder() => _saves.Dispose();

    // The item goal.md calls "A save whose state refers to the sample data mod's content is refused when
    // that mod is removed": the bug this catches is a load that reads such a save anyway, or one that
    // refuses it without saying which content is gone, leaving the owner nothing to act on.
    [Test]
    public void Run_WithASaveWhoseStateNeedsAPackThatIsGone_LoadsNothingAndNamesEveryMissingPackAndName()
    {
        using var files = PackFolder.Create();
        var save = files.PathOf("state.esav");
        _saves.SaveOfTheWorldOf(save, TheBasePack, TheModPack);

        var exitCode = _saves.RunOverThePacks(out var output, out var error, [TheBasePack], "--load", save);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(SaveContentMissing));
            Assert.That(output, Is.Empty, "nothing was loaded, so the run printed no report of one");
            Assert.That(error, Does.Contain(TheMod), "the pack whose content is gone is named");
            Assert.That(error, Does.Contain(TheDefTheModAdds).And.Contain(TheDefTheModGates));
            Assert.That(error, Does.Contain("1 pack").And.Contain("2 names"));
            Assert.That(error, Does.Contain("1 in state"), "the state references to each name are counted");
        });
    }

    // The end of that removal: a run over no packs at all, which is every pack the save was made with gone
    // at once. The base pack is not named among them because nothing of the state refers to its content, and
    // a pack nothing needs never blocked a load. The bug this catches is a load that skips the whole content
    // check because the world holds no content, reports a pass, and leaves the world holding numbers this
    // run never gave out.
    [Test]
    public void Run_WithASaveLoadedOverNoPacksAtAll_LoadsNothingAndNamesTheContentThatIsGone()
    {
        using var files = PackFolder.Create();
        var save = files.PathOf("state.esav");
        _saves.SaveOfTheWorldOf(save, TheBasePack, TheModPack);

        var exitCode = _saves.RunOverThePacks(out var output, out var error, [], "--load", save);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(SaveContentMissing));
            Assert.That(output, Is.Empty, "nothing was loaded, so the run printed no report of one");
            Assert.That(error, Does.Contain(TheMod), "the pack whose content the state needs is named");
            Assert.That(error, Does.Contain("1 pack").And.Contain("2 names"));
            Assert.That(error, Does.Contain(TheDefTheModAdds).And.Contain(TheDefTheModGates));
            Assert.That(error, Does.Contain("1 in state"), "the state references to each name are counted");
        });
    }

    // The same refusal as the record a tool reads: every missing pack and name with its two counts, under a
    // total, so an agent sees the whole answer without reading the text.
    [Test]
    public void Run_WithASaveWhoseStateNeedsAPackThatIsGone_WritesEveryMissingPackAndNameAsJson()
    {
        using var files = PackFolder.Create();
        var save = files.PathOf("state.esav");
        _saves.SaveOfTheWorldOf(save, TheBasePack, TheModPack);

        var exitCode = _saves.RunOverThePacks(out var output, out _, [TheBasePack], "--json", "--load", save);

        using var refusal = JsonDocument.Parse(output);
        var missing = refusal.RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(SaveContentMissing));
            Assert.That(missing.GetProperty("pass").GetBoolean(), Is.False);
            Assert.That(missing.GetProperty("what").GetString(), Is.EqualTo("save-content"));
            Assert.That(missing.GetProperty("packs").GetProperty("total").GetInt32(), Is.EqualTo(1));
            Assert.That(missing.GetProperty("packs").GetProperty("shown")[0].GetString(), Is.EqualTo(TheMod));
            Assert.That(missing.GetProperty("ids").GetProperty("total").GetInt32(), Is.EqualTo(2));
            Assert.That(TheNamesOf(missing), Is.EqualTo(new[] { TheDefTheModAdds, TheDefTheModGates }));
            Assert.That(
                missing.GetProperty("ids").GetProperty("shown")[0].GetProperty("stateReferences").GetInt64(),
                Is.EqualTo(ReferencesToEach));
            Assert.That(
                missing.GetProperty("ids").GetProperty("shown")[0].GetProperty("commandReferences").GetInt64(),
                Is.Zero,
                "a scenario run saves no commands to come, so nothing refers to the def through one");
        });
    }

    // The item goal.md calls "paging does not lose the complete refusal result": the bug this catches is a
    // page that reports its own count as the total, or one that drops a name nothing else lists, which
    // would leave the owner acting on half a refusal.
    [Test]
    public void Run_WithAPageOfOneOverASaveMissingTwoNames_PagesThroughThemWithoutLosingAny()
    {
        using var files = PackFolder.Create();
        var save = files.PathOf("state.esav");
        _saves.SaveOfTheWorldOf(save, TheBasePack, TheModPack);

        _saves.RunOverThePacks(out var first, out _, [TheBasePack], 1, "--json", "--load", save, "--from", "0");
        _saves.RunOverThePacks(out var second, out _, [TheBasePack], 1, "--json", "--load", save, "--from", "1");

        using var firstPage = JsonDocument.Parse(first);
        using var secondPage = JsonDocument.Parse(second);
        Assert.Multiple(() =>
        {
            Assert.That(firstPage.RootElement.GetProperty("ids").GetProperty("total").GetInt32(), Is.EqualTo(2));
            Assert.That(secondPage.RootElement.GetProperty("ids").GetProperty("total").GetInt32(), Is.EqualTo(2));
            Assert.That(TheNamesOf(firstPage.RootElement), Is.EqualTo(new[] { TheDefTheModAdds }));
            Assert.That(TheNamesOf(secondPage.RootElement), Is.EqualTo(new[] { TheDefTheModGates }));
            Assert.That(
                secondPage.RootElement.GetProperty("ids").GetProperty("skipped").GetInt32(),
                Is.EqualTo(1),
                "the page says how many names it passed over to reach its own");
        });
    }

    // The item goal.md calls "A loaded save's report lists the packs it was saved with and the packs now
    // loaded": the bug this catches is a report that names only the packs of the run, leaving a reader of a
    // loaded world unable to tell what content the save was made over.
    [Test]
    public void Run_WithASaveOfTheSameContent_SaysThePacksItWasSavedWithAndThePacksLoadedNow()
    {
        using var files = PackFolder.Create();
        var save = files.PathOf("state.esav");
        _saves.SaveOfTheWorldOf(save, TheBasePack, TheModPack);

        var exitCode = _saves.RunOverThePacks(
            out var output, out var error, [TheBasePack, TheModPack], "--load", save);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok), error);
            Assert.That(output, Does.Contain("World built from 2 packs: sample 1.0.0, sample.mod 1.0.0"));
            Assert.That(output, Does.Contain("Save made with 2 packs: sample 1.0.0, sample.mod 1.0.0"));
        });
    }

    [Test]
    public void Run_WithASaveOfTheSameContentAsJson_ListsThePacksItWasSavedWithBesideThePacksLoadedNow()
    {
        using var files = PackFolder.Create();
        var save = files.PathOf("state.esav");
        _saves.SaveOfTheWorldOf(save, TheBasePack, TheModPack);

        var exitCode = _saves.RunOverThePacks(
            out var output, out var error, [TheBasePack, TheModPack], "--json", "--load", save);

        using var summary = JsonDocument.Parse(output);
        var savedWith = summary.RootElement.GetProperty("savedWith");
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok), error);
            Assert.That(savedWith.GetProperty("total").GetInt32(), Is.EqualTo(2));
            Assert.That(
                savedWith.GetProperty("shown").EnumerateArray().Select(pack => pack.GetProperty("id").GetString()),
                Is.EqualTo(new[] { "sample", TheMod }));
            Assert.That(savedWith.GetProperty("shown")[1].GetProperty("version").GetString(), Is.EqualTo("1.0.0"));
            Assert.That(
                summary.RootElement.GetProperty("saved").GetString(),
                Is.Null,
                "this run wrote no save of its own");
        });
    }

    // The world behind a refused load: the save was taken at the end of its run, so a world that had taken
    // any of it on would not be at the tick its own packs built it at. The bug this catches is a load that
    // writes part of a save into the world before finding out what it has not.
    [Test]
    public void Start_WithASaveWhoseStateNeedsAPackThatIsGone_LeavesTheWorldItsPacksBuilt()
    {
        using var files = PackFolder.Create();
        var save = files.PathOf("state.esav");
        _saves.SaveOfTheWorldOf(save, TheBasePack, TheModPack);
        using var scenarios = ScenarioFolder.Create();
        var scenario = ScenarioFile.ReadFrom(
            scenarios.Write(SaveRuns.ScenarioOverThePacks(scenarios, [TheBasePack])));

        using var jobs = new JobScheduler(threadCount: 1);
        using var run = ScenarioRun.Start(
            scenario, SaveRuns.Catalog(), RunFolder.New(_saves.RunsPath, new FakeClock(SaveRuns.Now)),
            new FakeClock(SaveRuns.Now), jobs, writesTrace: false, capturesHitches: false, loadFrom: save);

        Assert.Multiple(() =>
        {
            Assert.That(run.MissingFromTheSave, Is.Not.Null);
            Assert.That(run.World.Tick, Is.Zero, "nothing of the save reached the world its packs built");
            Assert.That(run.Loaded, Is.Null);
        });
    }

    private static string[] TheNamesOf(JsonElement refusal) =>
        [.. refusal.GetProperty("ids").GetProperty("shown").EnumerateArray()
            .Select(id => id.GetProperty("name").GetString()!)];
}
