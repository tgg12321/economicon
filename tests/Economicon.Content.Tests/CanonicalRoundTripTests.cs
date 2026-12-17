// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Content.Tests;

/// <summary>
/// The round trip: content written in the canonical form loads again as the same content, which is what
/// makes the form a form of the content and not only a report about it
/// (docs/formats/canonical-def-files.md).
/// </summary>
public class CanonicalRoundTripTests
{
    private static readonly RuleValueCatalogue RuleValues = new(
    [
        new RuleValue("sample.rate", RuleValueType.Fixed64)
        {
            Readable = true,
            AcceptsAdd = true,
            AcceptsMultiply = true,
        },
        new RuleValue("sample.stock", RuleValueType.Whole)
        {
            Readable = true,
            Writable = true,
            AcceptsAdd = true,
        },
        new RuleValue("sample.closed", RuleValueType.Bool) { Readable = true },
    ]);

    private const string AManifestOfTheRulePack = """
        { "id": "ruled", "version": "1.0.0", "gameVersions": "(,)" }
        """;

    /// <summary>
    /// A def holding every kind of rule a def type can declare: a step rule, a whole rule, a condition, a
    /// list of rules, a modifier and an effect.
    /// </summary>
    private const string ADefOfEveryKindOfRule = """
        [
          {
            "type": "sample:ruled", "id": "ruled:first",
            "base": 2.5, "minimum": 4, "closed": false, "label": "every kind of rule",
            "output": "self.base * 2.0",
            "amount": "self.minimum + 1",
            "active": "not self.closed and sample.stock > 0",
            "amounts": ["self.minimum + 1", "self.minimum * 2"],
            "modifiers": [{ "target": "sample.rate", "kind": "add", "value": "self.base" }],
            "effects": [
              { "target": "sample.stock", "kind": "add", "value": "-self.minimum", "when": "sample.closed" }
            ]
          }
        ]
        """;

    private const string TheRulePacksCanonicalForm = """
        --- ruled/pack.json ---
        {
          "id": "ruled",
          "version": "1.0.0",
          "gameVersions": "(,)"
        }
        --- ruled/defs/defs.json ---
        [
          {
            "type": "sample:ruled",
            "id": "ruled:first",
            "base": 2.5,
            "minimum": 4,
            "closed": false,
            "label": "every kind of rule",
            "output": "self.base * 2.0",
            "amount": "self.minimum + 1",
            "active": "not self.closed and sample.stock > 0",
            "amounts": [
              "self.minimum + 1",
              "self.minimum * 2"
            ],
            "modifiers": [
              {
                "target": "sample.rate",
                "kind": "add",
                "value": "self.base"
              }
            ],
            "effects": [
              {
                "target": "sample.stock",
                "kind": "add",
                "value": "-self.minimum",
                "when": "sample.closed"
              }
            ]
          }
        ]
        """ + "\n";

    // A value written in a form the loader reads back as something else - a step cut short, a reference
    // written as a dense number, a rule written as the columns of the file it came from - would still make a
    // form that looks right, and the content would quietly change every time it was written and read.
    [Test]
    public void WriteTo_TheSampleBasePackLoadedAgain_HoldsEveryFieldValueItHeldBefore()
    {
        var registry = new DefTypeRegistry();
        SamplePackTypes.Register(registry);
        using var folder = TestFolder.Create();
        using var packs = PackSet.Open([BasePack.Folder]);
        var load = Loaded(packs, registry);
        CanonicalContent.Of(load, packs, registry).WriteTo(folder.Path);

        using var written = PackSet.Open([folder.PathOf("sample")]);
        var again = Loaded(written, registry);

        Assert.That(WrittenForm.FieldsOf(again, registry), Is.EqualTo(WrittenForm.FieldsOf(load, registry)));
    }

    // The fingerprint of a save is taken over the form of the content the save holds, and the fingerprint of
    // the same content loaded from the written files must match it, or no save could be checked against the
    // packs it was made with.
    [Test]
    public void Of_TheSampleBasePackLoadedAgain_IsTheSameCanonicalForm()
    {
        var registry = new DefTypeRegistry();
        SamplePackTypes.Register(registry);
        using var folder = TestFolder.Create();
        using var packs = PackSet.Open([BasePack.Folder]);
        var first = CanonicalContent.Of(Loaded(packs, registry), packs, registry);
        first.WriteTo(folder.Path);

        using var written = PackSet.Open([folder.PathOf("sample")]);
        var again = CanonicalContent.Of(Loaded(written, registry), written, registry);

        Assert.That(WrittenForm.TextOf(again), Is.EqualTo(WrittenForm.TextOf(first)));
    }

    // A rule is written as its own text and not as the columns of the file it was read from, so the same
    // rule laid out over two lines and over one gives the same bytes and the same fingerprint (A4).
    [Test]
    public void WriteTo_ADefOfEveryKindOfRuleLoadedAgain_HoldsEveryRuleItHeldBefore()
    {
        var registry = Rules.Registered();
        using var folder = TestFolder.Create();
        folder.Write($"ruled/{PackManifest.FileName}", AManifestOfTheRulePack);
        folder.Write("ruled/defs/ruled.json", ADefOfEveryKindOfRule);
        using var packs = PackSet.Open([folder.PathOf("ruled")]);
        var load = Loaded(packs, registry);
        using var elsewhere = TestFolder.Create();
        CanonicalContent.Of(load, packs, registry).WriteTo(elsewhere.Path);

        using var written = PackSet.Open([elsewhere.PathOf("ruled")]);
        var again = Loaded(written, registry);

        Assert.That(WrittenForm.FieldsOf(again, registry), Is.EqualTo(WrittenForm.FieldsOf(load, registry)));
    }

    // A rule compiled from a file carries the line and column it was read at. Were those part of what is
    // written, the same rule moved down a line - by a comment somebody added above it - would change the
    // form and the fingerprint, and two packs holding the same rules would not match.
    [Test]
    public void Of_TheSameRulesWrittenAtOtherLinesAndColumns_IsTheSameCanonicalForm()
    {
        var atOtherLines = "// a comment somebody added above the defs\n\n"
            + ADefOfEveryKindOfRule.Replace("\n  ", "\n      ", StringComparison.Ordinal);

        Assert.That(FormOfTheRulePack(ADefOfEveryKindOfRule), Is.EqualTo(TheRulePacksCanonicalForm));
        Assert.That(FormOfTheRulePack(atOtherLines), Is.EqualTo(TheRulePacksCanonicalForm));
    }

    // The whole of what was loaded, against the whole of what the written files load back as: the same
    // number of defs, the same def at every slot and every field of every def equal. The field round trips
    // above compare the values by def ID, which a def written at another slot, a def that went missing or a
    // def that arrived twice would pass; the fingerprint is taken over the slots, so it would not.
    [Test]
    [Category("Slow")]
    public void WriteTo_TheSampleBasePackLoadedAgain_HoldsEveryDefAtTheSameSlotWithTheSameFields() =>
        Assert.That(ReasonTheWrittenPackDiffers(text => text), Is.Null);

    // A break years from now shows up as a line of CI output and nothing else, so the difference has to name
    // the def and the field path by itself.
    [Test]
    [Category("Slow")]
    public void ReasonTheWrittenContentDiffers_AFieldValueAlteredInTheWrittenFiles_NamesThatDefAndField()
    {
        var reason = ReasonTheWrittenPackDiffers(
            text => text.Replace("\"count\": 2,", "\"count\": 7,", StringComparison.Ordinal));

        Assert.That(
            reason,
            Is.EqualTo(
                "def 'sample:thing-002' field 'count' is whole '2' in the content"
                + " and whole '7' in the written files."));
    }

    [Test]
    [Category("Slow")]
    public void ReasonTheWrittenContentDiffers_ADefMissingFromTheWrittenFiles_NamesBothDefCounts()
    {
        var pack = TheSampleBasePackAsLoaded();

        var reason = ReasonTheWrittenPackDiffers(WithoutTheDefNothingElseRefersTo);

        Assert.That(
            reason,
            Is.EqualTo($"the content holds {pack.Defs} defs and the written files {pack.Defs - 1}."));
    }

    // Slots are handed out by def ID inside a pack, so a def written under another name takes another slot
    // and moves every slot after it: the first slot that holds another def is what the difference names.
    [Test]
    [Category("Slow")]
    public void ReasonTheWrittenContentDiffers_ADefIdAlteredInTheWrittenFiles_NamesTheSlotAndBothIds()
    {
        var pack = TheSampleBasePackAsLoaded();

        var reason = ReasonTheWrittenPackDiffers(
            text => text.Replace("sample:thing-spare", "sample:aaa-spare", StringComparison.Ordinal));

        Assert.That(
            reason,
            Is.EqualTo(
                $"slot 0 holds '{pack.AtSlotZero}' in the content"
                + " and 'sample:aaa-spare' in the written files."));
    }

    // A field the writer left out of a def it wrote is the loss the round trip exists to catch, and the
    // values of the fields that are there would all still match.
    [Test]
    [Category("Slow")]
    public void ReasonTheWrittenContentDiffers_AFieldMissingFromTheWrittenFiles_NamesThatDefAndField()
    {
        var reason = ReasonTheWrittenPackDiffers(
            text => text.Replace(
                ",\n    \"note\": \"a thing that leaves nothing out\"", "", StringComparison.Ordinal));

        Assert.That(
            reason,
            Is.EqualTo("def 'sample:thing-001' holds field 'note' and the written files do not."));
    }

    // The other way round: a field only the written files hold - a default the writer wrote where the def
    // held nothing - is content the load never had, and the fingerprints would differ.
    [Test]
    [Category("Slow")]
    public void ReasonTheWrittenContentDiffers_AFieldOnlyTheWrittenFilesHold_NamesThatDefAndField()
    {
        var reason = ReasonTheWrittenPackDiffers(
            text => text.Replace(
                "\"count\": 2,", "\"count\": 2,\n    \"note\": \"written by nobody\",", StringComparison.Ordinal));

        Assert.That(
            reason,
            Is.EqualTo("the written files hold field 'note' of def 'sample:thing-002' and the content does not."));
    }

    /// <summary>
    /// What the sample base pack holds as it loads: how many defs, and the def at slot 0. The difference
    /// messages name both, and the pack grows, so the tests that assert those messages read them from the
    /// pack rather than holding a copy that a later def added to the pack makes wrong.
    /// </summary>
    private static (int Defs, string AtSlotZero) TheSampleBasePackAsLoaded()
    {
        var registry = new DefTypeRegistry();
        SamplePackTypes.Register(registry);
        using var packs = PackSet.Open([BasePack.Folder]);
        var content = Loaded(packs, registry);
        var database = content.Database!;
        var atSlotZero = content.Defs.Single(def => database.TryGetSlot(def.Id, out var slot) && slot == 0);
        return (database.Count, atSlotZero.Id.ToString());
    }

    /// <summary>
    /// Writes the sample base pack, alters the def file it wrote, loads the folder again and compares the
    /// two loads. <c>text => text</c> alters nothing and is the round trip itself.
    /// </summary>
    private static string? ReasonTheWrittenPackDiffers(Func<string, string> alter)
    {
        var registry = new DefTypeRegistry();
        SamplePackTypes.Register(registry);
        using var folder = TestFolder.Create();
        using var packs = PackSet.Open([BasePack.Folder]);
        var content = Loaded(packs, registry);
        CanonicalContent.Of(content, packs, registry).WriteTo(folder.Path);
        var defs = Path.Combine(folder.PathOf("sample"), "defs", "defs.json");
        File.WriteAllText(defs, alter(File.ReadAllText(defs)));

        using var written = PackSet.Open([folder.PathOf("sample")]);
        return RoundTrip.ReasonTheWrittenContentDiffers(content, Loaded(written, registry), registry);
    }

    /// <summary>
    /// The written def file with one whole def taken out of it, which only a def nothing refers to can be:
    /// taking out a def something needs would be refused at load and never reach the comparison.
    /// </summary>
    private static string WithoutTheDefNothingElseRefersTo(string defs)
    {
        var at = defs.IndexOf("\"sample:thing-spare\"", StringComparison.Ordinal);
        var from = defs.LastIndexOf("  {", at, StringComparison.Ordinal);
        var to = defs.IndexOf("  },", at, StringComparison.Ordinal) + "  },\n".Length;
        return defs.Remove(from, to - from);
    }

    private static string FormOfTheRulePack(string defs)
    {
        var registry = Rules.Registered();
        using var folder = TestFolder.Create();
        folder.Write($"ruled/{PackManifest.FileName}", AManifestOfTheRulePack);
        folder.Write("ruled/defs/ruled.json", defs);
        using var packs = PackSet.Open([folder.PathOf("ruled")]);
        return WrittenForm.TextOf(CanonicalContent.Of(Loaded(packs, registry), packs, registry));
    }

    private static ContentLoad Loaded(PackSet packs, DefTypeRegistry defTypes)
    {
        Assert.That(packs.Errors, Is.Empty, string.Join("; ", packs.Errors.Select(fault => fault.ToString())));
        var load = ContentLoad.Of(packs, defTypes, RuleValues);
        Assert.That(load.Errors, Is.Empty, string.Join("; ", load.Errors.Select(fault => fault.ToString())));
        return load;
    }
}
