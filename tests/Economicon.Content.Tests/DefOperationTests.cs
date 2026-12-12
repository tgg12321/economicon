// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Core.Tests;
using NUnit.Framework;
using SampleBasePack;
using SampleThing = SampleBasePack.ThingDef;

namespace Economicon.Content.Tests;

/// <summary>
/// What a later pack does to the defs of every pack before it: a def with a new ID is added, one with an ID
/// an earlier pack declared replaces it whole, a patch writes only the fields it names, and a remove takes
/// the def out. Everything here goes through <see cref="DefSet.Of(ContentLookup, DefTypeRegistry)"/>, the one
/// call a game and a mod both make, with packs of no game meaning.
/// </summary>
public class DefOperationTests
{
    private const string Defs = "defs/things.json";

    private const string Thing = "sample:thing-001";

    private const string Other = "sample:thing-002";

    private const string Third = "sample:thing-003";

    private static readonly long[] TheBasePacksSteps = [1, 2, 3];

    private static readonly long[] ThePatchsStep = [4];

    private static readonly string[] JustTheOtherThing = [Other];

    [Test]
    public void Of_ADefOfALaterPackWithAnIdNoEarlierPackDeclared_IsAdded()
    {
        var defs = Loaded(
            (null, File(Whole(Thing))),
            ("base", File(Whole(Other))));

        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        Assert.That(defs.Defs.Select(def => def.Id.ToString()), Is.EqualTo(new[] { Thing, Other }));
    }

    // A def declared again replaces the earlier one whole, so a field the earlier pack wrote and the later
    // one leaves out is gone rather than kept (goal.md, "Decisions already made").
    [Test]
    public void Of_ADefOfALaterPackWithAnIdAnEarlierPackDeclared_ReplacesItWhole()
    {
        var defs = Loaded(
            (null, File(Whole(Thing))),
            ("base", File(WithoutTheNote(Whole(Thing)))));

        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        var thing = Named(defs, Thing);
        Assert.Multiple(() =>
        {
            Assert.That(defs.Defs, Has.Length.EqualTo(1));
            Assert.That(((SampleThing)thing.Value).Note, Is.Null, "the base pack's note is not kept");
            Assert.That(thing.Where.Pack, Is.EqualTo("mod"));
        });
    }

    [Test]
    public void Of_AnExplicitReplace_ReplacesTheDefWhole()
    {
        var defs = Loaded(
            (null, File(Whole(Thing))),
            ("base", File(Operation("replace", Thing, WithoutTheNote(TheFieldsOf(Thing))))));

        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        Assert.Multiple(() =>
        {
            Assert.That(defs.Defs, Has.Length.EqualTo(1));
            Assert.That(((SampleThing)Named(defs, Thing).Value).Note, Is.Null);
        });
    }

    [Test]
    public void Of_APatch_WritesOnlyTheFieldsItNames()
    {
        var defs = Loaded(
            (null, File(Whole(Thing))),
            ("base", File(Patch(Thing, "\"count\": 42"))));

        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        var thing = (SampleThing)Named(defs, Thing).Value;
        Assert.Multiple(() =>
        {
            Assert.That(thing.Count, Is.EqualTo(42), "the patch's");
            Assert.That(thing.Label, Is.EqualTo(Thing), "the base pack's, which the patch left alone");
            Assert.That(thing.Note, Is.EqualTo("written whole"));
            Assert.That(thing.Steps, Is.EqualTo(TheBasePacksSteps));
        });
    }

    // A nested record merges field by field, so a patch that names one field of it leaves its siblings as
    // the pack that wrote them left them (questions.md, A3).
    [Test]
    public void Of_APatchOfANestedRecord_KeepsTheFieldsItDoesNotName()
    {
        var defs = Loaded(
            (null, File(Whole(Thing))),
            ("base", File(Patch(Thing, "\"measure\": { \"weight\": 0.5 }"))));

        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        var measure = ((SampleThing)Named(defs, Thing).Value).Measure;
        Assert.Multiple(() =>
        {
            Assert.That(measure.Weight, Is.EqualTo(Fixed64.FromRaw(1L << 31)), "the patch's half");
            Assert.That(measure.Limit, Is.EqualTo(9), "the base pack's, which the patch left alone");
        });
    }

    // A list is replaced whole rather than merged item by item (questions.md, A3).
    [Test]
    public void Of_APatchOfAList_ReplacesItWhole()
    {
        var defs = Loaded(
            (null, File(Whole(Thing))),
            ("base", File(Patch(Thing, "\"steps\": [4]"))));

        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        Assert.That(((SampleThing)Named(defs, Thing).Value).Steps, Is.EqualTo(ThePatchsStep));
    }

    [Test]
    public void Of_ARemove_TakesTheDefOutOfTheResult()
    {
        var defs = Loaded(
            (null, File(Whole(Thing), Whole(Other))),
            ("base", File(Operation("remove", Thing, string.Empty))));

        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        Assert.That(defs.Defs.Select(def => def.Id.ToString()), Is.EqualTo(JustTheOtherThing));
    }

    [Test]
    public void Of_TwoModsPatchingDifferentFieldsOfOneDef_AppliesBoth()
    {
        var defs = Loaded(
            (null, File(Whole(Thing))),
            ("base", File(Patch(Thing, "\"count\": 42"))),
            ("base", File(Patch(Thing, "\"label\": \"the later mod's\""))));

        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        var thing = (SampleThing)Named(defs, Thing).Value;
        Assert.Multiple(() =>
        {
            Assert.That(thing.Count, Is.EqualTo(42));
            Assert.That(thing.Label, Is.EqualTo("the later mod's"));
        });
    }

    [Test]
    public void Of_TwoModsPatchingOneFieldOfOneDef_KeepsTheLaterPacksValue()
    {
        var defs = Loaded(
            (null, File(Whole(Thing))),
            ("base", File(Patch(Thing, "\"count\": 42"))),
            ("base", File(Patch(Thing, "\"count\": 43"))));

        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        Assert.That(((SampleThing)Named(defs, Thing).Value).Count, Is.EqualTo(43));
    }

    // A replace is whole, so what a pack between the two had patched is gone with everything else.
    [Test]
    public void Of_AReplaceAfterAPatch_DropsThePatch()
    {
        var defs = Loaded(
            (null, File(Whole(Thing))),
            ("base", File(Patch(Thing, "\"count\": 42"))),
            ("base", File(Operation("replace", Thing, TheFieldsOf(Thing)))));

        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        Assert.That(((SampleThing)Named(defs, Thing).Value).Count, Is.EqualTo(7), "the replacing def's");
    }

    // Inheritance is resolved after every pack's operations, which is what lets a mod change one def and
    // reach every def built on it (questions.md, A4).
    [Test]
    public void Of_APatchedParent_ReachesAChildThatLeavesTheFieldOut()
    {
        var defs = Loaded(
            (null, File(Whole(Thing), Child("sample:child", Thing, "\"rate\": 2.5"))),
            ("base", File(Patch(Thing, "\"count\": 42"))));

        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        Assert.That(((SampleThing)Named(defs, "sample:child").Value).Count, Is.EqualTo(42));
    }

    [Test]
    public void Of_APatchedParent_DoesNotReachAChildThatSetsTheFieldItself()
    {
        var defs = Loaded(
            (null, File(Whole(Thing), Child("sample:child", Thing, "\"count\": 9"))),
            ("base", File(Patch(Thing, "\"count\": 42"))));

        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        Assert.That(((SampleThing)Named(defs, "sample:child").Value).Count, Is.EqualTo(9));
    }

    [Test]
    public void Of_AReplacedParent_GivesItsFieldsToItsChildren()
    {
        var replacing = TheFieldsOf(Thing).Replace("\"count\": 7", "\"count\": 42", StringComparison.Ordinal);
        var defs = Loaded(
            (null, File(Whole(Thing), Child("sample:child", Thing, "\"rate\": 2.5"))),
            ("base", File(Operation("replace", Thing, replacing))));

        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        Assert.That(((SampleThing)Named(defs, "sample:child").Value).Count, Is.EqualTo(42));
    }

    // Load order decides, and nothing else: the order a caller happens to hand its packs in does not reach
    // the result (goal.md, "Operations across packs").
    [Test]
    public void Of_ThePacksHandedInInTheOtherOrder_GivesTheSameResult()
    {
        using var folder = TestFolder.Create();
        var basePack = TestPacks.PackAt(folder, "base", null, (Defs, File(Whole(Thing))));
        var mod = TestPacks.PackAt(folder, "mod", "base", (Defs, File(Patch(Thing, "\"count\": 42"))));
        using var asGiven = PackSet.Open([basePack, mod]);
        using var backwards = PackSet.Open([mod, basePack]);

        var first = DefSet.Of(asGiven.Lookup, BothSampleTypes());
        var second = DefSet.Of(backwards.Lookup, BothSampleTypes());

        Assert.That(first.Errors, Is.Empty, Faults(first));
        Assert.That(Summarised(second), Is.EqualTo(Summarised(first)));
    }

    // Ordinal file path order decides within a pack, not the order the files happened to be written: both
    // of these packs write their later-named file first.
    [Test]
    public void Of_APacksFilesWrittenInTheOtherOrder_GivesTheSameResult()
    {
        using var folder = TestFolder.Create();
        var inPathOrder = TestPacks.PackAt(
            folder, "base", null, ("defs/a.json", File(Whole(Thing))), ("defs/b.json", File(Whole(Other))));
        var written = TestPacks.PackAt(
            folder, "other", null, ("defs/b.json", File(Whole(Other))), ("defs/a.json", File(Whole(Thing))));
        using var first = PackSet.Open([inPathOrder]);
        using var second = PackSet.Open([written]);

        var asNamed = DefSet.Of(first.Lookup, BothSampleTypes());
        var asWritten = DefSet.Of(second.Lookup, BothSampleTypes());

        Assert.That(asNamed.Errors, Is.Empty, Faults(asNamed));
        Assert.That(
            asWritten.Defs.Select(def => def.Id.ToString()),
            Is.EqualTo(asNamed.Defs.Select(def => def.Id.ToString())));
    }

    // The field names a merge matches by are the files' own bytes and the IDs are compared ordinally, so a
    // culture whose casing rules differ cannot change which field a patch lands on.
    [Test]
    public void Of_UnderTheTurkishCulture_GivesTheSameResult()
    {
        var invariant = Loaded(
            (null, File(Whole(Thing))),
            ("base", File(Patch(Thing, "\"label\": \"ILI\", \"count\": 42"))));

        using var turkish = new WhileTheCultureIs("tr-TR");
        var under = Loaded(
            (null, File(Whole(Thing))),
            ("base", File(Patch(Thing, "\"label\": \"ILI\", \"count\": 42"))));

        Assert.That(invariant.Errors, Is.Empty, Faults(invariant));
        Assert.That(Summarised(under), Is.EqualTo(Summarised(invariant)));
    }

    // A patch body is judged against the def type exactly as a def's own fields are, so a modder is told
    // what is wrong with what he wrote, in the file he wrote it in (goal.md, "Precise errors, stage (c)").
    [TestCase("\"nosuchfield\": 1", ContentErrorKind.UnknownField, TestName = "a field the def type has not")]
    [TestCase("\"count\": \"text\"", ContentErrorKind.WrongFieldType, TestName = "a value of the wrong kind")]
    [TestCase("\"count\": 1.5", ContentErrorKind.MalformedNumber, TestName = "a number the field cannot hold")]
    public void Of_APatchBodyWithAFaultOfItsOwn_ReportsItInTheBindingStage(
        string fields, ContentErrorKind kind)
    {
        var defs = Loaded(
            (null, File(Whole(Thing))),
            ("base", File(Patch(Thing, fields))));

        Assert.That(defs.Errors.Select(fault => (fault.Kind, fault.Stage, fault.Where.Pack)),
            Is.EqualTo(new[] { (kind, ContentStage.Binding, "mod") }));
    }

    // A patch says what changes and nothing more, so it is never a fault for leaving a required field out.
    [Test]
    public void Of_APatchBodyThatNamesOneFieldOfMany_IsNoFaultAtAll()
    {
        var defs = Loaded(
            (null, File(Whole(Thing))),
            ("base", File(Patch(Thing, "\"count\": 42"))));

        Assert.That(defs.Ok, Is.True, Faults(defs));
    }

    // A replace brings the def whole, so it is judged on every required field where it is written.
    [Test]
    public void Of_AReplacingDefThatLeavesARequiredFieldOut_IsReportedInTheBindingStage()
    {
        var short1 = TheFieldsOf(Thing).Replace("\"enabled\": true,", string.Empty, StringComparison.Ordinal);
        var defs = Loaded(
            (null, File(Whole(Thing))),
            ("base", File(Operation("replace", Thing, short1))));

        Assert.That(defs.Errors.Select(fault => (fault.Kind, fault.Stage, fault.Ids[^1])),
            Is.EqualTo(new[] { (ContentErrorKind.MissingField, ContentStage.Binding, "enabled") }));
    }

    [TestCase("patch", TestName = "a patch of a def that is not there")]
    [TestCase("replace", TestName = "a replace of a def that is not there")]
    [TestCase("remove", TestName = "a remove of a def that is not there")]
    public void Of_AnOperationOnADefNoPackDeclares_SaysSoNamingTheOperationAndTheId(string operation)
    {
        var defs = Loaded(
            (null, File(Whole(Other))),
            ("base", File(Operation(operation, Thing, TheBodyOf(operation, Thing)))));

        Assert.Multiple(() =>
        {
            Assert.That(defs.Errors.Select(fault => (fault.Kind, fault.Stage, fault.Where.Line)),
                Is.EqualTo(new[] { (ContentErrorKind.OperationOnMissingDef, ContentStage.Resolving, 2) }));
            Assert.That(defs.Errors[0].Ids, Does.Contain(Thing));
            Assert.That(defs.Errors[0].Message, Does.Contain(operation).And.Contains(Thing));
        });
    }

    // A def a pack took away is a different story from one nobody ever wrote, and the pack that took it is
    // what a modder has to look at (goal.md, "Precise errors, stage (c)").
    [Test]
    public void Of_AnOperationOnADefAnEarlierPackRemoved_NamesThePackThatRemovedIt()
    {
        var defs = Loaded(
            (null, File(Whole(Thing))),
            ("base", File(Operation("remove", Thing, string.Empty))),
            ("base", File(Patch(Thing, "\"count\": 42"))));

        Assert.Multiple(() =>
        {
            Assert.That(defs.Errors.Select(fault => fault.Kind),
                Is.EqualTo(new[] { ContentErrorKind.OperationOnMissingDef }));
            Assert.That(defs.Errors[0].Message, Does.Contain("mod"));
            Assert.That(defs.Errors[0].Also?.Pack, Is.EqualTo("mod"), "the pack that removed it");
        });
    }

    // A strict add is how a pack says the ID is meant to be new (questions.md, A2).
    [Test]
    public void Of_AnAddOfAnIdAnEarlierPackDeclared_SaysSoAndNamesBothPlaces()
    {
        var defs = Loaded(
            (null, File(Whole(Thing))),
            ("base", File(Operation("add", Thing, TheFieldsOf(Thing)))));

        Assert.Multiple(() =>
        {
            Assert.That(defs.Errors.Select(fault => (fault.Kind, fault.Stage)),
                Is.EqualTo(new[] { (ContentErrorKind.DefIdAlreadyDeclared, ContentStage.Resolving) }));
            Assert.That(defs.Errors[0].Also?.Pack, Is.EqualTo("base"));
        });
    }

    // Once a pack has taken a def away the ID is free again, so a later pack may bring one in under it.
    [Test]
    public void Of_AnAddOfAnIdAnEarlierPackRemoved_BringsTheDefBack()
    {
        var defs = Loaded(
            (null, File(Whole(Thing))),
            ("base", File(Operation("remove", Thing, string.Empty))),
            ("base", File(Operation("add", Thing, TheFieldsOf(Thing)))));

        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        Assert.That(Named(defs, Thing).Where.Pack, Is.EqualTo("mod-2"));
    }

    // A pack writes its own defs as it means them, so an operation of its own on one of them is two minds
    // about one def in one place (questions.md, A10).
    [Test]
    public void Of_AnOperationOnADefOfItsOwnPack_SaysSoAndNamesBothLines()
    {
        var defs = Loaded((null, File(Whole(Thing), Patch(Thing, "\"count\": 42"))));

        Assert.Multiple(() =>
        {
            Assert.That(defs.Errors.Select(fault => fault.Kind),
                Is.EqualTo(new[] { ContentErrorKind.DefIdTwiceInPack }));
            Assert.That(defs.Errors[0].Also?.Line, Is.EqualTo(2), "the line the def itself opens on");
        });
    }

    [Test]
    public void Of_TwoPatchesOfOneDefIdInOnePack_SaysSoAndNamesBothLines()
    {
        var defs = Loaded(
            (null, File(Whole(Thing))),
            ("base", File(Patch(Thing, "\"count\": 42"), Patch(Thing, "\"count\": 43"))));

        Assert.Multiple(() =>
        {
            Assert.That(defs.Errors.Select(fault => fault.Kind),
                Is.EqualTo(new[] { ContentErrorKind.DefIdTwiceInPack }));
            Assert.That(defs.Errors[0].Also?.Line, Is.EqualTo(2));
        });
    }

    [Test]
    public void Of_AnOperationWhoseDefTypeDiffersFromItsTargets_SaysSoAndNamesBothPlaces()
    {
        var defs = Loaded(
            (null, File(Whole(Thing))),
            ("base", File(GroupPatch(Thing, "\"labels\": [\"one\"]"))));

        Assert.Multiple(() =>
        {
            Assert.That(defs.Errors.Select(fault => (fault.Kind, fault.Stage)),
                Is.EqualTo(new[] { (ContentErrorKind.WrongFieldType, ContentStage.Resolving) }));
            Assert.That(defs.Errors[0].Message, Does.Contain("sample:thing").And.Contains("sample:group"));
            Assert.That(defs.Errors[0].Also?.Pack, Is.EqualTo("base"));
        });
    }

    [Test]
    public void Of_AnEntryWithTwoOperationFields_SaysSoNamingTheFourItMayWrite()
    {
        var defs = Loaded((null, File($$"""
              {
                "type": "sample:thing",
                "id": "{{Thing}}",
                "patch": { "count": 42 },
                "remove": {}
              }
            """)));

        Assert.That(defs.Errors.Select(fault => (fault.Kind, fault.Stage, fault.Where.Line)),
            Is.EqualTo(new[] { (ContentErrorKind.WrongFieldType, ContentStage.Binding, 6) }));
    }

    [TestCase("\"patch\": 42", TestName = "a patch that holds a number")]
    [TestCase("\"patch\": [{ \"count\": 42 }]", TestName = "a patch that holds a list")]
    [TestCase("\"remove\": true", TestName = "a remove that holds a truth value")]
    public void Of_AnOperationFieldHoldingSomethingOtherThanARecord_SaysSo(string written)
    {
        var defs = Loaded((null, File($$"""
              {
                "type": "sample:thing",
                "id": "{{Thing}}",
                {{written}}
              }
            """)));

        Assert.That(defs.Errors.Select(fault => (fault.Kind, fault.Stage)),
            Is.EqualTo(new[] { (ContentErrorKind.WrongFieldType, ContentStage.Binding) }));
    }

    [Test]
    public void Of_ARemoveThatHoldsFields_SaysSoTheRemoveHoldsNone()
    {
        var defs = Loaded(
            (null, File(Whole(Thing))),
            ("base", File(Operation("remove", Thing, "\"count\": 42"))));

        Assert.Multiple(() =>
        {
            Assert.That(defs.Errors.Select(fault => (fault.Kind, fault.Stage)),
                Is.EqualTo(new[] { (ContentErrorKind.WrongFieldType, ContentStage.Binding) }));
            Assert.That(defs.Errors[0].Message, Does.Contain("empty braces"));
        });
    }

    // What a def is and what it inherits from are written on the entry; inside an operation they would be
    // passed over, which is the silence this engine refuses.
    [TestCase("type")]
    [TestCase("id")]
    [TestCase("parent")]
    [TestCase("patch")]
    public void Of_AnOperationBodyNamingOneOfTheLoadersFields_SaysSo(string field)
    {
        var defs = Loaded(
            (null, File(Whole(Thing))),
            ("base", File(Patch(Thing, $"\"{field}\": \"sample:other\""))));

        Assert.Multiple(() =>
        {
            Assert.That(defs.Errors.Select(fault => (fault.Kind, fault.Stage)),
                Is.EqualTo(new[] { (ContentErrorKind.WrongFieldType, ContentStage.Binding) }));
            Assert.That(defs.Errors[0].Message, Does.Contain(field));
        });
    }

    // The def form and the operation form differ by one level of nesting, so writing one of the def's own
    // fields beside the operation is the likeliest mistake in the feature. Passing it over would let a pack
    // mean something its author never saw (progress.md, T11).
    [TestCase("add", Third, TestName = "a field beside an add")]
    [TestCase("replace", Thing, TestName = "a field beside a replace")]
    [TestCase("patch", Thing, TestName = "a field beside a patch")]
    [TestCase("remove", Thing, TestName = "a field beside a remove")]
    public void Of_AFieldOfTheDefWrittenBesideAnOperation_SaysSoNamingWhereItBelongs(
        string operation, string id)
    {
        var defs = Loaded(
            (null, File(Whole(Other), Whole(Thing))),
            ("base", File(BesideTheOperation(operation, id))));

        Assert.Multiple(() =>
        {
            Assert.That(
                defs.Errors.Select(fault => (fault.Kind, fault.Stage, fault.Where.Pack, fault.Where.Line)),
                Is.EqualTo(new[] { (ContentErrorKind.UnknownField, ContentStage.Binding, "mod", 5) }));
            Assert.That(defs.Errors[0].Message, Does.Contain("count").And.Contains(operation));
        });
    }

    // A patch changes a def's fields; what the def inherits from is written where the def is declared, so a
    // mod that wants to change that writes a replace (questions.md, A9).
    [TestCase("patch", "\"count\": 42")]
    [TestCase("remove", "")]
    public void Of_AnOperationThatNamesAParent_SaysSo(string operation, string fields)
    {
        var defs = Loaded(
            (null, File(Whole(Other), Whole(Thing))),
            ("base", File($$"""
                  {
                    "type": "sample:thing",
                    "id": "{{Thing}}",
                    "parent": "{{Other}}",
                    "{{operation}}": { {{fields}} }
                  }
                """)));

        Assert.Multiple(() =>
        {
            Assert.That(defs.Errors.Select(fault => (fault.Kind, fault.Stage, fault.Ids[^1])),
                Is.EqualTo(new[] { (ContentErrorKind.WrongFieldType, ContentStage.Binding, "parent") }));
            Assert.That(defs.Errors[0].Message, Does.Contain(operation));
        });
    }

    // A replace brings a whole def, so it says what that def inherits from like any declaration does.
    [Test]
    public void Of_AReplaceThatNamesAParent_Resolves()
    {
        var defs = Loaded(
            (null, File(Whole(Other), Whole(Thing))),
            ("base", File($$"""
                  {
                    "type": "sample:thing",
                    "id": "{{Thing}}",
                    "parent": "{{Other}}",
                    "replace": { "count": 42 }
                  }
                """)));

        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        var thing = (SampleThing)Named(defs, Thing).Value;
        Assert.Multiple(() =>
        {
            Assert.That(thing.Count, Is.EqualTo(42), "the replacing def's own");
            Assert.That(thing.Label, Is.EqualTo(Other), "what it inherits");
        });
    }

    // One fault for the remove that broke the chain, not one for the removed def and one for every def
    // that was built on it (design section 7).
    [Test]
    public void Of_AChildWhoseParentALaterPackRemoved_NamesThePackThatRemovedIt()
    {
        var defs = Loaded(
            (null, File(Whole(Thing), Child("sample:child", Thing, "\"count\": 9"))),
            ("base", File(Operation("remove", Thing, string.Empty))));

        Assert.Multiple(() =>
        {
            Assert.That(defs.Errors.Select(fault => (fault.Kind, fault.Stage)),
                Is.EqualTo(new[] { (ContentErrorKind.MissingParent, ContentStage.Resolving) }));
            Assert.That(defs.Errors[0].Message, Does.Contain("mod"));
            Assert.That(defs.Errors[0].Also?.Pack, Is.EqualTo("mod"), "the line of the remove");
        });
    }

    /// <summary>
    /// The packs handed in loaded in the order they are written here, each depending on the one named: the
    /// first is called <c>base</c> and the ones after it <c>mod</c>, <c>mod-2</c> and so on, which is how a
    /// game loads a base pack and the mods over it.
    /// </summary>
    private static DefSet Loaded(params (string? Needs, string Text)[] packs)
    {
        using var folder = TestFolder.Create();
        var paths = new string[packs.Length];
        for (var at = 0; at < packs.Length; at++)
        {
            paths[at] = TestPacks.PackAt(folder, NameOf(at), packs[at].Needs, (Defs, packs[at].Text));
        }

        using var opened = PackSet.Open([.. paths]);
        return DefSet.Of(opened.Lookup, BothSampleTypes());
    }

    private static string NameOf(int pack) => pack switch
    {
        0 => "base",
        1 => "mod",
        _ => $"mod-{pack.ToString(CultureInfo.InvariantCulture)}",
    };

    /// <summary>A def file holding the entries handed in, one after another.</summary>
    private static string File(params string[] entries) => $"[\n{string.Join(",\n", entries)}\n]";

    /// <summary>A def that leaves nothing out.</summary>
    private static string Whole(string id) => $$"""
          {
            "type": "sample:thing",
            "id": "{{id}}",
            {{TheFieldsOf(id)}}
          }
        """;

    /// <summary>The fields of a whole def, as a def or an operation body writes them.</summary>
    private static string TheFieldsOf(string id) => $$"""
        "count": 7,
            "rate": 0.1,
            "enabled": true,
            "label": "{{id}}",
            "needs": "sample:thing-002",
            "steps": [1, 2, 3],
            "measure": { "weight": 2.5, "limit": 9 },
            "note": "written whole"
        """;

    private static string WithoutTheNote(string fields) =>
        fields.Replace(",\n    \"note\": \"written whole\"", string.Empty, StringComparison.Ordinal)
            .Replace(",\n        \"note\": \"written whole\"", string.Empty, StringComparison.Ordinal);

    /// <summary>A def that names a parent and writes the fields handed in.</summary>
    private static string Child(string id, string parent, string fields) => $$"""
          {
            "type": "sample:thing",
            "id": "{{id}}",
            "parent": "{{parent}}",
            {{fields}}
          }
        """;

    /// <summary>An entry that does one of the four things to the def it names.</summary>
    private static string Operation(string operation, string id, string fields) => $$"""
          {
            "type": "sample:thing",
            "id": "{{id}}",
            "{{operation}}": { {{fields}} }
          }
        """;

    private static string Patch(string id, string fields) => Operation("patch", id, fields);

    /// <summary>
    /// What each operation writes about one def: an add and a replace bring it whole and are judged on every
    /// required field, a patch names only what it changes, and a remove holds nothing.
    /// </summary>
    private static string TheBodyOf(string operation, string id) => operation switch
    {
        "add" or "replace" => TheFieldsOf(id),
        "remove" => string.Empty,
        _ => "\"count\": 42",
    };

    /// <summary>
    /// An entry that writes one of the def's own fields beside its operation instead of inside it, which is
    /// the one level of nesting between the def form and the operation form, written wrong.
    /// </summary>
    private static string BesideTheOperation(string operation, string id) => $$"""
          {
            "type": "sample:thing",
            "id": "{{id}}",
            "count": 99,
            "{{operation}}": { {{TheBodyOf(operation, id)}} }
          }
        """;

    /// <summary>A patch that calls its target a def of the other sample def type.</summary>
    private static string GroupPatch(string id, string fields) => $$"""
          {
            "type": "sample:group",
            "id": "{{id}}",
            "patch": { {{fields}} }
          }
        """;

    /// <summary>A registry of both sample def types, registered the way a game or a mod registers one.</summary>
    private static DefTypeRegistry BothSampleTypes()
    {
        var registry = new DefTypeRegistry();
        BasePack.Register(registry);
        return registry;
    }

    private static BoundDef Named(DefSet defs, string id)
    {
        var found = defs.Defs.SingleOrDefault(
            def => string.Equals(def.Id.ToString(), id, StringComparison.Ordinal));
        Assert.That(found, Is.Not.Null, $"no def called '{id}' was bound");
        return found!;
    }

    /// <summary>
    /// Every def that came out, with where each of its fields came from: what two loads of one pack set
    /// have to agree on whatever order the caller handed the packs in.
    /// </summary>
    private static string Summarised(DefSet defs) => string.Join(
        "\n",
        defs.Defs.Select(def => $"{def.Id} {def.Value} " + string.Join(
            ", ", def.Fields.Select(field => $"{field.Path}={field.Where}"))));

    private static string Faults(DefSet defs) =>
        string.Join("; ", defs.Errors.Select(fault => fault.ToString()));
}
