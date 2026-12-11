// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using CsCheck;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// The schema of a def type, which a modder's editor reads to suggest and check the fields of a def file as
/// they are typed. It is built from the registry and the one reading of a field the loader itself binds
/// through, so the schema and the loader cannot disagree about what a def file may hold (design section 7).
/// </summary>
public class DefSchemaTests
{
    private static readonly NamespacedId ValueType = new("sample:value");

    // The texts the ID rule is asked about: short ones from the characters that decide it, and ones either
    // side of the length limit, so a rule the schema states differently is found whichever part differs.
    private const string WhatAnIdIsWrittenFrom = "abz09_-.:A \n";

    private static readonly Gen<string> Texts = Gen.Frequency(
        (8, Gen.Char[WhatAnIdIsWrittenFrom].Array[0, 12].Select(static characters => new string(characters))),
        (1, Gen.Int[126, 131].Select(static length => new string('a', length - 2) + ":b")));

    // Microseconds a case, so a thousand stays well inside the fast tier's second.
    private const int Cases = 1_000;

    [Test]
    public void Of_ADefTypeTheRegistryKnows_StatesItsTypeIdAsAConstant()
    {
        var schema = SchemaOfValueDef();

        Assert.That((string?)FieldOf(schema, "type")["const"], Is.EqualTo("sample:value"));
    }

    [Test]
    public void Of_ADefType_StatesEveryFieldTheRegistryReadsAndNoOther()
    {
        var schema = SchemaOfValueDef();

        Assert.That(FieldNamesOf(schema), Is.EqualTo(TheFieldNamesTheRegistryReads()));
    }

    [Test]
    public void Of_TheIdField_IsTextUnderThePackNameRuleAndItsLengthLimit()
    {
        var id = FieldOf(SchemaOfValueDef(), "id");

        Assert.That((string?)id["type"], Is.EqualTo("string"));
        Assert.That((int)id["maxLength"]!, Is.EqualTo(NamespacedId.MaxLength));
    }

    [TestCase("sample:thing-001", true, TestName = "an ID the rule allows")]
    [TestCase("sample.base:a_thing.2", true, TestName = "every character the rule allows")]
    [TestCase("samplething", false, TestName = "no colon")]
    [TestCase("Sample:thing", false, TestName = "a character the rule forbids")]
    [TestCase("sample:thing:more", false, TestName = "two colons")]
    public void Of_TheIdField_AdmitsTheTextsTheIdRuleAdmits(string text, bool admitted)
    {
        var id = FieldOf(SchemaOfValueDef(), "id");

        Assert.That(AdmitsText(id, text), Is.EqualTo(admitted));
    }

    [Test]
    public void Of_TheIdField_AdmitsAnIdOfTheFullLengthAndNothingPastIt()
    {
        var id = FieldOf(SchemaOfValueDef(), "id");

        Assert.That(AdmitsText(id, AnIdOf(NamespacedId.MaxLength)), Is.True);
        Assert.That(AdmitsText(id, AnIdOf(NamespacedId.MaxLength + 1)), Is.False);
    }

    [Test]
    public void Of_TheIdField_AdmitsAnyTextExactlyWhenTheIdRuleDoes()
    {
        var id = FieldOf(SchemaOfValueDef(), "id");

        var allowed = 0;

        Check.Sample(Texts, text => allowed += OneText(id, text), iter: Cases, threads: 1);

        // A generator that stopped drawing a text the rule allows would compare two refusals every case and
        // still pass. Measured at 77 of 1,000 draws.
        Assert.That(allowed, Is.AtLeast(20), "the draw must reach texts the ID rule allows");
    }

    // One drawn text, and whether the ID rule allowed it: the schema's statement of the rule and the rule
    // itself have to agree about every text, in both directions.
    private static int OneText(JsonObject id, string text)
    {
        var allowed = NamespacedId.ReasonItIsNotAnId(text) is null;

        Assert.That(AdmitsText(id, text), Is.EqualTo(allowed),
            $"the schema and the ID rule disagree about '{text}'");
        return allowed ? 1 : 0;
    }

    [Test]
    public void Of_AWholeNumberField_IsAnIntegerBetweenTheBoundsALongHolds()
    {
        var count = FieldOf(SchemaOfValueDef(), "count");

        Assert.That((string?)count["type"], Is.EqualTo("integer"));
        Assert.That(AdmitsNumber(count, "-9223372036854775808"), Is.True);
        Assert.That(AdmitsNumber(count, "9223372036854775807"), Is.True);
        Assert.That(AdmitsNumber(count, "-9223372036854775809"), Is.False);
        Assert.That(AdmitsNumber(count, "9223372036854775808"), Is.False);
    }

    [Test]
    public void Of_AFixed64Field_IsANumberBetweenTheBoundsAFixed64Holds()
    {
        var rate = FieldOf(SchemaOfValueDef(), "rate");

        Assert.That((string?)rate["type"], Is.EqualTo("number"));
        Assert.That(ReadBack(rate, "minimum"), Is.EqualTo(Fixed64.MinValue));
        Assert.That(ReadBack(rate, "maximum"), Is.EqualTo(Fixed64.MaxValue));
        Assert.That(AdmitsNumber(rate, "-2147483649"), Is.False);
        Assert.That(AdmitsNumber(rate, "2147483648"), Is.False);
    }

    [Test]
    public void Of_ATrueOrFalseField_IsABoolean()
    {
        var enabled = FieldOf(SchemaOfValueDef(), "enabled");

        Assert.That((string?)enabled["type"], Is.EqualTo("boolean"));
    }

    [Test]
    public void Of_ATextField_IsAStringUnderNoFurtherRule()
    {
        var label = FieldOf(SchemaOfValueDef(), "label");

        Assert.That((string?)label["type"], Is.EqualTo("string"));
        Assert.That(label["pattern"], Is.Null);
    }

    [Test]
    public void Of_AReferenceField_IsTextUnderThePackNameRule()
    {
        var needs = FieldOf(SchemaOfValueDef(), "needs");

        Assert.That((string?)needs["type"], Is.EqualTo("string"));
        Assert.That((int)needs["maxLength"]!, Is.EqualTo(NamespacedId.MaxLength));
        Assert.That(AdmitsText(needs, "sample:thing-002"), Is.True);
        Assert.That(AdmitsText(needs, "nocolon"), Is.False);
    }

    [Test]
    public void Of_ARuleField_IsAStringWithNoRuleSyntaxStated()
    {
        var output = FieldOf(SchemaOfValueDef(), "output");

        Assert.That((string?)output["type"], Is.EqualTo("string"));
        Assert.That(output["pattern"], Is.Null);
    }

    [Test]
    public void Of_ARequiredFieldAndAnOptionalOne_RequiresOnlyTheRequiredOne()
    {
        var schema = SchemaOfValueDef();

        Assert.That(RequiredOf(schema), Does.Contain("count"));
        Assert.That(RequiredOf(schema), Does.Not.Contain("note"));
    }

    [Test]
    public void Of_ADefTypeWhoseFieldsTheLoaderReadsItself_RequiresBothOfThem()
    {
        var schema = SchemaOfValueDef();

        Assert.That(RequiredOf(schema), Does.Contain("type"));
        Assert.That(RequiredOf(schema), Does.Contain("id"));
    }

    [Test]
    public void Of_AnOptionalField_StatesItsKindAndAcceptsNullNowhere()
    {
        var schema = SchemaOfValueDef();

        Assert.That((string?)FieldOf(schema, "note")["type"], Is.EqualTo("string"));
        Assert.That(schema.ToJsonString(), Does.Not.Contain("null"));
    }

    [Test]
    public void Of_AFieldOfTwoWords_IsNamedTheCamelCaseADefFileWrites()
    {
        var schema = SchemaOfValueDef();

        Assert.That(FieldNamesOf(schema), Does.Contain("madeIn"));
        Assert.That(FieldNamesOf(schema), Does.Not.Contain("MadeIn"));
        Assert.That(FieldNamesOf(schema), Does.Not.Contain("made_in"));
    }

    [Test]
    public void Of_ATypeIdNobodyRegistered_ThrowsNamingIt()
    {
        var registry = Registered();

        Assert.That(() => DefSchema.Of(registry, new NamespacedId("sample:nothing")),
            Throws.ArgumentException.With.Message.Contains("sample:nothing"));
    }

    [Test]
    public void Of_ADefTypeHoldingAList_SaysWhichFieldItCannotStateYet()
    {
        var registry = Things.Registered();

        Assert.That(() => DefSchema.Of(registry, Things.Type),
            Throws.TypeOf<NotSupportedException>().With.Message.Contains("steps"));
    }

    private static DefTypeRegistry Registered()
    {
        var registry = new DefTypeRegistry();
        registry.Add<ValueDef>(ValueType, ThingDefs.Default);
        return registry;
    }

    private static JsonObject SchemaOfValueDef() => DefSchema.Of(Registered(), ValueType);

    private static JsonObject FieldOf(JsonObject schema, string name) => schema["properties"]![name]!.AsObject();

    private static string[] RequiredOf(JsonObject schema)
        => [.. schema["required"]!.AsArray().Select(static name => ((string?)name)!)];

    // Every field the schema states that the loader does not read off a def itself: the def type's own.
    private static string[] FieldNamesOf(JsonObject schema)
        => [.. schema["properties"]!.AsObject().Select(static field => field.Key)
            .Where(static name => !ReservedFieldNames.Includes(name))];

    // The names the loader itself binds through, read off the same metadata and the same options the registry
    // hands the binder, so the schema is compared against its own source and not against a list written here.
    private static string[] TheFieldNamesTheRegistryReads()
        => [.. DefTypeRegistry.ReadWith(ThingDefs.Default).GetTypeInfo(typeof(ValueDef))
            .Properties.Select(static field => field.Name)];

    private static string AnIdOf(int length) => new string('a', length - 2) + ":b";

    // What an editor's validator makes of "pattern" and "maxLength". The pattern is matched the way ECMA-262
    // matches it, where "$" is the end of the text: .NET's "$" also matches before a final newline, which
    // would call a text with one at the end an ID when no editor reading the schema would.
    private static bool AdmitsText(JsonObject field, string text)
    {
        if (text.Length > (int)field["maxLength"]!)
        {
            return false;
        }

        var match = Regex.Match(
            text, (string?)field["pattern"] ?? string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1));
        return match.Success && match.Index == 0 && match.Length == text.Length;
    }

    // The comparison a validator makes for "minimum" and "maximum", in decimal so that a long's nineteen
    // digits and a Fixed64's twenty are compared exactly rather than through a double.
    private static bool AdmitsNumber(JsonObject field, string number)
    {
        var value = decimal.Parse(number, CultureInfo.InvariantCulture);
        return value >= Bound(field, "minimum") && value <= Bound(field, "maximum");
    }

    private static decimal Bound(JsonObject field, string keyword)
        => decimal.Parse(field[keyword]!.ToJsonString(), CultureInfo.InvariantCulture);

    // A bound read back through the reader the loader itself binds a field through: the text the schema
    // states is the value the engine holds, and not a number rounded on the way into the schema.
    private static Fixed64 ReadBack(JsonObject field, string keyword)
    {
        Assert.That(
            NumberText.TryParseFixed64(field[keyword]!.ToJsonString(), out var value, out var fault), Is.True,
            $"the schema's {keyword} is not a number the loader reads: {NumberText.SaidPlainly(fault)}");
        return value;
    }
}
