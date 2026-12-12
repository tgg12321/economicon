// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// Merging one def tree over another, which is the one thing inheritance and a patch both do: a scalar is
/// written over, a nested record merges field by field, a list is replaced whole, and every value that comes
/// out still names the pack, file, line and column it was written at. The merged form binds through the
/// binder a def of one file binds through, so a def type is declared no differently for having a parent or
/// being patched.
/// </summary>
public class MergedFieldsTests
{
    private const string Whole = """
        [
          {
            "count": 7,
            "rate": 0.1,
            "enabled": true,
            "label": "a thing",
            "needs": "sample:thing-002",
            "steps": [1, 2, 3],
            "part": { "weight": 2.5, "limit": 9 }
          }
        ]
        """;

    // A patch as a mod writes one: only the fields it means to change, and inside the nested record only one
    // of the two, so that field's sibling has to come from the def the patch is written over.
    private const string ChangesRateAndHalfThePart = """
        [
          {
            "rate": 2.5,
            "part": { "weight": 0.5 },
            "note": "patched"
          }
        ]
        """;

    private static readonly long[] JustTheOverridingTreesStep = [4];

    private static readonly string[] EveryFieldAndListItemMerged =
    [
        "count", "rate", "enabled", "label", "needs", "steps", "steps[0]", "steps[1]", "steps[2]",
        "part", "part.weight", "part.limit", "note",
    ];

    [Test]
    public void Of_AFieldBothTreesWrote_TakesTheOverridingTreesValueAndItsFile()
    {
        var faults = new List<ContentError>();

        var bound = BindMerged(Whole, ChangesRateAndHalfThePart, faults);

        Assert.That(faults, Is.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(((ThingDef)bound!.Value).Rate, Is.EqualTo(Fixed64.FromRaw(5L << 31)), "the patch's 2.5");
            Assert.That(bound!.WhereOf("rate"), Is.EqualTo(new ContentLocation(Mod, ModPath, 3, 13)));
        });
    }

    [Test]
    public void Of_AFieldOnlyTheTreeUnderneathWrote_KeepsItsValueAndTheFileItCameFrom()
    {
        var faults = new List<ContentError>();

        var bound = BindMerged(Whole, ChangesRateAndHalfThePart, faults);

        Assert.That(faults, Is.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(((ThingDef)bound!.Value).Count, Is.EqualTo(7));
            Assert.That(bound!.WhereOf("count"), Is.EqualTo(new ContentLocation(Under, UnderPath, 3, 14)));
        });
    }

    [Test]
    public void Of_AFieldOnlyTheOverridingTreeWrote_IsThereWithItsOwnFile()
    {
        var faults = new List<ContentError>();

        var bound = BindMerged(Whole, ChangesRateAndHalfThePart, faults);

        Assert.That(faults, Is.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(((ThingDef)bound!.Value).Note, Is.EqualTo("patched"));
            Assert.That(bound!.WhereOf("note")?.Pack, Is.EqualTo(Mod));
        });
    }

    [Test]
    public void Of_ANestedRecordBothTreesWrote_MergesItFieldByFieldSoASiblingKeepsItsOwnValue()
    {
        var faults = new List<ContentError>();

        var bound = BindMerged(Whole, ChangesRateAndHalfThePart, faults);

        Assert.That(faults, Is.Empty);
        var part = ((ThingDef)bound!.Value).Part;
        Assert.Multiple(() =>
        {
            Assert.That(part.Weight, Is.EqualTo(Fixed64.FromRaw(1L << 31)), "the patch's 0.5");
            Assert.That(part.Limit, Is.EqualTo(9), "the field the patch left out keeps what was underneath");
            Assert.That(bound!.WhereOf("part.weight")?.Pack, Is.EqualTo(Mod));
            Assert.That(bound.WhereOf("part.limit")?.Pack, Is.EqualTo(Under),
                "a field of a nested record the patch left out still names the file it was written in");
        });
    }

    [Test]
    public void Of_AListBothTreesWrote_TakesTheOverridingTreesListWholeRatherThanItemByItem()
    {
        var faults = new List<ContentError>();

        var bound = BindMerged(Whole, """
            [
              {
                "steps": [4]
              }
            ]
            """, faults);

        Assert.That(faults, Is.Empty);
        Assert.That(((ThingDef)bound!.Value).Steps, Is.EqualTo(JustTheOverridingTreesStep),
            "the shorter list replaces the longer one whole, so no item of it is written over item by item");
    }

    [Test]
    public void Of_ADefMergedTwiceOver_TakesTheLastTreesValue()
    {
        var faults = new List<ContentError>();
        var once = Merge(Def(Under, UnderPath, Whole), Def(Mod, ModPath, ChangesRateAndHalfThePart), faults);

        var twice = MergedFields.Of(
            once!.Where,
            new WrittenFields(once),
            new WrittenFields(Def("late", "defs/late.json", """
                [
                  {
                    "rate": 0.25
                  }
                ]
                """)),
            faults);

        Assert.That(faults, Is.Empty);
        var bound = Bind(new WrittenFields(twice!), faults);
        Assert.Multiple(() =>
        {
            Assert.That(((ThingDef)bound!.Value).Rate, Is.EqualTo(Fixed64.FromRaw(1L << 30)), "the last 0.25");
            Assert.That(bound!.WhereOf("rate")?.Pack, Is.EqualTo("late"));
            Assert.That(((ThingDef)bound.Value).Part.Limit, Is.EqualTo(9), "still what the first tree wrote");
        });
    }

    [Test]
    public void Of_ADefMergedOverAnother_ReportsNoFaultOfItsOwnAndBindsEveryFieldOfItsType()
    {
        var faults = new List<ContentError>();

        var bound = BindMerged(Whole, ChangesRateAndHalfThePart, faults);

        Assert.That(faults, Is.Empty);
        Assert.That(bound!.Fields.Select(field => field.Path), Is.EquivalentTo(EveryFieldAndListItemMerged),
            "a merged def carries a position for every field and list item it ended up with");
    }

    // The one case the merge rules do not answer: field by field is impossible when only one of the two is a
    // record, and replacing whole would quietly throw away everything the other tree wrote inside it. A
    // boundary fault, not one of the stage kinds, and it names both places so the modder sees the pair.
    [TestCase("\"part\": 5", "\"part\": { \"weight\": 0.5 }")]
    [TestCase("\"part\": { \"weight\": 0.5 }", "\"part\": 5")]
    public void Of_ARecordWrittenOverAValueThatIsNotOne_SaysSoNamingBothPlaces(string under, string over)
    {
        var faults = new List<ContentError>();

        var merged = Merge(
            Def(Under, UnderPath, $"[{{ {under} }}]"), Def(Mod, ModPath, $"[{{ {over} }}]"), faults);

        Assert.That(merged, Is.Null, "nothing is merged from a pair the rules cannot merge");
        Assert.Multiple(() =>
        {
            Assert.That(faults.Select(fault => fault.Kind), Is.EqualTo(new[] { ContentErrorKind.WrongFieldType }));
            Assert.That(faults[0].Message, Does.Contain("'part'"));
            Assert.That(faults[0].Where.Pack, Is.EqualTo(Mod), "the tree written over the other one");
            Assert.That(faults[0].Also?.Pack, Is.EqualTo(Under), "and the tree it was written over");
        });
    }

    private const string Under = "base";
    private const string UnderPath = "defs/base.json";
    private const string Mod = "mod";
    private const string ModPath = "defs/patch.json";

    private static MergedFields? Merge(ContentValue under, ContentValue over, ICollection<ContentError> faults)
        => MergedFields.Of(under.Where, new WrittenFields(under), new WrittenFields(over), faults);

    private static BoundDef? BindMerged(string under, string over, ICollection<ContentError> faults)
    {
        var merged = Merge(Def(Under, UnderPath, under), Def(Mod, ModPath, over), faults);
        Assert.That(merged, Is.Not.Null, "these two trees merge");
        return Bind(new WrittenFields(merged!), faults);
    }

    private static BoundDef? Bind(WrittenFields def, ICollection<ContentError> faults)
        => Things.Registered().Binder().BindOne(Things.Type, Things.Id, def, faults);

    /// <summary>The first def of a file read under a pack and a path of its own.</summary>
    private static ContentValue Def(string pack, string path, string text)
    {
        var read = ContentReader.Read(pack, path, Encoding.UTF8.GetBytes(text));
        Assert.That(read.Error, Is.Null, text);
        return read.File!.Root.Child(0);
    }
}
