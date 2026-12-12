// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// The guard that holds the schema to the loader: for every def type of a registry holding the sample base
/// pack's two and the mod's one, the schema's fields, their kinds and its required list are compared against
/// the registry's own reading of the record, so a field the loader gains or loses without the schema
/// following it fails here (design section 7). The form compared is the one that declares a def whole, where
/// the fields are the entry's own members; a def that names a parent is required to write none of them, so
/// the comparison takes the required list of the choice that names no parent.
/// </summary>
public class DefSchemaRegistryTests
{
    /// <summary>Every def type a registry of the sample pack and the mod knows, in registration order.</summary>
    private static IEnumerable<NamespacedId> EveryDefType() => Registered().DefTypes.Select(type => type.TypeId);

    [TestCaseSource(nameof(EveryDefType))]
    public void Of_ADefTypeTheRegistryKnows_StatesTheFieldsTheRegistryReadsOffTheRecord(NamespacedId typeId)
    {
        var registry = Registered();
        var schema = Schemas.Declaring(DefSchema.Of(registry, typeId));
        var fields = registry.Reading().GetTypeInfo(registry.RecordOf(typeId)!).Properties;

        Assert.That(Schemas.OwnFieldNamesOf(schema), Is.EqualTo(fields.Select(field => field.Name)));
    }

    [TestCaseSource(nameof(EveryDefType))]
    public void Of_ADefTypeTheRegistryKnows_StatesTheKindTheRegistryReadsForEachField(NamespacedId typeId)
    {
        var registry = Registered();
        var schema = Schemas.Declaring(DefSchema.Of(registry, typeId));
        var options = registry.Reading();
        var fields = options.GetTypeInfo(registry.RecordOf(typeId)!).Properties;

        Assert.That(
            fields.Select(field => (field.Name, Schemas.KindOf(schema, field.Name))),
            Is.EqualTo(fields.Select(field =>
                (field.Name, AsJsonSchemaCallsIt(DefFieldType.Of(field.PropertyType, options).Kind)))));
    }

    [TestCaseSource(nameof(EveryDefType))]
    public void Of_ADefTypeTheRegistryKnows_RequiresTheFieldsTheRegistryCallsRequiredAndTheLoadersTwo(
        NamespacedId typeId)
    {
        var registry = Registered();
        var schema = Schemas.Declaring(DefSchema.Of(registry, typeId));
        var fields = registry.Reading().GetTypeInfo(registry.RecordOf(typeId)!).Properties;

        Assert.That(
            Schemas.RequiredWithoutAParentOf(schema),
            Is.EqualTo(new[] { ReservedFieldNames.Type, ReservedFieldNames.Id }
                .Concat(fields.Where(field => field.IsRequired).Select(field => field.Name))));
    }

    // What a field of each kind the registry reads is called in a schema. The one place the two languages are
    // tied together, which is what makes the comparison above a comparison and not a restatement.
    private static string? AsJsonSchemaCallsIt(DefFieldKind kind) => kind switch
    {
        DefFieldKind.Whole => "integer",
        DefFieldKind.Step => "number",
        DefFieldKind.Truth => "boolean",
        DefFieldKind.Text or DefFieldKind.Rule or DefFieldKind.Reference => "string",
        DefFieldKind.List => "array",
        DefFieldKind.Record or DefFieldKind.Modifier or DefFieldKind.Effect => "object",
        _ => null,
    };

    // The sample base pack's def types and the mod's, each through the one public call a pack registers
    // through: no schema code of theirs, and none of the engine's that names them (goal.md, "A mod can use it").
    private static DefTypeRegistry Registered()
    {
        var registry = new DefTypeRegistry();
        SampleBasePack.BasePack.Register(registry);
        TestMod.WidgetPack.Register(registry);
        return registry;
    }
}
