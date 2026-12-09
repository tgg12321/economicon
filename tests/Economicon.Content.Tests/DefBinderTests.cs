// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// Binding one def's position tree to its registered record type: the values arrive, every bound field's own
/// pack, file and line reads back, and a faulty def yields one fault per fault and never a follow-on.
/// </summary>
public class DefBinderTests
{
    private const string Pack = "sample";
    private const string File = "things.json";

    private static readonly long[] TheStepsAsWritten = [1, 2, 3];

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

    [Test]
    public void Bind_ADefOfEveryFieldKind_IsThatRecordWithThoseValues()
    {
        var faults = new List<DefFault>();

        var bound = Bind(WholeDef, faults);

        Assert.That(faults, Is.Empty);
        var thing = (ThingDef)bound!.Value;
        Assert.Multiple(() =>
        {
            Assert.That(thing.Count, Is.EqualTo(7));
            Assert.That(thing.Rate, Is.EqualTo(Fixed64.FromRaw(429_496_730)), "0.1 is the nearest step to it");
            Assert.That(thing.Enabled, Is.True);
            Assert.That(thing.Label, Is.EqualTo("a thing"));
            Assert.That(thing.Needs, Is.EqualTo(new NamespacedId("sample:thing-002")));
            Assert.That(thing.Steps, Is.EqualTo(TheStepsAsWritten));
            Assert.That(thing.Part.Weight, Is.EqualTo(Fixed64.FromRaw(5L << 31)), "two and a half");
            Assert.That(thing.Part.Limit, Is.EqualTo(9));
            Assert.That(thing.Note, Is.Null, "a field the file leaves out is absent, and says so");
        });
    }

    [Test]
    public void Bind_ADefThatWritesAnOptionalField_BindsTheValueWritten()
    {
        var faults = new List<DefFault>();

        var bound = Bind(
            WholeDef.Replace("\"count\": 7,", "\"count\": 7,\n    \"note\": \"a note\",", StringComparison.Ordinal),
            faults);

        Assert.That(faults, Is.Empty);
        Assert.That(((ThingDef)bound!.Value).Note, Is.EqualTo("a note"));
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
    public void Bind_ADefAssembledFromTwoFiles_GivesEachFieldTheFileItCameFrom()
    {
        // The shape a merged tree takes once inheritance and patching land: one def, values from two files.
        var fromBase = new ContentPosition(Pack, "base.json", 12);
        var fromPatch = new ContentPosition("mod", "patch.json", 4);
        var def = DefValue.Record(
            fromBase,
            new DefField("count", DefValue.Scalar(DefValueKind.Number, fromBase, "7")),
            new DefField("rate", DefValue.Scalar(DefValueKind.Number, fromPatch, "0.1")),
            new DefField("enabled", DefValue.Scalar(DefValueKind.True, fromBase, string.Empty)),
            new DefField("label", DefValue.Scalar(DefValueKind.Text, fromPatch, "a thing")),
            new DefField("needs", DefValue.Scalar(DefValueKind.Text, fromBase, "sample:thing-002")),
            new DefField("steps", DefValue.List(fromBase, DefValue.Scalar(DefValueKind.Number, fromBase, "1"))),
            new DefField("part", DefValue.Record(
                fromPatch,
                new DefField("weight", DefValue.Scalar(DefValueKind.Number, fromPatch, "2.5")),
                new DefField("limit", DefValue.Scalar(DefValueKind.Number, fromBase, "9")))));
        var faults = new List<DefFault>();

        var bound = BindWith(typeof(ThingDef), def, faults);

        Assert.That(faults, Is.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(PositionOf(bound!, "count"), Is.EqualTo(fromBase));
            Assert.That(PositionOf(bound!, "rate"), Is.EqualTo(fromPatch));
            Assert.That(PositionOf(bound!, "part.weight"), Is.EqualTo(fromPatch));
            Assert.That(PositionOf(bound!, "part.limit"), Is.EqualTo(fromBase));
        });
    }

    [Test]
    public void Bind_ADefNamingItsTypeAndItsId_PassesOverThoseTwoRatherThanCallingThemUnknown()
    {
        var faults = new List<DefFault>();

        var bound = Bind(
            WholeDef.Replace(
                "\"count\": 7,",
                "\"type\": \"sample:thing\",\n    \"id\": \"sample:thing-001\",\n    \"count\": 7,",
                StringComparison.Ordinal),
            faults);

        Assert.That(faults, Is.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(bound!.TryGetPosition("type", out _), Is.False, "the loader reads it, not the def type");
            Assert.That(bound.TryGetPosition("id", out _), Is.False);
            Assert.That(((ThingDef)bound.Value).Count, Is.EqualTo(7), "the def's own fields still bind");
        });
    }

    [Test]
    public void Bind_ALoaderFieldNameInsideANestedRecord_IsAnUnknownFieldLikeAnyOther()
    {
        var faults = new List<DefFault>();

        Bind(
            WholeDef.Replace("\"weight\": 2.5", "\"type\": \"sample:thing\", \"weight\": 2.5",
                StringComparison.Ordinal),
            faults);

        Assert.That(faults.Select(fault => (fault.Kind, fault.FieldPath)),
            Is.EqualTo(new[] { (DefFaultKind.UnknownField, "part.type") }),
            "only a def's own two names are the loader's; deeper down they are fields like any other");
    }

    [Test]
    public void Bind_AFieldNameInTheWrongCase_IsAnUnknownField()
    {
        var faults = new List<DefFault>();

        Bind(WholeDef.Replace("\"count\"", "\"Count\"", StringComparison.Ordinal), faults);

        Assert.That(faults.Select(fault => (fault.Kind, fault.FieldPath, fault.Position.Line)),
            Does.Contain((DefFaultKind.UnknownField, "Count", 3)));
    }

    [Test]
    public void Bind_ARequiredFieldOfTheWrongType_IsNotAlsoReportedMissing()
    {
        var faults = new List<DefFault>();

        Bind(WholeDef.Replace("\"count\": 7", "\"count\": \"seven\"", StringComparison.Ordinal), faults);

        Assert.Multiple(() =>
        {
            Assert.That(faults.Select(fault => fault.Kind), Is.EqualTo(new[] { DefFaultKind.WrongValueType }));
            Assert.That(faults[0].FieldPath, Is.EqualTo("count"));
            Assert.That(faults[0].Position.Line, Is.EqualTo(3));
        });
    }

    [Test]
    public void Bind_ADefWithTwoFaults_ReportsBothAndNotOnlyTheFirst()
    {
        var faults = new List<DefFault>();

        Bind(
            WholeDef.Replace("\"count\": 7", "\"count\": 1.5", StringComparison.Ordinal)
                .Replace("\"label\"", "\"name\"", StringComparison.Ordinal),
            faults);

        Assert.That(faults.Select(fault => (fault.Kind, fault.FieldPath)), Is.EqualTo(new[]
        {
            (DefFaultKind.BadNumber, "count"),
            (DefFaultKind.UnknownField, "name"),
            (DefFaultKind.MissingRequiredField, "label"),
        }));
    }

    [Test]
    public void Bind_ADefWithoutARequiredField_ReportsItAtTheLineTheDefStartsOn()
    {
        var faults = new List<DefFault>();

        Bind(WholeDef.Replace("\"count\": 7,", string.Empty, StringComparison.Ordinal), faults);

        Assert.Multiple(() =>
        {
            Assert.That(faults.Select(fault => fault.Kind),
                Is.EqualTo(new[] { DefFaultKind.MissingRequiredField }));
            Assert.That(faults[0].FieldPath, Is.EqualTo("count"));
            Assert.That(faults[0].Position.Line, Is.EqualTo(2), "the line the def opens on");
        });
    }

    [TestCase("\"count\": 7", "\"count\": 1.5", "PointInAWholeNumber", TestName = "a count written with a point")]
    [TestCase("\"rate\": 0.1", "\"rate\": 3000000000", "OutOfRange", TestName = "a step past the range")]
    [TestCase("\"rate\": 0.1", "\"rate\": 1e5", "ExponentNotAccepted", TestName = "a power-of-ten shorthand")]
    public void Bind_ANumberTheReaderRefuses_NamesTheReason(string written, string instead, string reason)
    {
        var faults = new List<DefFault>();

        Bind(WholeDef.Replace(written, instead, StringComparison.Ordinal), faults);

        Assert.Multiple(() =>
        {
            Assert.That(faults.Select(fault => fault.Kind), Is.EqualTo(new[] { DefFaultKind.BadNumber }));
            Assert.That(faults[0].Message, Does.Contain(reason));
        });
    }

    [Test]
    public void Bind_AReferenceThatBreaksTheIdRule_IsAWrongValueTypeSayingWhy()
    {
        var faults = new List<DefFault>();

        Bind(WholeDef.Replace("sample:thing-002", "sample:Thing", StringComparison.Ordinal), faults);

        Assert.Multiple(() =>
        {
            Assert.That(faults.Select(fault => (fault.Kind, fault.FieldPath)),
                Is.EqualTo(new[] { (DefFaultKind.WrongValueType, "needs") }));
            Assert.That(faults[0].Message, Does.Contain("not allowed"));
        });
    }

    [Test]
    public void Bind_AFieldWrittenAsNull_IsAWrongValueType()
    {
        var faults = new List<DefFault>();

        Bind(WholeDef.Replace("\"label\": \"a thing\"", "\"label\": null", StringComparison.Ordinal), faults);

        Assert.That(faults.Select(fault => (fault.Kind, fault.FieldPath)),
            Is.EqualTo(new[] { (DefFaultKind.WrongValueType, "label") }));
    }

    [Test]
    public void Bind_ADefWithAFault_BindsNothing()
    {
        var faults = new List<DefFault>();

        var bound = Bind(WholeDef.Replace("\"count\": 7", "\"count\": 1.5", StringComparison.Ordinal), faults);

        Assert.That(bound, Is.Null, "a def with a fault never reaches the engine half-built");
    }

    private static BoundDef? BindWith(Type defType, DefValue def, ICollection<DefFault> faults)
    {
        var binder = new DefBinder(ThingDefs.Default);
        return binder.Bind(defType, def, faults);
    }

    private static BoundDef? Bind(string text, ICollection<DefFault> faults)
    {
        var def = DefFile.Read(Pack, File, text).Single();
        return BindWith(typeof(ThingDef), def, faults);
    }

    private static ContentPosition PositionOf(BoundDef bound, string fieldPath)
    {
        Assert.That(bound.TryGetPosition(fieldPath, out var position), Is.True, fieldPath);
        return position;
    }

    private static int LineOf(BoundDef bound, string fieldPath) => PositionOf(bound, fieldPath).Line;
}
