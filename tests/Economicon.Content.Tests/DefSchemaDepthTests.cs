// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// The schema of a def type below its own fields: what a list of each kind states, what a record nested in a
/// def states, and the two things the loader says at every depth - that a field nobody declared is a fault,
/// and how much one value may hold.
/// </summary>
public class DefSchemaDepthTests
{
    private static readonly NamespacedId CrateType = new("sample:crate");

    // The fields of the sample pack's nested record, and the parts of a modifier and of an effect, as a def
    // file writes them.
    private static readonly string[] TheFieldsOfAMeasure = ["weight", "limit"];
    private static readonly string[] TheFieldsOfAModifier = ["target", "kind", "value", "when"];
    private static readonly string[] TheRequiredFieldsOfAModifier = ["target", "kind", "value"];

    [TestCase("sample:thing", "steps", "integer", TestName = "a list of whole numbers")]
    [TestCase("sample:group", "rates", "number", TestName = "a list of fixed-point numbers")]
    [TestCase("sample:group", "flags", "boolean", TestName = "a list of true or false")]
    [TestCase("sample:group", "labels", "string", TestName = "a list of text")]
    [TestCase("sample:group", "members", "string", TestName = "a list of references")]
    [TestCase("sample:group", "measures", "object", TestName = "a list of records")]
    public void Of_AListField_IsAnArrayOfItsItemKind(string typeId, string field, string itemKind)
    {
        var list = Schemas.FieldOf(DeclaringADefOf(typeId), field);

        Assert.Multiple(() =>
        {
            Assert.That((string?)list["type"], Is.EqualTo("array"));
            Assert.That((string?)Schemas.ItemsOf(list)["type"], Is.EqualTo(itemKind));
        });
    }

    [Test]
    public void Of_AListOfReferences_HoldsItemsUnderThePackNameRule()
    {
        var members = Schemas.ItemsOf(Schemas.FieldOf(DeclaringADefOf("sample:group"), "members"));

        Assert.Multiple(() =>
        {
            Assert.That((int?)members["maxLength"], Is.EqualTo(NamespacedId.MaxLength));
            Assert.That((string?)members["pattern"], Is.Not.Null.And.Contains(":"));
        });
    }

    [Test]
    public void Of_AListOfRecords_HoldsItemsStatingTheRecordsOwnFields()
    {
        var complete = Schemas.WhenItNamesNoParent(DeclaringADefOf("sample:group"))!;
        var measure = Schemas.ItemsOf(Schemas.FieldOf(complete, "measures"));

        Assert.Multiple(() =>
        {
            Assert.That(Schemas.FieldNamesOf(measure), Is.EqualTo(TheFieldsOfAMeasure));
            Assert.That(Schemas.RequiredOf(measure), Is.EqualTo(TheFieldsOfAMeasure));
            Assert.That((string?)Schemas.FieldOf(measure, "weight")["type"], Is.EqualTo("number"));
        });
    }

    [Test]
    public void Of_ANestedRecord_IsAnObjectOfItsOwnFieldsWithNoTypeAndNoIdOfItsOwn()
    {
        var measure = Schemas.FieldOf(DeclaringADefOf("sample:thing"), "measure");

        Assert.Multiple(() =>
        {
            Assert.That((string?)measure["type"], Is.EqualTo("object"));
            Assert.That(Schemas.FieldNamesOf(measure), Is.EqualTo(TheFieldsOfAMeasure));
            Assert.That((string?)Schemas.FieldOf(measure, "limit")["type"], Is.EqualTo("integer"));
        });
    }

    [Test]
    public void Of_ARecordInsideARecord_IsStatedToItsFullDepth()
    {
        var part = Schemas.FieldOf(Schemas.FieldOf(DeclaringACrate(), "shelf"), "part");

        Assert.Multiple(() =>
        {
            Assert.That((string?)part["type"], Is.EqualTo("object"));
            Assert.That((string?)Schemas.FieldOf(part, "weight")["type"], Is.EqualTo("number"));
            Assert.That((string?)Schemas.FieldOf(part, "limit")["type"], Is.EqualTo("integer"));
        });
    }

    [TestCase("""{"patch":{"shelf":{"part":{"limit":9}}}}""", true)]
    [TestCase("""{"parent":"sample:parent","shelf":{"part":{"limit":9}}}""", true)]
    [TestCase("""{"shelf":{"label":"shelf","part":{"limit":9}},"shelves":[]}""", false)]
    public void Of_ARecordInsideARecord_RequiresCompleteFieldsOnlyWithoutAParent(string text, bool accepted)
    {
        var registry = new DefTypeRegistry();
        registry.Add<CrateDef>(CrateType, ThingDefs.Default);
        var entry = JsonNode.Parse(text)!.AsObject();
        entry["type"] = (JsonNode?)CrateType.ToString();
        entry["id"] = (JsonNode?)"sample:crate-001";

        Assert.That(SchemaFit.ReasonTheSchemaRefuses(DefSchema.Of(registry, CrateType), entry) is null,
            Is.EqualTo(accepted));
    }

    [TestCase("modifiers", TestName = "a modifier")]
    [TestCase("effects", TestName = "an effect")]
    public void Of_AModifierOrAnEffect_IsTheRecordItIsWithItsRuleFieldsAsText(string field)
    {
        var complete = Schemas.WhenItNamesNoParent(DeclaringARuled())!;
        var modifier = Schemas.ItemsOf(Schemas.FieldOf(complete, field));

        Assert.Multiple(() =>
        {
            Assert.That(Schemas.FieldNamesOf(modifier), Is.EqualTo(TheFieldsOfAModifier));
            Assert.That(Schemas.RequiredOf(modifier), Is.EqualTo(TheRequiredFieldsOfAModifier),
                "the gate is the one part a def file may leave out");
            Assert.That((string?)Schemas.FieldOf(modifier, "value")["type"], Is.EqualTo("string"),
                "a rule is text here, whatever the rule says");
            Assert.That((string?)Schemas.FieldOf(modifier, "when")["type"], Is.EqualTo("string"));
        });
    }

    [Test]
    public void Of_AListOfRules_IsAnArrayOfText()
    {
        var amounts = Schemas.FieldOf(DeclaringARuled(), "amounts");

        Assert.That((string?)Schemas.ItemsOf(amounts)["type"], Is.EqualTo("string"));
    }

    [Test]
    public void Of_ADefTypesOwnObject_RefusesAFieldNobodyDeclared()
    {
        Assert.That(Schemas.RefusesUnknownFields(DeclaringADefOf("sample:thing")), Is.True);
    }

    [Test]
    public void Of_ARecordNestedInADef_RefusesAFieldNobodyDeclared()
    {
        var measure = Schemas.FieldOf(DeclaringADefOf("sample:thing"), "measure");

        Assert.That(Schemas.RefusesUnknownFields(measure), Is.True);
    }

    [Test]
    public void Of_ARecordInsideAList_RefusesAFieldNobodyDeclared()
    {
        var measure = Schemas.ItemsOf(Schemas.FieldOf(DeclaringADefOf("sample:group"), "measures"));

        Assert.That(Schemas.RefusesUnknownFields(measure), Is.True);
    }

    [Test]
    public void Of_ARecordInsideARecord_RefusesAFieldNobodyDeclared()
    {
        var shelf = Schemas.FieldOf(DeclaringACrate(), "shelf");

        Assert.Multiple(() =>
        {
            Assert.That(Schemas.RefusesUnknownFields(shelf), Is.True);
            Assert.That(Schemas.RefusesUnknownFields(Schemas.FieldOf(shelf, "part")), Is.True);
        });
    }

    [Test]
    public void Of_AListField_HoldsNoMoreItemsThanTheLoaderBinds()
    {
        var steps = Schemas.FieldOf(DeclaringADefOf("sample:thing"), "steps");

        Assert.That((int?)steps["maxItems"], Is.EqualTo(DefSet.MaxListLength));
    }

    [TestCase("label", TestName = "a text field")]
    [TestCase("output", TestName = "a rule field, which is text")]
    public void Of_ATextField_HoldsNoMoreCharactersThanTheLoadersByteLimit(string field)
    {
        var text = Schemas.FieldOf(DeclaringADefOf("sample:thing"), field);

        // The loader counts the bytes a file wrote (DefSet.MaxTextBytes) and a validator counts characters,
        // and a character is never fewer than one byte, so no text the loader accepts is refused here.
        Assert.That((int?)text["maxLength"], Is.EqualTo(DefSet.MaxTextBytes));
    }

    [Test]
    public void Of_AListsItemsAndANestedRecordsFields_CarryTheSameLimitsAsADefsOwn()
    {
        var labels = Schemas.ItemsOf(Schemas.FieldOf(DeclaringADefOf("sample:group"), "labels"));
        var label = Schemas.FieldOf(Schemas.FieldOf(DeclaringACrate(), "shelf"), "label");

        Assert.Multiple(() =>
        {
            Assert.That((int?)labels["maxLength"], Is.EqualTo(DefSet.MaxTextBytes));
            Assert.That((int?)label["maxLength"], Is.EqualTo(DefSet.MaxTextBytes));
        });
    }

    // The form an entry takes to declare a def whole, which is the one that states the def type's fields as
    // its own members; what the other four forms do with them is DefSchemaOperationTests.
    private static JsonObject DeclaringADefOf(string typeId)
    {
        var registry = new DefTypeRegistry();
        SampleBasePack.BasePack.Register(registry);
        return Schemas.Declaring(DefSchema.Of(registry, new NamespacedId(typeId)));
    }

    private static JsonObject DeclaringACrate()
    {
        var registry = new DefTypeRegistry();
        registry.Add<CrateDef>(CrateType, ThingDefs.Default);
        return Schemas.Declaring(DefSchema.Of(registry, CrateType));
    }

    private static JsonObject DeclaringARuled() => Schemas.Declaring(DefSchema.Of(Rules.Registered(), Rules.Type));
}
