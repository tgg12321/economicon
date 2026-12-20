// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The load <c>engine:patched-content-load</c> measures: the content-read pack with a mod pack over it that
/// patches, replaces and removes defs of it and adds 5,000 of its own inheriting three levels deep
/// (work/m3-inheritance-patching/goal.md, <c>Performance</c>). Slow, because every test of it reads a pack of
/// 20,000 defs and a mod of 8,500 changes; the fixture is written once for the whole class and read by each.
/// </summary>
[Category("Slow")]
public class PatchedContentLoadTests
{
    private const string Mod = PatchedContentPack.PackId;
    private const string Content = ContentReadPack.PackId;
    private const string Patches = "defs/patches.json";
    private const string Replaces = "defs/replaces.json";
    private const string Added = "defs/added.json";

    /// <summary>How much of a list one page holds where the command line asks for no other size.</summary>
    private const int DefaultPage = 50;

    private string _contentFolder = string.Empty;
    private string _modFolder = string.Empty;
    private PatchedContentLoad _written = null!;

    [Test]
    [NonParallelizable]
    public void Profile_PatchedLoad_StaysWithinTheMeasuredLiveMemoryCeiling()
    {
        var profile = new ContentMemoryProfile(_written);
        profile.Measure();
        TestContext.Out.WriteLine(profile.Json());

        Assert.That(profile.StageCount, Is.EqualTo(7));
        Assert.That(profile.PeakLiveBytes, Is.Positive);
        Assert.That(profile.PeakLiveBytes, Is.LessThanOrEqualTo(110_000_000L));
    }

    [OneTimeSetUp]
    public void WriteTheFixture()
    {
        _contentFolder = OwnFolder("economicon-bench-content-read-tests");
        _modFolder = OwnFolder("economicon-bench-patched-content-tests");
        _written = new PatchedContentLoad(new ContentReadLoad(_contentFolder), _modFolder);
    }

    [OneTimeTearDown]
    public void RemoveTheFixture()
    {
        foreach (var folder in new[] { _contentFolder, _modFolder })
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    // The shape the 600 ms budget is set on, as goal.md names it: a mod of 2,000 patches, 1,000 replaces, 500
    // removes and 5,000 defs of its own, three levels of inheritance under each chain's root.
    [Test]
    public void Constructor_TheModOverTheContentPack_IsTheShapeTheBudgetIsSetOn()
    {
        Assert.Multiple(() =>
        {
            Assert.That(PatchedContentLoad.Patches, Is.EqualTo(2_000));
            Assert.That(PatchedContentLoad.Replaces, Is.EqualTo(1_000));
            Assert.That(PatchedContentLoad.Removes, Is.EqualTo(500));
            Assert.That(PatchedContentLoad.AddedDefs, Is.EqualTo(5_000));
            Assert.That(PatchedContentLoad.ChainLevels, Is.EqualTo(3));
            Assert.That(PatchedContentLoad.Chains * (PatchedContentLoad.ChainLevels + 1),
                Is.EqualTo(PatchedContentLoad.AddedDefs));
            Assert.That(_written.Sources, Is.EqualTo(new[] { _contentFolder, _modFolder }));
        });
    }

    // One tick loads both packs: the content pack's defs less the ones the mod removed, plus the mod's own,
    // and the two references of every one of them resolved.
    [Test]
    public void RunTick_OneTick_BindsBothPacksLessTheDefsTheModRemoved()
    {
        var load = new PatchedContentLoad(new ContentReadLoad(_contentFolder), _modFolder);

        load.RunTick();

        Assert.Multiple(() =>
        {
            Assert.That(load.DefsBound, Is.EqualTo(PatchedContentLoad.DefsBoundPerTick));
            Assert.That(load.DefsBound, Is.EqualTo(24_500));
            Assert.That(load.ReferencesResolved, Is.EqualTo(PatchedContentLoad.ReferencesResolvedPerTick));
            Assert.That(load.ReferencesResolved, Is.EqualTo(49_000));
        });
    }

    // Every tick does the whole load again, so the counts after a pass say how many ticks really ran: a tick
    // the loop dropped would show up as a count short of the ticks it reports.
    [Test]
    public void RunTick_ASecondTick_CountsItsOwnDefsAndItsOwnReferences()
    {
        var load = new PatchedContentLoad(new ContentReadLoad(_contentFolder), _modFolder);

        load.RunTick();
        load.RunTick();

        Assert.Multiple(() =>
        {
            Assert.That(load.DefsBound, Is.EqualTo(2 * PatchedContentLoad.DefsBoundPerTick));
            Assert.That(load.ReferencesResolved, Is.EqualTo(2 * PatchedContentLoad.ReferencesResolvedPerTick));
        });
    }

    [Test]
    public void DefsBound_BeforeAnyTick_IsNone()
    {
        var load = new PatchedContentLoad(new ContentReadLoad(_contentFolder), _modFolder);

        Assert.Multiple(() =>
        {
            Assert.That(load.DefsBound, Is.Zero);
            Assert.That(load.ReferencesResolved, Is.Zero);
            Assert.That(load.Produced, Is.EqualTo("0 defs bound, 0 references resolved"));
        });
    }

    [Test]
    public void Produced_AfterATick_SaysHowManyDefsItBoundAndHowManyReferencesItResolved()
    {
        var load = new PatchedContentLoad(new ContentReadLoad(_contentFolder), _modFolder);

        load.RunTick();

        Assert.That(load.Produced, Is.EqualTo("24500 defs bound, 49000 references resolved"));
    }

    // A pass must never measure the fault path: a mod whose changes do not apply throws, naming the folder
    // and the first fault, rather than reporting a time for a load that did nothing.
    [Test]
    public void RunTick_AModWhoseChangesDoNotApply_ThrowsNamingTheFolderAndTheFirstFault()
    {
        var folder = OwnFolder("economicon-bench-patched-content-tests");
        try
        {
            var load = new PatchedContentLoad(new ContentReadLoad(_contentFolder), folder);
            File.WriteAllText(Path.Combine(folder, Patches), "this is not a def file");

            Assert.Multiple(() =>
            {
                Assert.That(
                    () => load.RunTick(),
                    Throws.InstanceOf<InvalidOperationException>().With.Message.Contains(folder));
                Assert.That(load.DefsBound, Is.Zero);
            });
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    // The load writes and removes the mod pack, so a folder that is not its own is refused before anything
    // under it is touched (CLAUDE.md, on deleting files).
    [TestCase("economicon-something-else")]
    [TestCase("economicon-bench-patched-content/../..")]
    public void Constructor_WithAFolderThatIsNotTheBenchsOwn_IsRefused(string elsewhere)
    {
        var folder = Path.Combine(Path.GetTempPath(), elsewhere);

        Assert.That(
            () => new PatchedContentLoad(new ContentReadLoad(_contentFolder), folder),
            Throws.ArgumentException.With.Message.Contains(elsewhere));
    }

    // A def the mod patched, through the verb an agent reads it with: the fields the patch wrote come from
    // the mod's own file, the fields it left alone from the pack that declared the def, and a field of a
    // nested record from each of them - the merge a record field gets (questions.md, A3).
    [TestCase("amount", Mod, Patches)]
    [TestCase("span.limit", Mod, Patches)]
    [TestCase("span.weight", Content, "defs/part.json")]
    [TestCase("part", Content, "defs/part.json")]
    [TestCase("of", Content, "defs/part.json")]
    public void ContentDef_ADefTheModPatched_PrintsEachFieldWhereItsValueCameFrom(
        string path, string pack, string file)
    {
        var run = Print(ContentReadPack.DefId(PatchedContentPack.PatchedType, 0));

        using var report = JsonDocument.Parse(run.Output);
        var field = Field(report.RootElement.GetProperty("def"), path);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(field.GetProperty("pack").GetString(), Is.EqualTo(pack));
            Assert.That(field.GetProperty("file").GetString(), Is.EqualTo(file));
        });
    }

    // A def the mod replaced: nothing of the def the content pack declared is left, so every field names the
    // mod's own file.
    [Test]
    public void ContentDef_ADefTheModReplaced_PrintsEveryFieldFromTheModsOwnFile()
    {
        var run = Print(ContentReadPack.DefId(PatchedContentPack.ReplacedType, 0));

        using var report = JsonDocument.Parse(run.Output);
        var fields = report.RootElement.GetProperty("def").GetProperty("fields");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(fields.GetProperty("limit").GetInt32(), Is.EqualTo(DefaultPage));
            Assert.That(
                fields.GetProperty("shown").EnumerateArray()
                    .Select(field => field.GetProperty("pack").GetString())
                    .Distinct(StringComparer.Ordinal),
                Is.EqualTo(new[] { Mod }));
            Assert.That(
                fields.GetProperty("shown").EnumerateArray()
                    .Select(field => field.GetProperty("file").GetString())
                    .Distinct(StringComparer.Ordinal),
                Is.EqualTo(new[] { Replaces }));
        });
    }

    // The def three levels down a chain: each field comes from the level that wrote it, and the levels are
    // written in order in the file, so a field's line rises with the level it came from. One field of a
    // nested record from the root and the other from the level that overrode it is the record merge; the
    // whole list from the deepest level is the list replacement (questions.md, A3).
    [Test]
    public void ContentDef_ADefThreeLevelsDownTheModsChain_TakesEachFieldFromTheLevelThatWroteIt()
    {
        var run = Print(PatchedContentPack.ChainId(0, PatchedContentLoad.ChainLevels));
        var ofTheRoot = Print(PatchedContentPack.ChainId(0, 0));

        using var rootReport = JsonDocument.Parse(ofTheRoot.Output);
        using var report = JsonDocument.Parse(run.Output);
        var def = report.RootElement.GetProperty("def");
        var root = Field(def, "measure.weight");
        var first = Field(def, "count");
        var second = Field(def, "measure.limit");
        var third = Field(def, "steps");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(
                def.GetProperty("fields").GetProperty("total").GetInt32(),
                Is.EqualTo(rootReport.RootElement.GetProperty("def").GetProperty("fields")
                    .GetProperty("total").GetInt32()));
            Assert.That(root.GetProperty("file").GetString(), Is.EqualTo(Added));
            Assert.That(first.GetProperty("line").GetInt32(), Is.GreaterThan(root.GetProperty("line").GetInt32()));
            Assert.That(second.GetProperty("line").GetInt32(), Is.GreaterThan(first.GetProperty("line").GetInt32()));
            Assert.That(third.GetProperty("line").GetInt32(), Is.GreaterThan(second.GetProperty("line").GetInt32()));
        });
    }

    // A def the mod removed is gone from the database: the verb says so rather than printing the def the
    // content pack declared.
    [Test]
    public void ContentDef_ADefTheModRemoved_SaysThereIsNoSuchDef()
    {
        var removed = ContentReadPack.DefId(PatchedContentPack.RemovedType, PatchedContentPack.RemovedFrom);

        var run = Print(removed);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Error, Does.Contain(removed));
        });
    }

    /// <summary>One printed field of a def, by its path, which is what the verb's own JSON holds it under.</summary>
    private static JsonElement Field(JsonElement def, string path)
    {
        var found = def.GetProperty("fields").GetProperty("shown").EnumerateArray()
            .Where(field => string.Equals(field.GetProperty("path").GetString(), path, StringComparison.Ordinal))
            .ToArray();
        Assert.That(found, Has.Length.EqualTo(1), path);
        return found[0];
    }

    private static string OwnFolder(string prefix) =>
        Path.Combine(Path.GetTempPath(), $"{prefix}-{Guid.NewGuid():N}");

    private (int ExitCode, string Output, string Error) Print(string id)
    {
        string[] arguments = ["content", "def", "--id", id, _contentFolder, _modFolder, "--json"];
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Program.Run(
            arguments, output, error, TimeProvider.System,
            new ModuleCatalog(() => new ContentReadModule()));
        TestContext.Out.WriteLine($"econ content def --id {id} -> {exitCode}");
        return (exitCode, output.ToString(), error.ToString());
    }
}
