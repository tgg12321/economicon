// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// Where the rules of one def type are and which of its fields its rules may read, worked out once for a load
/// from the metadata the compiler wrote. A def type that carries no rule is known to carry none, so a load of
/// 20,000 defs of such a type does no work at all for rules.
/// </summary>
internal sealed class DefRulePlaces
{
    private DefRulePlaces(ImmutableArray<DefRulePlace> rules, ImmutableArray<DefOwnField> own)
    {
        Rules = rules;
        Own = own;
    }

    /// <summary>The fields holding rules, in the order the def type declares them.</summary>
    public ImmutableArray<DefRulePlace> Rules { get; }

    /// <summary>Every field of the def type, as a rule of that def names it with <c>self.</c>.</summary>
    public ImmutableArray<DefOwnField> Own { get; }

    /// <summary>Whether this def type carries any rule at all.</summary>
    public bool Any => !Rules.IsEmpty;

    /// <summary>
    /// The places of a def type. The registry has already refused a rule anywhere but a field of the def or
    /// an item of one of its lists, so only those two are looked for here.
    /// </summary>
    public static DefRulePlaces Of(JsonTypeInfo record, JsonSerializerOptions options)
    {
        var rules = ImmutableArray.CreateBuilder<DefRulePlace>();
        var own = ImmutableArray.CreateBuilder<DefOwnField>();
        foreach (var property in record.Properties)
        {
            var field = DefFieldType.Of(property.PropertyType, options);
            var holds = field.Kind == DefFieldKind.List ? DefFieldType.Of(field.Element!, options) : field;
            if (RuleOf(holds.Kind, field.Kind == DefFieldKind.List ? field.Element! : property.PropertyType)
                is { } rule)
            {
                rules.Add(new DefRulePlace(
                    property.Name, rule.Kind, rule.Result, field.Kind == DefFieldKind.List, property.Get!));
            }

            own.Add(new DefOwnField(property.Name, ReadableAs(field.Kind), property.Get!));
        }

        return new DefRulePlaces(rules.DrainToImmutable(), own.DrainToImmutable());
    }

    /// <summary>The fields of one bound def, as its own rules read them.</summary>
    public RuleDefFields FieldsOf(NamespacedId typeId, NamespacedId id, object def)
    {
        var fields = ImmutableArray.CreateBuilder<RuleDefField>(Own.Length);
        foreach (var field in Own)
        {
            fields.Add(new RuleDefField(
                field.Name, field.Type, field.Type is { } type ? RawOf(type, field.Get(def)) : 0));
        }

        return new RuleDefFields(typeId, id, fields.DrainToImmutable());
    }

    // What kind of rule a field holds, and for a formula the result it must give, which is the kind of
    // formula the def type declared it as.
    private static (RuleFieldKind Kind, RuleValueType Result)? RuleOf(DefFieldKind kind, Type held)
    {
        if (kind == DefFieldKind.Modifier)
        {
            return (RuleFieldKind.Modifier, default);
        }

        if (kind == DefFieldKind.Effect)
        {
            return (RuleFieldKind.Effect, default);
        }

        if (kind != DefFieldKind.Rule)
        {
            return null;
        }

        if (held == typeof(WholeFormula))
        {
            return (RuleFieldKind.Formula, RuleValueType.Whole);
        }

        return held == typeof(RuleCondition)
            ? (RuleFieldKind.Condition, RuleValueType.Bool)
            : (RuleFieldKind.Formula, RuleValueType.Fixed64);
    }

    /// <summary>The type a rule reads a field as, or null for a field no rule can read.</summary>
    private static RuleValueType? ReadableAs(DefFieldKind kind) => kind switch
    {
        DefFieldKind.Whole => RuleValueType.Whole,
        DefFieldKind.Step => RuleValueType.Fixed64,
        DefFieldKind.Truth => RuleValueType.Bool,
        _ => null,
    };

    private static long RawOf(RuleValueType type, object? value) => type switch
    {
        RuleValueType.Whole => (long)value!,
        RuleValueType.Fixed64 => ((Fixed64)value!).Raw,
        _ => (bool)value! ? 1 : 0,
    };
}
