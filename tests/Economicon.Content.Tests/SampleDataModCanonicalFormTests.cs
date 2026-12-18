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
    private static readonly string[] TheDataModsOwnDefs =
        ["sample.mod:thing-added", "sample.mod:thing-gated", "sample:thing-swap"];

    /// <summary>The rate the mod patched into the parent, as a rate is printed: an exact step, not a float.</summary>
    private const string Rate = "3.5000000000";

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
        SamplePackTypes.Register(registry);
        using var folder = TestFolder.Create();
        TheModdedForm().WriteTo(folder.Path);

        using var written = PackSet.Open([folder.PathOf("sample"), folder.PathOf("sample.mod")]);
        Assert.That(
            written.Errors, Is.Empty, string.Join("; ", written.Errors.Select(fault => fault.ToString())));
        var again = ContentLoad.Of(written, registry, SamplePackTypes.Values());

        Assert.That(again.Errors, Is.Empty, string.Join("; ", again.Errors.Select(fault => fault.ToString())));
        Assert.That(WrittenForm.FieldsOf(again, registry), Is.EqualTo(TheModdedFields()));
    }

    // The whole of the modded content against the whole of what the written folders load back as: the same
    // number of defs, the same def at every slot and every field of every def equal. The field round trip
    // above compares by def ID, which the mod's own hazards would pass - a replaced def declared by both
    // folders and so loaded twice, or one written at another slot - and the fingerprint is taken over the
    // slots, so it would not.
    [Test]
    [Category("Slow")]
    public void WriteTo_TheModdedFormLoadedAgain_HoldsEveryDefAtTheSameSlotWithTheSameFields()
    {
        using var packs = TheModdedPacks(out var registry, out var content);
        using var folder = TestFolder.Create();
        CanonicalContent.Of(content, packs, registry).WriteTo(folder.Path);

        using var written = TheWrittenPacks(folder);

        Assert.That(
            RoundTrip.ReasonTheWrittenContentDiffers(content, Loaded(written, registry), registry), Is.Null);
    }

    // What the mod did has to survive the round trip as the mod's result, not as the base pack's lines: the
    // def it added present, the def it replaced holding the replacement's number, the def it patched and the
    // heir of the def it patched holding the patched numbers, and the def it removed gone. The comparison
    // above would hold just as well if both sides had lost all of it, so these are named on both sides.
    [Test]
    [Category("Slow")]
    public void WriteTo_TheModdedFormLoadedAgain_HoldsWhatTheModAddedReplacedPatchedAndRemoved()
    {
        using var packs = TheModdedPacks(out var registry, out var content);
        using var folder = TestFolder.Create();
        CanonicalContent.Of(content, packs, registry).WriteTo(folder.Path);

        using var written = TheWrittenPacks(folder);
        var again = Loaded(written, registry);

        Assert.Multiple(() =>
        {
            Assert.That(Values(content, again, registry, "sample.mod:thing-added", "count"), Is.EqualTo("2"));
            Assert.That(Values(content, again, registry, "sample:thing-swap", "count"), Is.EqualTo("5"));
            Assert.That(Values(content, again, registry, "sample:thing-001", "count"), Is.EqualTo("9"));
            Assert.That(Values(content, again, registry, "sample:thing-parent", "rate"), Is.EqualTo(Rate));
            Assert.That(Values(content, again, registry, "sample:thing-heir", "rate"), Is.EqualTo(Rate));
            Assert.That(Values(content, again, registry, "sample:thing-spare", "count"), Is.Null);
        });
    }

    /// <summary>The two folders the modded form was written to, opened as the pair of packs they are.</summary>
    private static PackSet TheWrittenPacks(TestFolder folder)
    {
        var packs = PackSet.Open([folder.PathOf("sample"), folder.PathOf("sample.mod")]);
        Assert.That(packs.Errors, Is.Empty, string.Join("; ", packs.Errors.Select(fault => fault.ToString())));
        return packs;
    }

    private static ContentLoad Loaded(PackSet packs, DefTypeRegistry registry)
    {
        var load = ContentLoad.Of(packs, registry, SamplePackTypes.Values());
        Assert.That(load.Errors, Is.Empty, string.Join("; ", load.Errors.Select(fault => fault.ToString())));
        return load;
    }

    /// <summary>
    /// What both loads hold for one field of one def, or null when neither holds that def. Asserting on the
    /// pair is what makes "on both sides" one assertion: were the two to differ, the pair would not equal
    /// either value and the failure would print both.
    /// </summary>
    private static string? Values(
        ContentLoad content, ContentLoad written, DefTypeRegistry registry, string id, string field)
    {
        var held = Value(content, registry, id, field);
        var again = Value(written, registry, id, field);
        return string.Equals(held, again, StringComparison.Ordinal)
            ? held
            : $"{held ?? "nothing"} in the content and {again ?? "nothing"} in the written files";
    }

    private static string? Value(ContentLoad load, DefTypeRegistry registry, string id, string field)
    {
        var def = load.Defs.SingleOrDefault(
            candidate => string.Equals(candidate.Id.ToString(), id, StringComparison.Ordinal));
        return def is null
            ? null
            : DefPrinter.FieldsOf(def, registry)
                .Single(printed => string.Equals(printed.Path, field, StringComparison.Ordinal)).Value;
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
        SamplePackTypes.Register(registry);
        var packs = PackSet.Open([BasePack.Folder, DataModFolder]);
        Assert.That(packs.Errors, Is.Empty, string.Join("; ", packs.Errors.Select(fault => fault.ToString())));
        load = ContentLoad.Of(packs, registry, SamplePackTypes.Values());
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
