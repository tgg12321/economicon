// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Content.Tests;

/// <summary>
/// The canonical form of content a mod changed: what the database holds after every add, patch, replace and
/// remove has been applied, and not the lines the files wrote. A pack of the form holds only the defs that
/// pack's own files declared, so the written folders load again as the same set of packs
/// (docs/formats/canonical-def-files.md).
/// </summary>
public class SampleDataModCanonicalFormTests
{
    private static readonly string[] TheDataModsOwnDefs = ["sample.mod:thing-added", "sample:thing-swap"];

    /// <summary>Where the sample data mod's files are copied for this test project.</summary>
    private static string DataModFolder =>
        Path.Combine(AppContext.BaseDirectory, "samplepacks", "SampleDataMod", "pack");

    [Test]
    public void Of_TheSampleBasePackWithTheDataModAfterIt_IsTheTextOfTheGoldenFile() =>
        Golden.Verify(WrittenForm.TextOf(TheModdedForm()), "SampleDataMod.CanonicalForm");

    // A def the mod patched is one def in the database with one set of values. Were the pack's own line
    // written instead of the resolved value, the form would describe content that was never loaded, and two
    // different loads - the pack alone and the pack under the mod - would have the same fingerprint.
    [Test]
    public void Of_ADefTheModPatched_WritesTheValueTheDatabaseHolds()
    {
        var written = DefsOf(TheModdedForm(), "sample");

        Assert.That(written, Does.Contain("\"id\": \"sample:thing-001\""));
        Assert.That(Lines(written, "\"count\""), Does.Contain("\"count\": 9,"));
    }

    // thing-heir leaves its rate out and takes its parent's, and the mod patched the parent's rate. The
    // written def must hold the rate the heir ended up with, not the one the parent's file wrote.
    [Test]
    public void Of_ADefThatInheritedAPatchedField_WritesTheValueTheDatabaseHolds()
    {
        var written = DefsOf(TheModdedForm(), "sample");

        Assert.That(Defs(written, "sample:thing-heir"), Does.Contain("\"rate\": 3.5,"));
    }

    // A replaced def belongs to the pack whose file declared the def that survived, which is the mod's (A6):
    // that is how the slots were grouped, so writing it under the mod is what reloads to the same slots.
    [Test]
    public void Of_ADefTheModReplaced_WritesItUnderTheModsOwnPack()
    {
        var written = TheModdedForm();

        Assert.That(DefsOf(written, "sample.mod"), Does.Contain("\"id\": \"sample:thing-swap\""));
        Assert.That(DefsOf(written, "sample"), Does.Not.Contain("\"id\": \"sample:thing-swap\""));
    }

    [Test]
    public void Of_ADefTheModRemoved_IsAbsentFromEveryPack()
    {
        var written = WrittenForm.TextOf(TheModdedForm());

        Assert.That(written, Does.Not.Contain("thing-spare"));
    }

    // The mod's folder is a pack of its own: it holds what its files declare and nothing of the pack it
    // changed, or loading the written folders would report the same def declared twice.
    [Test]
    public void Of_TheDataMod_WritesOnlyTheDefsItsOwnFilesDeclare()
    {
        var written = DefsOf(TheModdedForm(), "sample.mod");

        Assert.That(Ids(written), Is.EqualTo(TheDataModsOwnDefs));
    }

    // An optional field is absent from the record when no file wrote one, and the form leaves it out rather
    // than writing a null the loader would refuse to bind.
    [Test]
    public void Of_ADefWhoseOptionalFieldsNoFileWrote_LeavesThoseFieldsOut()
    {
        var swapped = Defs(DefsOf(TheModdedForm(), "sample.mod"), "sample:thing-swap");

        Assert.That(swapped, Does.Not.Contain("\"note\""));
        Assert.That(swapped, Does.Not.Contain("\"source\""));
        Assert.That(swapped, Does.Not.Contain("\"output\""));
    }

    // The written folders are packs again, and loading them must give the content they were written from:
    // the mod's folder declares the def it replaced under its own files, so the two folders together hold
    // every def exactly once.
    [Test]
    public void WriteTo_TheModdedFormLoadedAgain_HoldsEveryFieldValueItHeldBefore()
    {
        var registry = new DefTypeRegistry();
        BasePack.Register(registry);
        using var folder = TestFolder.Create();
        TheModdedForm().WriteTo(folder.Path);

        using var written = PackSet.Open([folder.PathOf("sample"), folder.PathOf("sample.mod")]);
        Assert.That(
            written.Errors, Is.Empty, string.Join("; ", written.Errors.Select(fault => fault.ToString())));
        var again = ContentLoad.Of(written, registry, new RuleValueCatalogue([]));

        Assert.That(again.Errors, Is.Empty, string.Join("; ", again.Errors.Select(fault => fault.ToString())));
        Assert.That(WrittenForm.FieldsOf(again, registry), Is.EqualTo(TheModdedFields()));
    }

    private static CanonicalContent TheModdedForm()
    {
        using var packs = TheModdedPacks(out var registry, out var load);
        return CanonicalContent.Of(load, packs, registry);
    }

    /// <summary>Every field of every def the mod left in the database, as the text a written load is compared by.</summary>
    private static string TheModdedFields()
    {
        using var packs = TheModdedPacks(out var registry, out var load);
        return WrittenForm.FieldsOf(load, registry);
    }

    private static PackSet TheModdedPacks(out DefTypeRegistry registry, out ContentLoad load)
    {
        registry = new DefTypeRegistry();
        BasePack.Register(registry);
        var packs = PackSet.Open([BasePack.Folder, DataModFolder]);
        Assert.That(packs.Errors, Is.Empty, string.Join("; ", packs.Errors.Select(fault => fault.ToString())));
        load = ContentLoad.Of(packs, registry, new RuleValueCatalogue([]));
        Assert.That(load.Errors, Is.Empty, string.Join("; ", load.Errors.Select(fault => fault.ToString())));
        return packs;
    }

    /// <summary>The text of one pack's def file.</summary>
    private static string DefsOf(CanonicalContent written, string pack) =>
        written.Files.Single(
            file => string.Equals(file.Path, $"{pack}/defs/defs.json", StringComparison.Ordinal)).Text;

    /// <summary>The <c>pack:name</c> of every def of a def file, in the order the file writes them.</summary>
    private static string[] Ids(string defs) =>
        [.. Lines(defs, "\"id\"").Select(line => line.Split('"')[3])];

    /// <summary>Every line of a def file naming a field, trimmed, so a value can be matched exactly.</summary>
    private static IEnumerable<string> Lines(string defs, string field) =>
        defs.Split('\n').Select(line => line.Trim()).Where(line => line.StartsWith(field, StringComparison.Ordinal));

    /// <summary>One def of a def file, from its own <c>id</c> line to the next def's.</summary>
    private static string Defs(string defs, string id)
    {
        var at = defs.IndexOf($"\"id\": \"{id}\"", StringComparison.Ordinal);
        Assert.That(at, Is.GreaterThanOrEqualTo(0), $"no def '{id}' was written");
        var next = defs.IndexOf("\"id\": \"", at + 1, StringComparison.Ordinal);
        return next < 0 ? defs[at..] : defs[at..next];
    }
}
