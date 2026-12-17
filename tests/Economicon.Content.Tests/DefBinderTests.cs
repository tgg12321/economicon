// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using Economicon.Core;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Content.Tests;

/// <summary>
/// Binding one def of the position tree to its registered record type: the values arrive, every bound
/// field's own pack, file and line reads back, and a faulty def yields one fault per fault and never a
/// follow-on. The tree is the one <c>m3-content-packs</c> reads, so a def's fields may come from more than
/// one file.
/// </summary>
public class DefBinderTests
{
    private static readonly long[] TheStepsAsWritten = [1, 2, 3];

    private static readonly string[] TheDefTypeTheDefAndTheField = ["sample:thing", "sample:thing-001", "Count"];

    private const string WholeDef = """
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

    // A def type of the sample pack, whose list holds nested records: the one shape a def type of this
    // assembly has none of, and the shape a required field left out has to be held in as well.
    private const string GroupOfTwoMeasures = """
        [
          {
            "members": ["sample:thing-001"],
            "measures": [
              { "weight": 0.5, "limit": 1 },
              { "weight": 1.5, "limit": 2 }
            ],
            "labels": ["one"],
            "flags": [true],
            "rates": [0.25]
          }
        ]
        """;

    [Test]
    public void Bind_ADefOfEveryFieldKind_IsThatRecordWithThoseValues()
    {
        var faults = new List<ContentError>();

        var bound = Bind(WholeDef, faults);

        Assert.That(faults, Is.Empty);
        var thing = (ThingDef)bound!.Value;
        Assert.Multiple(() =>
        {
            Assert.That(thing.Count, Is.EqualTo(7));
            Assert.That(thing.Rate, Is.EqualTo(Fixed64.FromRaw(429_496_730)), "0.1 is the nearest step to it");
            Assert.That(thing.Enabled, Is.True);
            Assert.That(thing.Label, Is.EqualTo("a thing"));
            Assert.That(thing.Needs, Is.EqualTo(ContentRef.None),
                "the def it names is not among the defs bound here, so it has no dense ID");
            Assert.That(bound.References.ToArray(),
                Is.EqualTo(new[] { new BoundReference("needs", new NamespacedId("sample:thing-002")) }),
                "the name it was written with is kept for the reference stage and for printing");
            Assert.That(thing.Steps, Is.EqualTo(TheStepsAsWritten));
            Assert.That(thing.Part.Weight, Is.EqualTo(Fixed64.FromRaw(5L << 31)), "two and a half");
            Assert.That(thing.Part.Limit, Is.EqualTo(9));
            Assert.That(thing.Note, Is.Null, "a field the file leaves out is absent, and says so");
        });
    }

    [Test]
    public void Bind_ADefThatWritesAnOptionalField_BindsTheValueWritten()
    {
        var faults = new List<ContentError>();

        var bound = Bind(
            WholeDef.Replace("\"count\": 7,", "\"count\": 7,\n    \"note\": \"a note\",", StringComparison.Ordinal),
            faults);

        Assert.That(faults, Is.Empty);
        Assert.That(((ThingDef)bound!.Value).Note, Is.EqualTo("a note"));
    }

    [Test]
    public void Bind_TextWrittenWithEscapes_BindsTheTextThoseEscapesStandFor()
    {
        var faults = new List<ContentError>();

        var bound = Bind(
            WholeDef.Replace("\"a thing\"", "\"a\\tthing \\u00e9 \\\"quoted\\\"\"", StringComparison.Ordinal),
            faults);

        Assert.That(faults, Is.Empty);
        Assert.That(((ThingDef)bound!.Value).Label, Is.EqualTo("a\tthing é \"quoted\""));
    }

    [Test]
    public void Bind_ADef_GivesEveryBoundFieldTheLineItsValueWasWrittenOn()
    {
        var bound = Bind(WholeDef, []);

        Assert.Multiple(() =>
        {
            Assert.That(LineOf(bound!, "count"), Is.EqualTo(3));
            Assert.That(LineOf(bound!, "rate"), Is.EqualTo(4));
            Assert.That(LineOf(bound!, "steps"), Is.EqualTo(8));
            Assert.That(LineOf(bound!, "steps[2]"), Is.EqualTo(8), "an item of a list has its own position");
            Assert.That(LineOf(bound!, "part"), Is.EqualTo(9));
            Assert.That(LineOf(bound!, "part.limit"), Is.EqualTo(9), "a field of a nested record");
        });
    }

    [Test]
    public void Bind_ADef_GivesEveryBoundFieldThePackAndFileItsValueCameFrom()
    {
        var bound = Bind(WholeDef, []);

        Assert.That(bound!.WhereOf("count"),
            Is.EqualTo(new ContentLocation(ContentFiles.Pack, ContentFiles.Path, 3, 14)));
    }

    [Test]
    public void Bind_ADefMergedFromTwoFiles_GivesEachFieldTheFileItCameFrom()
    {
        // The shape a def with a parent and a patched def both take: one def, values from two files, merged
        // by MergedFields rather than assembled by hand (progress.md, T1).
        var fromBase = Def("base", "defs/base.json", WholeDef);
        var fromPatch = Def("mod", "defs/patch.json", WholeDef.Replace("0.1", "2.5", StringComparison.Ordinal));
        var faults = new List<ContentError>();

        var bound = BindWith(
            new WrittenFields(MergedFields.Of(
                fromBase.Where, new WrittenFields(fromBase), new WrittenFields(fromPatch), faults)!),
            faults);

        Assert.That(faults, Is.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(((ThingDef)bound!.Value).Rate, Is.EqualTo(Fixed64.FromRaw(5L << 31)), "the patch's 2.5");
            Assert.That(bound!.Where, Is.EqualTo(fromBase.Where), "the def that was written over");
            Assert.That(bound.WhereOf("rate")?.Path, Is.EqualTo("defs/patch.json"));
            Assert.That(bound.WhereOf("part")?.Pack, Is.EqualTo("mod"));
            Assert.That(bound.WhereOf("part.limit")?.Path, Is.EqualTo("defs/patch.json"),
                "a nested record's fields come from the file that record was written in");
        });
    }

    [Test]
    public void Bind_ADefNamingItsTypeAndItsId_PassesOverThoseTwoRatherThanCallingThemUnknown()
    {
        var faults = new List<ContentError>();

        var bound = Bind(
            WholeDef.Replace(
                "\"count\": 7,",
                "\"type\": \"sample:thing\",\n    \"id\": \"sample:thing-001\",\n    \"count\": 7,",
                StringComparison.Ordinal),
            faults);

        Assert.That(faults, Is.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(bound!.WhereOf("type"), Is.Null, "the loader reads it, not the def type");
            Assert.That(bound.WhereOf("id"), Is.Null);
            Assert.That(((ThingDef)bound.Value).Count, Is.EqualTo(7), "the def's own fields still bind");
        });
    }

    [TestCase("type")]
    [TestCase("parent")]
    [TestCase("replace")]
    public void Bind_AReservedNameInsideANestedRecord_IsAnUnknownFieldLikeAnyOther(string reserved)
    {
        var faults = new List<ContentError>();

        Bind(
            WholeDef.Replace("\"weight\": 2.5", $"\"{reserved}\": \"anything\", \"weight\": 2.5",
                StringComparison.Ordinal),
            faults);

        Assert.That(faults.Select(fault => (fault.Kind, Field(fault))),
            Is.EqualTo(new[] { (ContentErrorKind.UnknownField, $"part.{reserved}") }),
            "the names are held back on a def, which is what inheritance and patching read; deeper down they "
                + "are fields like any other, and no def type may declare one anyway");
    }

    [Test]
    public void Bind_AFieldNameInTheWrongCase_IsAnUnknownField()
    {
        var faults = new List<ContentError>();

        Bind(WholeDef.Replace("\"count\"", "\"Count\"", StringComparison.Ordinal), faults);

        Assert.That(faults.Select(fault => (fault.Kind, Field(fault), fault.Where.Line)),
            Does.Contain((ContentErrorKind.UnknownField, "Count", 3)));
    }

    [Test]
    public void Bind_AFault_NamesTheDefTypeTheDefAndTheFieldItIsAbout()
    {
        var faults = new List<ContentError>();

        Bind(WholeDef.Replace("\"count\"", "\"Count\"", StringComparison.Ordinal), faults);

        var unknown = faults.Single(fault => fault.Kind == ContentErrorKind.UnknownField);
        Assert.Multiple(() =>
        {
            Assert.That(unknown.Ids, Is.EqualTo(TheDefTypeTheDefAndTheField));
            Assert.That(unknown.Stage, Is.EqualTo(ContentStage.Binding));
        });
    }

    [Test]
    public void Bind_ARequiredFieldOfTheWrongType_IsNotAlsoReportedMissing()
    {
        var faults = new List<ContentError>();

        Bind(WholeDef.Replace("\"count\": 7", "\"count\": \"seven\"", StringComparison.Ordinal), faults);

        Assert.Multiple(() =>
        {
            Assert.That(faults.Select(fault => fault.Kind), Is.EqualTo(new[] { ContentErrorKind.WrongFieldType }));
            Assert.That(Field(faults[0]), Is.EqualTo("count"));
            Assert.That(faults[0].Where.Line, Is.EqualTo(3));
        });
    }

    [Test]
    public void Bind_ADefWithTwoFaults_ReportsBothAndNotOnlyTheFirst()
    {
        var faults = new List<ContentError>();

        Bind(
            WholeDef.Replace("\"count\": 7", "\"count\": 1.5", StringComparison.Ordinal)
                .Replace("\"label\"", "\"name\"", StringComparison.Ordinal),
            faults);

        // In the order the whole load reports in: the line each fault is at, so the field the def left out
        // comes first, at the line the def opens on.
        Assert.That(faults.Select(fault => (fault.Kind, Field(fault))), Is.EqualTo(new[]
        {
            (ContentErrorKind.MissingField, "label"),
            (ContentErrorKind.MalformedNumber, "count"),
            (ContentErrorKind.UnknownField, "name"),
        }));
    }

    [Test]
    public void Bind_TwoFaultsAtTheSameLineAndFieldPath_ReportsThemInOrdinalMessageOrder()
    {
        var faults = new List<ContentError>();

        // A dotted unknown name and a nested field share the printed path, despite being different fields.
        Bind(WholeDef.Replace(
            "\"limit\": 9 }", "\"limit\": false }, \"part.limit\": 9", StringComparison.Ordinal), faults);

        Assert.That(faults.Select(fault => (fault.Where.Line, Field(fault), fault.Message)), Is.EqualTo(new[]
        {
            (9, "part.limit", "'part.limit' is not a field of 'sample:thing'"),
            (9, "part.limit", "a number was wanted, false is here"),
        }));
    }

    [Test]
    public void Bind_ADefWithoutARequiredField_ReportsItAtTheLineTheDefStartsOn()
    {
        var faults = new List<ContentError>();

        Bind(WholeDef.Replace("\"count\": 7,", string.Empty, StringComparison.Ordinal), faults);

        Assert.Multiple(() =>
        {
            Assert.That(faults.Select(fault => fault.Kind), Is.EqualTo(new[] { ContentErrorKind.MissingField }));
            Assert.That(Field(faults[0]), Is.EqualTo("count"));
            Assert.That(faults[0].Where.Line, Is.EqualTo(2), "the line the def opens on");
        });
    }

    [Test]
    public void Bind_ANestedRecordWithoutARequiredField_ReportsItAtTheLineThatRecordStartsOn()
    {
        var faults = new List<ContentError>();

        var bound = Bind(WholeDef.Replace(", \"limit\": 9", string.Empty, StringComparison.Ordinal), faults);

        Assert.Multiple(() =>
        {
            Assert.That(faults.Select(fault => (fault.Kind, Field(fault))),
                Is.EqualTo(new[] { (ContentErrorKind.MissingField, "part.limit") }));
            Assert.That(faults[0].Where.Line, Is.EqualTo(9), "the line the record that lacks it opens on");
            Assert.That(bound, Is.Null, "a def with a fault is never half built");
        });
    }

    [Test]
    public void Bind_ANestedRecordOfAListWithoutARequiredField_ReportsItAtThatItemsOwnLine()
    {
        var faults = new List<ContentError>();

        var bound = BindGroup(GroupOfTwoMeasures.Replace(", \"limit\": 2", string.Empty, StringComparison.Ordinal), faults);

        Assert.Multiple(() =>
        {
            Assert.That(faults.Select(fault => (fault.Kind, Field(fault))),
                Is.EqualTo(new[] { (ContentErrorKind.MissingField, "measures[1].limit") }));
            Assert.That(faults[0].Where.Line, Is.EqualTo(6), "the line the second item opens on, not the first");
            Assert.That(bound, Is.Null, "a def with a fault is never half built");
        });
    }

    // The reason in the words the modder reads, not the name the parser gives it (NumberText.SaidPlainly).
    [TestCase("\"count\": 7", "\"count\": 1.5", NumberTextFault.PointInAWholeNumber, TestName = "a count written with a point")]
    [TestCase("\"rate\": 0.1", "\"rate\": 3000000000", NumberTextFault.OutOfRange, TestName = "a step past the range")]
    [TestCase("\"rate\": 0.1", "\"rate\": 1e5", NumberTextFault.ExponentNotAccepted, TestName = "a power-of-ten shorthand")]
    public void Bind_ANumberTheReaderRefuses_NamesTheReason(
        string written, string instead, NumberTextFault reason)
    {
        var faults = new List<ContentError>();

        Bind(WholeDef.Replace(written, instead, StringComparison.Ordinal), faults);

        Assert.Multiple(() =>
        {
            Assert.That(faults.Select(fault => fault.Kind), Is.EqualTo(new[] { ContentErrorKind.MalformedNumber }));
            Assert.That(faults[0].Message, Does.Contain(NumberText.SaidPlainly(reason)));
        });
    }

    [Test]
    public void Bind_AReferenceThatBreaksTheIdRule_IsAWrongValueTypeSayingWhy()
    {
        var faults = new List<ContentError>();

        Bind(WholeDef.Replace("sample:thing-002", "sample:Thing", StringComparison.Ordinal), faults);

        Assert.Multiple(() =>
        {
            Assert.That(faults.Select(fault => (fault.Kind, Field(fault))),
                Is.EqualTo(new[] { (ContentErrorKind.WrongFieldType, "needs") }));
            Assert.That(faults[0].Message, Does.Contain("not allowed"));
        });
    }

    [Test]
    public void Bind_AFieldWrittenAsNull_IsAWrongValueType()
    {
        var faults = new List<ContentError>();

        Bind(WholeDef.Replace("\"label\": \"a thing\"", "\"label\": null", StringComparison.Ordinal), faults);

        Assert.That(faults.Select(fault => (fault.Kind, Field(fault))),
            Is.EqualTo(new[] { (ContentErrorKind.WrongFieldType, "label") }));
    }

    [Test]
    public void Bind_ADefWithAFault_BindsNothing()
    {
        var faults = new List<ContentError>();

        var bound = Bind(WholeDef.Replace("\"count\": 7", "\"count\": 1.5", StringComparison.Ordinal), faults);

        Assert.That(bound, Is.Null, "a def with a fault never reaches the engine half-built");
    }

    // The names the loader reads off the entry itself: what the def inherits from and what a pack adds,
    // replaces, patches and removes with. A def type may declare none of them (DefTypeRegistry), so the
    // walk passes over them rather than taking one for a field of the def or refusing it (questions.md, A5).
    [TestCase("parent")]
    [TestCase("add")]
    [TestCase("replace")]
    [TestCase("patch")]
    [TestCase("remove")]
    public void Bind_ADefWithAFieldUnderANameTheLoaderReads_PassesOverItAndBindsTheDef(string reserved)
    {
        var faults = new List<ContentError>();

        var bound = Bind(
            WholeDef.Replace("\"count\": 7,", $"\"{reserved}\": \"anything\",\n    \"count\": 7,",
                StringComparison.Ordinal),
            faults);

        Assert.That(faults, Is.Empty);
        Assert.That(((ThingDef)bound!.Value).Count, Is.EqualTo(7));
    }

    // Only on the def itself: inside a nested record a reserved name is a field like any other, so one no
    // record of the def type declares is a stray field rather than something the loader reads.
    [Test]
    public void Bind_ANestedRecordWithAFieldUnderANameTheLoaderReads_SaysItIsNotAField()
    {
        var faults = new List<ContentError>();

        Bind(
            WholeDef.Replace("{ \"weight\": 2.5,", "{ \"parent\": \"anything\", \"weight\": 2.5,",
                StringComparison.Ordinal),
            faults);

        Assert.That(faults.Select(fault => (fault.Kind, Field(fault))),
            Is.EqualTo(new[] { (ContentErrorKind.UnknownField, "part.parent") }));
    }

    [Test]
    public void Bind_AListLongerThanTheLimit_SaysSoNamingTheLimit()
    {
        var faults = new List<ContentError>();

        Bind(WholeDef.Replace("[1, 2, 3]", AListOf(DefSet.MaxListLength + 1), StringComparison.Ordinal), faults);

        Assert.Multiple(() =>
        {
            Assert.That(faults.Select(fault => (fault.Kind, Field(fault))),
                Is.EqualTo(new[] { (ContentErrorKind.ListTooLong, "steps") }));
            Assert.That(faults[0].Message, Does.Contain(TheLimit(DefSet.MaxListLength)));
        });
    }

    [Test]
    public void Bind_AListExactlyAtTheLimit_Binds()
    {
        var faults = new List<ContentError>();

        var bound = Bind(WholeDef.Replace("[1, 2, 3]", AListOf(DefSet.MaxListLength), StringComparison.Ordinal), faults);

        Assert.That(faults, Is.Empty);
        Assert.That(((ThingDef)bound!.Value).Steps, Has.Count.EqualTo(DefSet.MaxListLength));
    }

    [Test]
    public void Bind_ATextValueLongerThanTheLimit_SaysSoNamingTheLimit()
    {
        var faults = new List<ContentError>();

        Bind(
            WholeDef.Replace("\"a thing\"", $"\"{new string('x', DefSet.MaxTextBytes + 1)}\"", StringComparison.Ordinal),
            faults);

        Assert.Multiple(() =>
        {
            Assert.That(faults.Select(fault => (fault.Kind, Field(fault))),
                Is.EqualTo(new[] { (ContentErrorKind.TextTooLong, "label") }));
            Assert.That(faults[0].Message, Does.Contain(TheLimit(DefSet.MaxTextBytes)));
        });
    }

    [Test]
    public void Bind_ATextValueExactlyAtTheLimit_Binds()
    {
        var faults = new List<ContentError>();

        var bound = Bind(
            WholeDef.Replace("\"a thing\"", $"\"{new string('x', DefSet.MaxTextBytes)}\"", StringComparison.Ordinal),
            faults);

        Assert.That(faults, Is.Empty);
        Assert.That(((ThingDef)bound!.Value).Label, Has.Length.EqualTo(DefSet.MaxTextBytes));
    }

    [Test]
    public void Bind_ANumberOfMoreDigitsThanTheLimit_SaysSoNamingTheLimit()
    {
        var faults = new List<ContentError>();

        Bind(
            WholeDef.Replace("\"rate\": 0.1", $"\"rate\": 0.{new string('1', NumberText.MaxDigits + 1)}",
                StringComparison.Ordinal),
            faults);

        Assert.Multiple(() =>
        {
            Assert.That(faults.Select(fault => (fault.Kind, Field(fault))),
                Is.EqualTo(new[] { (ContentErrorKind.MalformedNumber, "rate") }));
            Assert.That(faults[0].Message, Does.Contain(TheLimit(NumberText.MaxDigits)));
        });
    }

    private static string AListOf(int items) =>
        $"[{string.Join(", ", Enumerable.Range(1, items).Select(item => item.ToString(CultureInfo.InvariantCulture)))}]";

    /// <summary>A limit as its own rejection names it, so a test reads the number from one place.</summary>
    private static string TheLimit(int limit) => limit.ToString(CultureInfo.InvariantCulture);

    private static BoundDef? BindWith(WrittenFields def, ICollection<ContentError> faults)
        => Things.Registered().Binder().BindOne(Things.Type, Things.Id, def, faults);

    private static BoundDef? Bind(string text, ICollection<ContentError> faults)
        => BindWith(new WrittenFields(ContentFiles.ReadWithoutFault(text).Root.Child(0)), faults);

    /// <summary>The first def of a file, bound as the sample pack's group type, whose list holds records.</summary>
    private static BoundDef? BindGroup(string text, ICollection<ContentError> faults)
    {
        var registry = new DefTypeRegistry();
        SamplePackTypes.Register(registry);
        return registry.Binder().BindOne(
            BasePack.GroupType, new NamespacedId("sample:group-001"),
            new WrittenFields(ContentFiles.ReadWithoutFault(text).Root.Child(0)), faults);
    }

    /// <summary>The first def of a file read under a pack and path of its own.</summary>
    private static ContentValue Def(string pack, string path, string text)
    {
        var read = ContentReader.Read(pack, path, Encoding.UTF8.GetBytes(text));
        Assert.That(read.Error, Is.Null);
        return read.File!.Root.Child(0);
    }

    /// <summary>The field path a fault is about: the last of the IDs it names.</summary>
    private static string Field(ContentError fault) => fault.Ids[^1];

    private static int LineOf(BoundDef bound, string fieldPath)
    {
        var where = bound.WhereOf(fieldPath);
        Assert.That(where, Is.Not.Null, fieldPath);
        return where!.Value.Line;
    }
}
