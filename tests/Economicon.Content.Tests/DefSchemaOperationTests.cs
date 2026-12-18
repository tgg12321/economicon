// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// What the schema says about the ways a def file entry can be written beside declaring a def whole: the
/// parent it inherits from and the four operations a pack adds, replaces, patches and removes with. Each
/// test states what the loader itself does with that entry (DefSet.Reading and DefSet.Entries), so an
/// editor refuses what a load refuses and accepts what a load accepts (design section 7).
/// </summary>
internal sealed class DefSchemaOperationTests
{
    private static readonly NamespacedId ThingType = new("sample:thing");

    // The def type whose fields are lists, one of them a list of records.
    private static readonly NamespacedId GroupType = new("sample:group");

    private static IEnumerable<DefOperation> EveryOperation() =>
        Enum.GetValues<DefOperation>().Where(static operation => operation is not DefOperation.Declare);

    [Test]
    public void Of_ADefType_StatesOneFormPerWayTheLoaderReadsAnEntry()
    {
        var schema = SampleThing();

        Assert.That(
            Schemas.FormsOf(schema).Count, Is.EqualTo(Enum.GetValues<DefOperation>().Length),
            "a def declared whole and one form for each operation the loader reads");
    }

    [Test]
    public void Of_TheFormDeclaringADef_StatesAParentUnderTheSameRuleAsADefsOwnId()
    {
        var declaring = Schemas.Declaring(SampleThing());

        Assert.That(
            Schemas.FieldOf(declaring, ReservedFieldNames.Parent).ToJsonString(),
            Is.EqualTo(Schemas.FieldOf(declaring, ReservedFieldNames.Id).ToJsonString()),
            "a parent names a def, so it is read under the rule every def ID is read under");
    }

    [Test]
    public void Of_TheFormDeclaringADef_RequiresItsRequiredFieldsOnlyOfADefThatNamesNoParent()
    {
        var declaring = Schemas.Declaring(SampleThing());

        Assert.Multiple(() =>
        {
            Assert.That(Schemas.RequiredOf(declaring), Is.EqualTo(TheLoadersOwnTwo),
                "a def that names a parent leaves every field of its own to it");
            Assert.That(
                Schemas.RequiredOf(Schemas.WhenItNamesNoParent(declaring)!),
                Is.EqualTo(TheRequiredFieldsOfAThing()));
        });
    }

    [TestCase(DefOperation.Add, TestName = "what a pack adds with")]
    [TestCase(DefOperation.Replace, TestName = "what a pack replaces with")]
    public void Of_TheFormOfAnOperationThatDeclaresADef_HoldsItsFieldsInTheOperationAndMayNameAParent(
        DefOperation operation)
    {
        var schema = SampleThing();
        var form = Schemas.FormOf(schema, operation);

        Assert.Multiple(() =>
        {
            Assert.That(
                Schemas.RequiredOf(form),
                Is.EqualTo(TheLoadersOwnTwo.Append(ReservedFieldNames.NameOf(operation))));
            Assert.That(Schemas.FieldNamesOf(form), Does.Contain(ReservedFieldNames.Parent),
                "the loader takes a parent beside every operation that declares a def");
            Assert.That(Schemas.OwnFieldNamesOf(Schemas.BodyOf(schema, operation)),
                Is.EqualTo(TheFieldNamesOfAThing()));
        });
    }

    [TestCase(DefOperation.Add, TestName = "what a pack adds with")]
    [TestCase(DefOperation.Replace, TestName = "what a pack replaces with")]
    public void Of_TheFormOfAnOperationThatDeclaresADef_RequiresEveryFieldOnlyWhenItNamesNoParent(
        DefOperation operation)
    {
        var schema = SampleThing();
        var inheritingNothing = Schemas.WhenItNamesNoParent(Schemas.FormOf(schema, operation))!;
        var body = Schemas.FieldOf(inheritingNothing, ReservedFieldNames.NameOf(operation));

        Assert.That(Schemas.RequiredOf(body), Is.EqualTo(TheRequiredFieldsOfAThing()));
    }

    [Test]
    public void Of_TheFormThatPatches_RequiresNoFieldOfTheDefType()
    {
        var schema = SampleThing();

        Assert.Multiple(() =>
        {
            Assert.That(Schemas.OwnFieldNamesOf(Schemas.BodyOf(schema, DefOperation.Patch)),
                Is.EqualTo(TheFieldNamesOfAThing()), "a patch may write any field of the def type");
            Assert.That(Schemas.RequiredOf(Schemas.BodyOf(schema, DefOperation.Patch)), Is.Empty,
                "and must write none of them, because what it leaves out stays as it was");
        });
    }

    [Test]
    public void Of_TheFormThatRemoves_HoldsABodyOfNoFieldsAtAll()
    {
        var remove = Schemas.FieldOf(
            Schemas.FormOf(SampleThing(), DefOperation.Remove), ReservedFieldNames.NameOf(DefOperation.Remove));

        Assert.That((int?)remove["maxProperties"], Is.Zero, "the loader asks for empty braces and nothing else");
    }

    [TestCase(DefOperation.Patch, TestName = "what a pack patches with")]
    [TestCase(DefOperation.Remove, TestName = "what a pack removes with")]
    public void Of_TheFormOfAnOperationThatDeclaresNoDef_NamesNoParent(DefOperation operation)
    {
        var form = Schemas.FormOf(SampleThing(), operation);

        Assert.That(Schemas.FieldNamesOf(form), Does.Not.Contain(ReservedFieldNames.Parent),
            "the loader refuses a parent beside an operation that declares no def");
    }

    [TestCaseSource(nameof(EveryOperation))]
    public void Of_TheFormOfAnOperation_StatesNoFieldOfTheDefTypeBesideIt(DefOperation operation)
    {
        var form = Schemas.FormOf(SampleThing(), operation);

        Assert.That(Schemas.OwnFieldNamesOf(form), Is.Empty,
            "the loader calls a field written beside an operation an unknown field");
    }

    [Test]
    public void Of_EveryFormOfAnEntry_RefusesAMemberNobodyDeclared()
    {
        var schema = SampleThing();

        Assert.That(
            Schemas.FormsOf(schema).Select(form => Schemas.RefusesUnknownFields(form!.AsObject())),
            Is.All.True);
    }

    [Test]
    public void Of_ADefThatLeavesItsRequiredFieldsToItsParent_IsAccepted()
    {
        var heir = WrittenEntries.In(SampleBasePack.BasePack.Folder, "defs/variants.json", "sample:thing-heir");

        Assert.That(SchemaFit.ReasonTheSchemaRefuses(SampleThing(), heir), Is.Null);
    }

    [TestCase("""{"type":"sample:thing","id":"sample:thing-001","patch":{"measure":{"limit":9}}}""")]
    [TestCase("""{"type":"sample:thing","id":"sample:child","parent":"sample:thing-001","measure":{"limit":9}}""")]
    [TestCase("""{"type":"sample:thing","id":"sample:child","parent":"sample:thing-001","add":{"measure":{"limit":9}}}""")]
    [TestCase("""{"type":"sample:thing","id":"sample:thing-001","parent":"sample:thing-002","replace":{"measure":{"limit":9}}}""")]
    public void Of_ANestedRecordMergedWithExistingFields_IsAcceptedAndLoads(string text)
    {
        var entry = JsonNode.Parse(text)!.AsObject();

        Assert.That(SchemaFit.ReasonTheSchemaRefuses(SampleThing(), entry), Is.Null);

        using var folder = TestFolder.Create();
        var mod = TestPacks.PackAt(folder, "mod", "sample", ("defs/partial.json", $"[{text}]"));
        using var packs = PackSet.Open([SampleBasePack.BasePack.Folder, mod]);
        var defs = DefSet.Of(packs.Lookup, Registered());

        Assert.That(defs.Errors, Is.Empty);
        var id = new NamespacedId((string)entry["id"]!);
        var measure = ((SampleBasePack.ThingDef)defs.Defs.Single(def => def.Id == id).Value).Measure;
        Assert.That(measure.Limit, Is.EqualTo(9));
    }

    // A whole def is checked on every required field, a nested record's too: thing two with no weight.
    [TestCase("""{"type":"sample:thing","id":"sample:thing-002","count":2,"rate":1.5,"enabled":false,"label":"thing two","needs":"sample:thing-001","steps":[],"measure":{"limit":8}}""")]
    [TestCase("""{"type":"sample:thing","id":"sample:thing-002","add":{"count":2,"rate":1.5,"enabled":false,"label":"thing two","needs":"sample:thing-001","steps":[],"measure":{"limit":8}}}""")]
    [TestCase("""{"type":"sample:thing","id":"sample:thing-002","replace":{"count":2,"rate":1.5,"enabled":false,"label":"thing two","needs":"sample:thing-001","steps":[],"measure":{"limit":8}}}""")]
    public void Of_ANestedRecordWithoutAParent_RequiresItsRequiredFields(string text)
    {
        var entry = JsonNode.Parse(text)!.AsObject();

        Assert.That(SchemaFit.ReasonTheSchemaRefuses(SampleThing(), entry), Is.Not.Null);
    }

    // A list is replaced whole rather than item by item (MergedFields.Written), so a record inside one must
    // be written complete even where the entry merges: a measure with no weight. Case U and case V of the
    // adversary's round one, which the schema accepted and the loader refused.
    [TestCase("""{"type":"sample:group","id":"sample:group-001","patch":{"measures":[{"limit":9}]}}""")]
    [TestCase("""{"type":"sample:group","id":"sample:group-heir","parent":"sample:group-001","measures":[{"limit":9}]}""")]
    public void Of_AnIncompleteRecordInsideAList_IsRefusedAndWouldNotLoad(string text)
    {
        var entry = JsonNode.Parse(text)!.AsObject();

        Assert.That(SchemaFit.ReasonTheSchemaRefuses(SampleGroup(), entry), Is.Not.Null);

        using var folder = TestFolder.Create();
        var mod = TestPacks.PackAt(folder, "mod", "sample", ("defs/partial.json", $"[{text}]"));
        using var packs = PackSet.Open([SampleBasePack.BasePack.Folder, mod]);

        Assert.That(DefSet.Of(packs.Lookup, Registered()).Errors, Is.Not.Empty,
            "the loader refuses the same body, which is what the schema has to match");
    }

    // A record inside a list of a def written whole with no parent was always complete; this holds the pair
    // above to the one thing that changed, which is the merging entry.
    [Test]
    public void Of_ACompleteRecordInsideAList_IsAcceptedInAPatch()
    {
        var entry = JsonNode.Parse(
            """{"type":"sample:group","id":"sample:group-001","patch":{"measures":[{"weight":0.5,"limit":9}]}}""")!
            .AsObject();

        Assert.That(SchemaFit.ReasonTheSchemaRefuses(SampleGroup(), entry), Is.Null);
    }

    // The two the loader reads off every entry before it knows what else the entry says.
    private static readonly string[] TheLoadersOwnTwo = [ReservedFieldNames.Type, ReservedFieldNames.Id];

    private static JsonObject SampleThing() => DefSchema.Of(Registered(), ThingType);

    private static JsonObject SampleGroup() => DefSchema.Of(Registered(), GroupType);

    private static DefTypeRegistry Registered()
    {
        var registry = new DefTypeRegistry();
        SamplePackTypes.Register(registry);
        return registry;
    }

    // What a thing's fields are, off the registry's own reading of the record, so the expectations here are
    // compared against the loader's source and not against a list written out beside them.
    private static string[] TheFieldNamesOfAThing()
        => [.. FieldsOfAThing().Select(static field => field.Name)];

    private static string[] TheRequiredFieldsOfAThing()
        => [.. FieldsOfAThing().Where(static field => field.IsRequired).Select(static field => field.Name)];

    private static IEnumerable<System.Text.Json.Serialization.Metadata.JsonPropertyInfo> FieldsOfAThing()
    {
        var registry = Registered();
        return registry.Reading().GetTypeInfo(registry.RecordOf(ThingType)!).Properties;
    }
}
