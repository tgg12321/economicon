// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using NUnit.Framework;
using SampleThing = SampleBasePack.ThingDef;

namespace Economicon.Content.Tests;

/// <summary>
/// A def that names another def of its own type in <c>parent</c>: it resolves to its parent's resolved
/// fields with its own written over them, through any number of levels up to the chain limit, and a field it
/// leaves out is no fault of its own. Everything here goes through <see cref="DefSet.Of(ContentLookup,
/// DefTypeRegistry)"/>, the one call a game and a mod both make, and the resolved def binds through the
/// binder a def of one file binds through.
/// </summary>
public class DefParentTests
{
    private const string Defs = "defs/things.json";

    private static readonly long[] TheParentsSteps = [1, 2, 3];

    private static readonly long[] JustTheChildsStep = [4];

    private static readonly string[] TheChildThenItsParent = ["sample:child", "sample:parent"];

    [Test]
    public void Of_InheritingAcrossFiles_UsesEachOriginalSnapshotExactlyOnce()
    {
        using var folder = TestFolder.Create();
        const string children = "defs/children.json";
        using var packs = TestPacks.Opened(folder, "base", (Defs, "changed"), (children, "changed"));
        var snapshots = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [Defs] = File(Whole("sample:parent")),
            [children] = File(Child("\"count\": 9")),
        };

        var defs = DefSet.Of(packs.Lookup, BothSampleTypes(), file =>
        {
            Assert.That(snapshots.Remove(file.Path, out var original), Is.True, file.Path);
            return new PackFileResult(System.Text.Encoding.UTF8.GetBytes(original!), null);
        });

        Assert.That(snapshots, Is.Empty);
        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        var child = (SampleThing)Named(defs, "sample:child").Value;
        Assert.That(child.Label, Is.EqualTo("sample:parent"));
        Assert.That(child.Count, Is.EqualTo(9));
    }

    [Test]
    public void Of_ADefWithAParent_TakesTheParentsValueForAFieldItLeavesOut()
    {
        using var folder = TestFolder.Create();
        using var packs = TestPacks.Opened(folder, "base", (Defs, File(Whole("sample:parent"), Child("\"count\": 9"))));

        var defs = DefSet.Of(packs.Lookup, BothSampleTypes());

        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        var child = Named(defs, "sample:child");
        Assert.Multiple(() =>
        {
            Assert.That(((SampleThing)child.Value).Label, Is.EqualTo("sample:parent"));
            Assert.That(((SampleThing)child.Value).Steps, Is.EqualTo(TheParentsSteps));
            Assert.That(((SampleThing)child.Value).Note, Is.EqualTo("written whole"));
        });
    }

    [Test]
    public void Of_ADefWithAParent_KeepsItsOwnValueForAFieldItSets()
    {
        using var folder = TestFolder.Create();
        using var packs = TestPacks.Opened(folder, "base", (Defs, File(Whole("sample:parent"), Child("\"count\": 9"))));

        var defs = DefSet.Of(packs.Lookup, BothSampleTypes());

        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        Assert.That(((SampleThing)Named(defs, "sample:child").Value).Count, Is.EqualTo(9));
    }

    // Every value of a resolved def still names the file it was written in, which is what lets a modder see
    // whether a field came from the def itself or from an ancestor (goal.md, "Where each value came from").
    [Test]
    public void Of_ADefWithAParent_GivesAnInheritedFieldThePlaceTheParentWroteIt()
    {
        using var folder = TestFolder.Create();
        using var packs = TestPacks.Opened(folder, "base", (Defs, File(Whole("sample:parent"), Child("\"count\": 9"))));

        var defs = DefSet.Of(packs.Lookup, BothSampleTypes());

        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        var child = Named(defs, "sample:child");
        Assert.Multiple(() =>
        {
            Assert.That(child.WhereOf("label")?.Line, Is.EqualTo(8), "the parent's label, in the parent's def");
            Assert.That(child.WhereOf("count")?.Line, Is.EqualTo(18), "the child's own count");
        });
    }

    [Test]
    public void Of_ADefWithAParent_MergesANestedRecordFieldByField()
    {
        using var folder = TestFolder.Create();
        using var packs = TestPacks.Opened(
            folder, "base", (Defs, File(Whole("sample:parent"), Child("\"measure\": { \"weight\": 0.5 }"))));

        var defs = DefSet.Of(packs.Lookup, BothSampleTypes());

        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        var measure = ((SampleThing)Named(defs, "sample:child").Value).Measure;
        Assert.Multiple(() =>
        {
            Assert.That(measure.Weight, Is.EqualTo(Fixed64.FromRaw(1L << 31)), "the child's half");
            Assert.That(measure.Limit, Is.EqualTo(9), "the parent's, which the child left out");
        });
    }

    [Test]
    public void Of_ADefWithAParent_ReplacesAListWhole()
    {
        using var folder = TestFolder.Create();
        using var packs = TestPacks.Opened(
            folder, "base", (Defs, File(Whole("sample:parent"), Child("\"steps\": [4]"))));

        var defs = DefSet.Of(packs.Lookup, BothSampleTypes());

        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        Assert.That(((SampleThing)Named(defs, "sample:child").Value).Steps, Is.EqualTo(JustTheChildsStep));
    }

    [Test]
    public void Of_ADefThreeLevelsDeep_TakesEachLevelsNearestValue()
    {
        using var folder = TestFolder.Create();
        using var packs = TestPacks.Opened(folder, "base", (Defs, File(
            Whole("sample:gran"),
            Def("sample:mid", "sample:gran", "\"count\": 8"),
            Def("sample:kid", "sample:mid", "\"rate\": 2.5"))));

        var defs = DefSet.Of(packs.Lookup, BothSampleTypes());

        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        var kid = (SampleThing)Named(defs, "sample:kid").Value;
        Assert.Multiple(() =>
        {
            Assert.That(kid.Rate, Is.EqualTo(Fixed64.FromRaw(5L << 31)), "its own two and a half");
            Assert.That(kid.Count, Is.EqualTo(8), "the middle def's, which is the nearest one that sets it");
            Assert.That(kid.Label, Is.EqualTo("sample:gran"), "the grandparent's, which nothing below sets");
        });
    }

    // What a parent is for: a child writes what differs and leaves the rest to its parent, so a required
    // field it never writes is no fault of its own (goal.md, "Inheritance").
    [Test]
    public void Of_ADefWithAParent_LeavesRequiredFieldsToItsParentWithoutFault()
    {
        using var folder = TestFolder.Create();
        using var packs = TestPacks.Opened(folder, "base", (Defs, File(Whole("sample:parent"), Child("\"count\": 9"))));

        var defs = DefSet.Of(packs.Lookup, BothSampleTypes());

        Assert.Multiple(() =>
        {
            Assert.That(defs.Ok, Is.True, Faults(defs));
            Assert.That(defs.Defs, Has.Length.EqualTo(2));
        });
    }

    // The stage-(b) check of a def that has no parent, which this feature must leave exactly where it was:
    // such a def has nothing to inherit from, so what it leaves out is wrong the moment it is bound.
    [Test]
    public void Of_ADefWithNoParentThatLeavesARequiredFieldOut_IsStillReportedInTheBindingStage()
    {
        using var folder = TestFolder.Create();
        var aFieldShort = Whole("sample:parent")
            .Replace("\"enabled\": true,", string.Empty, StringComparison.Ordinal);
        using var packs = TestPacks.Opened(folder, "base", (Defs, File(aFieldShort)));

        var defs = DefSet.Of(packs.Lookup, BothSampleTypes());

        Assert.Multiple(() =>
        {
            Assert.That(defs.Errors.Select(fault => (fault.Kind, fault.Stage, fault.Ids[^1])),
                Is.EqualTo(new[] { (ContentErrorKind.MissingField, ContentStage.Binding, "enabled") }));
        });
    }

    // A list is replaced whole, so an item of the child's own list is a record the parent never wrote: it is
    // a field short in the resolved form and nowhere else, and that is where it is reported.
    [Test]
    public void Of_ADefWhoseResolvedFormIsStillAFieldShort_ReportsItOnceInTheResolvingStage()
    {
        using var folder = TestFolder.Create();
        using var packs = TestPacks.Opened(folder, "base", (Defs, File(
            WholeGroup("sample:group-parent"),
            """
              {
                "type": "sample:group",
                "id": "sample:group-child",
                "parent": "sample:group-parent",
                "measures": [{ "weight": 0.5 }]
              }
            """)));

        var defs = DefSet.Of(packs.Lookup, BothSampleTypes());

        Assert.That(defs.Errors.Select(fault => (fault.Kind, fault.Stage, fault.Ids[^1])),
            Is.EqualTo(new[] { (ContentErrorKind.MissingField, ContentStage.Resolving, "measures[0].limit") }));
    }

    [Test]
    public void Of_ADefNamingAParentNoPackDeclares_SaysSoNamingTheChildAndTheMissingId()
    {
        using var folder = TestFolder.Create();
        using var packs = TestPacks.Opened(
            folder, "base", (Defs, File(Def("sample:child", "sample:nobody", "\"count\": 9"))));

        var defs = DefSet.Of(packs.Lookup, BothSampleTypes());

        Assert.Multiple(() =>
        {
            Assert.That(defs.Errors.Select(fault => (fault.Kind, fault.Stage, fault.Where.Line)),
                Is.EqualTo(new[] { (ContentErrorKind.MissingParent, ContentStage.Resolving, 5) }));
            Assert.That(defs.Errors[0].Ids, Does.Contain("sample:child"));
            Assert.That(defs.Errors[0].Ids, Does.Contain("sample:nobody"));
            Assert.That(defs.Errors[0].Message, Does.Contain("sample:nobody"));
        });
    }

    // A def inherits from a def of its own type: the fields of another type would mean nothing in it, and a
    // modder who named the wrong ID has two lines to look at.
    [Test]
    public void Of_ADefWhoseParentIsOfAnotherDefType_SaysSoAndNamesBothPlaces()
    {
        using var folder = TestFolder.Create();
        using var packs = TestPacks.Opened(folder, "base", (Defs, File(
            WholeGroup("sample:group-001"), Def("sample:child", "sample:group-001", "\"count\": 9"))));

        var defs = DefSet.Of(packs.Lookup, BothSampleTypes());

        Assert.Multiple(() =>
        {
            Assert.That(defs.Errors.Select(fault => (fault.Kind, fault.Stage)),
                Is.EqualTo(new[] { (ContentErrorKind.WrongFieldType, ContentStage.Resolving) }));
            Assert.That(defs.Errors[0].Where.Line, Is.EqualTo(14), "the line the child names it on");
            Assert.That(defs.Errors[0].Also?.Line, Is.EqualTo(2), "the line the def it named starts on");
        });
    }

    [Test]
    public void Of_ADefWhoseParentFieldIsNotAName_SaysSoAtTheLineItIsWrittenOn()
    {
        using var folder = TestFolder.Create();
        using var packs = TestPacks.Opened(
            folder, "base", (Defs, File(Def("sample:child", "Not A Name", "\"count\": 9"))));

        var defs = DefSet.Of(packs.Lookup, BothSampleTypes());

        Assert.That(defs.Errors.Select(fault => (fault.Kind, fault.Stage, fault.Where.Line, fault.Ids[^1])),
            Is.EqualTo(new[] { (ContentErrorKind.WrongFieldType, ContentStage.Binding, 5, "parent") }));
    }

    [Test]
    public void Of_TwoDefsThatNameEachOtherAsParent_ReportsOneCycleNamingEveryDefInIt()
    {
        using var folder = TestFolder.Create();
        using var packs = TestPacks.Opened(folder, "base", (Defs, File(
            Def("sample:first", "sample:second", "\"count\": 9"),
            Def("sample:second", "sample:first", "\"count\": 8"))));

        var defs = DefSet.Of(packs.Lookup, BothSampleTypes());

        Assert.Multiple(() =>
        {
            Assert.That(defs.Errors.Select(fault => (fault.Kind, fault.Stage)),
                Is.EqualTo(new[] { (ContentErrorKind.ParentCycle, ContentStage.Resolving) }));
            Assert.That(defs.Errors[0].Ids, Does.Contain("sample:first"));
            Assert.That(defs.Errors[0].Ids, Does.Contain("sample:second"));
            Assert.That(defs.Errors[0].Message, Does.Contain("sample:first").And.Contains("sample:second"));
        });
    }

    [Test]
    public void Of_ADefThatNamesItselfAsItsParent_ReportsOneCircleNamingIt()
    {
        using var folder = TestFolder.Create();
        using var packs = TestPacks.Opened(
            folder, "base", (Defs, File(Def("sample:itself", "sample:itself", "\"count\": 9"))));

        var defs = DefSet.Of(packs.Lookup, BothSampleTypes());

        Assert.Multiple(() =>
        {
            Assert.That(defs.Errors.Select(fault => (fault.Kind, fault.Stage)),
                Is.EqualTo(new[] { (ContentErrorKind.ParentCycle, ContentStage.Resolving) }));
            Assert.That(defs.Errors[0].Message, Does.Contain("sample:itself"));
        });
    }

    // No follow-on errors: a def that cannot resolve because something above it cannot is told nothing of
    // its own, so one circle is one fault however many defs hang below it (design section 7).
    [Test]
    public void Of_ADefWhoseParentIsInACycle_GetsNoErrorOfItsOwn()
    {
        using var folder = TestFolder.Create();
        using var packs = TestPacks.Opened(folder, "base", (Defs, File(
            Def("sample:first", "sample:second", "\"count\": 9"),
            Def("sample:second", "sample:first", "\"count\": 8"),
            Def("sample:below", "sample:second", "\"count\": 7"))));

        var defs = DefSet.Of(packs.Lookup, BothSampleTypes());

        Assert.That(defs.Errors.Select(fault => fault.Kind), Is.EqualTo(new[] { ContentErrorKind.ParentCycle }));
    }

    [Test]
    public void Of_ADefWhoseParentIsMissing_IsNotCheckedForTheFieldsItsParentWouldGive()
    {
        using var folder = TestFolder.Create();
        using var packs = TestPacks.Opened(
            folder, "base", (Defs, File(Def("sample:child", "sample:nobody", "\"count\": 9"))));

        var defs = DefSet.Of(packs.Lookup, BothSampleTypes());

        Assert.That(defs.Errors.Select(fault => fault.Kind), Is.EqualTo(new[] { ContentErrorKind.MissingParent }),
            "a def that cannot be resolved is not judged on fields it never had the chance to inherit");
    }

    [Test]
    public void Of_ADefWithAParentAndAFaultOfItsOwn_ReportsItsOwnFaultInTheBindingStage()
    {
        using var folder = TestFolder.Create();
        using var packs = TestPacks.Opened(
            folder, "base", (Defs, File(Whole("sample:parent"), Child("\"count\": 1.5"))));

        var defs = DefSet.Of(packs.Lookup, BothSampleTypes());

        Assert.That(defs.Errors.Select(fault => (fault.Kind, fault.Stage, fault.Ids[^1])),
            Is.EqualTo(new[] { (ContentErrorKind.MalformedNumber, ContentStage.Binding, "count") }));
    }

    // A chain as long as the limit allows, walked without a stack frame per link: an untrusted pack may
    // write one as long as it has defs (design section 8).
    [Test]
    public void Of_AChainAsLongAsTheLimitAllows_Resolves()
    {
        using var folder = TestFolder.Create();
        using var packs = TestPacks.Opened(folder, "base", (Defs, AChainOf(DefParents.MaxDepth)));

        var defs = DefSet.Of(packs.Lookup, BothSampleTypes());

        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        Assert.That(defs.Defs, Has.Length.EqualTo(DefParents.MaxDepth + 1));
    }

    [Test]
    public void Of_AChainOneLongerThanTheLimit_SaysSoNamingTheLimit()
    {
        using var folder = TestFolder.Create();
        using var packs = TestPacks.Opened(folder, "base", (Defs, AChainOf(DefParents.MaxDepth + 1)));

        var defs = DefSet.Of(packs.Lookup, BothSampleTypes());

        Assert.Multiple(() =>
        {
            Assert.That(defs.Errors.Select(fault => (fault.Kind, fault.Stage)),
                Is.EqualTo(new[] { (ContentErrorKind.ParentChainTooLong, ContentStage.Resolving) }));
            Assert.That(defs.Errors[0].Message,
                Does.Contain(DefParents.MaxDepth.ToString(CultureInfo.InvariantCulture)));
            Assert.That(defs.Errors[0].Ids, Does.Contain($"sample:link-{DefParents.MaxDepth + 1}"));
        });
    }

    // The chain a pack of 20,000 defs could write, walked without a stack frame per link: a recursion over
    // this would overflow long before the limit refused it, and an overflow cannot be caught (design
    // section 8).
    [Test]
    public void Of_AChainLongerThanAStackCouldWalk_SaysSoNamingTheLimitAndNothingElse()
    {
        using var folder = TestFolder.Create();
        using var packs = TestPacks.Opened(folder, "base", (Defs, AChainOf(2000)));

        var defs = DefSet.Of(packs.Lookup, BothSampleTypes());

        Assert.Multiple(() =>
        {
            Assert.That(defs.Errors.Select(fault => (fault.Kind, fault.Ids[^1])),
                Is.EqualTo(new[]
                {
                    (ContentErrorKind.ParentChainTooLong, $"sample:link-{DefParents.MaxDepth + 1}"),
                }));
            Assert.That(defs.Defs, Has.Length.EqualTo(DefParents.MaxDepth + 1),
                "every def down to the limit resolves, and nothing below it");
        });
    }

    // The moddability proof: a mod's def inherits from a def of the pack it depends on, through the same
    // call and with no code of its own (design principle 3).
    [Test]
    public void Of_ADefWhoseParentIsInAnEarlierPack_Resolves()
    {
        using var folder = TestFolder.Create();
        var basePack = TestPacks.PackAt(folder, "base", null, (Defs, File(Whole("sample:parent"))));
        var mod = TestPacks.PackAt(folder, "mod", "base", (Defs, File(Child("\"count\": 9"))));
        using var packs = PackSet.Open([mod, basePack]);

        var defs = DefSet.Of(packs.Lookup, BothSampleTypes());

        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        var child = Named(defs, "sample:child");
        Assert.Multiple(() =>
        {
            Assert.That(((SampleThing)child.Value).Label, Is.EqualTo("sample:parent"));
            Assert.That(child.WhereOf("label")?.Pack, Is.EqualTo("base"), "the pack the value came from");
            Assert.That(child.WhereOf("count")?.Pack, Is.EqualTo("mod"));
        });
    }

    // Read order and nothing else decides where a def sits in the result, so a def's place does not depend
    // on how deep its parent chain is.
    [Test]
    public void Of_AChildWrittenBeforeItsParent_BindsThemInTheOrderTheFileWroteThem()
    {
        using var folder = TestFolder.Create();
        using var packs = TestPacks.Opened(
            folder, "base", (Defs, File(Child("\"count\": 9"), Whole("sample:parent"))));

        var defs = DefSet.Of(packs.Lookup, BothSampleTypes());

        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        Assert.That(defs.Defs.Select(def => def.Id.ToString()), Is.EqualTo(TheChildThenItsParent));
    }

    /// <summary>A def file holding the defs handed in, one after another.</summary>
    private static string File(params string[] defs) => $"[\n{string.Join(",\n", defs)}\n]";

    /// <summary>A def that leaves nothing out, which the defs below it inherit from.</summary>
    private static string Whole(string id) => $$"""
          {
            "type": "sample:thing",
            "id": "{{id}}",
            "count": 7,
            "rate": 0.1,
            "enabled": true,
            "label": "{{id}}",
            "needs": "sample:thing-002",
            "steps": [1, 2, 3],
            "measure": { "weight": 2.5, "limit": 9 },
            "note": "written whole"
          }
        """;

    /// <summary>A def of the other def type that leaves nothing out.</summary>
    private static string WholeGroup(string id) => $$"""
          {
            "type": "sample:group",
            "id": "{{id}}",
            "members": ["sample:thing-001"],
            "measures": [{ "weight": 0.5, "limit": 1 }],
            "labels": ["one"],
            "flags": [true],
            "rates": [0.25]
          }
        """;

    /// <summary>A def that names a parent and writes the fields handed in.</summary>
    private static string Def(string id, string parent, string ownFields) => $$"""
          {
            "type": "sample:thing",
            "id": "{{id}}",
            "parent": "{{parent}}",
            {{ownFields}}
          }
        """;

    private static string Child(string ownFields) => Def("sample:child", "sample:parent", ownFields);

    /// <summary>A whole def with <paramref name="links"/> defs inheriting from it, each from the one before.</summary>
    private static string AChainOf(int links)
    {
        var defs = new string[links + 1];
        defs[0] = Whole("sample:link-0");
        for (var link = 1; link <= links; link++)
        {
            defs[link] = Def($"sample:link-{link}", $"sample:link-{link - 1}", $"\"count\": {link}");
        }

        return File(defs);
    }

    /// <summary>A registry of both sample def types, registered the way a game or a mod registers one.</summary>
    private static DefTypeRegistry BothSampleTypes()
    {
        var registry = new DefTypeRegistry();
        SamplePackTypes.Register(registry);
        return registry;
    }

    private static BoundDef Named(DefSet defs, string id)
    {
        var found = defs.Defs.SingleOrDefault(
            def => string.Equals(def.Id.ToString(), id, StringComparison.Ordinal));
        Assert.That(found, Is.Not.Null, $"no def called '{id}' was bound");
        return found!;
    }

    private static string Faults(DefSet defs) =>
        string.Join("; ", defs.Errors.Select(fault => fault.ToString()));
}
