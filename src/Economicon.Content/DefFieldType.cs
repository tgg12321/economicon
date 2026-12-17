// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// What a def type's field holds, read from its C# type. The registry and the binder both go through this, so
/// a field the registry accepts is a field the binder can bind and the two can never disagree about a kind.
/// </summary>
internal readonly record struct DefFieldType(DefFieldKind Kind, Type? Element)
{
    /// <summary>The kind of field a C# type is, and for a list the C# type of its items.</summary>
    public static DefFieldType Of(Type fieldType, JsonSerializerOptions options)
    {
        if (KindOfOneValue(fieldType) is { } kind)
        {
            return new DefFieldType(kind, null);
        }

        // Anything else is a list or a nested record only if the compiler wrote metadata for it, which is
        // what tells a record apart from a type System.Text.Json merely knows how to read.
        if (!options.TryGetTypeInfo(fieldType, out var info))
        {
            return new DefFieldType(DefFieldKind.Unsupported, null);
        }

        if (info.Kind == JsonTypeInfoKind.Enumerable && info.ElementType is not null
            && IsOrderedList(fieldType))
        {
            return new DefFieldType(DefFieldKind.List, info.ElementType);
        }

        return info.Kind == JsonTypeInfoKind.Object
            ? new DefFieldType(DefFieldKind.Record, null)
            : new DefFieldType(DefFieldKind.Unsupported, null);
    }

    // The binder deserializes these interfaces as List<T>. Other enumerable types may reorder or remove
    // written items, so accepting them would let a def's fingerprint depend on collection behavior.
    private static bool IsOrderedList(Type fieldType)
    {
        if (fieldType.IsArray)
        {
            return fieldType.GetArrayRank() == 1;
        }

        if (!fieldType.IsGenericType)
        {
            return false;
        }

        var definition = fieldType.GetGenericTypeDefinition();
        return definition == typeof(List<>) || definition == typeof(IList<>)
            || definition == typeof(IReadOnlyList<>) || definition == typeof(IReadOnlyCollection<>)
            || definition == typeof(IEnumerable<>);
    }

    /// <summary>
    /// The kind of the C# types a def file writes one value of, or null for a list or a nested record, which
    /// are told apart by the metadata the compiler wrote and not by the type alone.
    /// </summary>
    private static DefFieldKind? KindOfOneValue(Type fieldType)
    {
        if (fieldType == typeof(long))
        {
            return DefFieldKind.Whole;
        }

        if (fieldType == typeof(Fixed64))
        {
            return DefFieldKind.Step;
        }

        if (fieldType == typeof(bool))
        {
            return DefFieldKind.Truth;
        }

        if (fieldType == typeof(string))
        {
            return DefFieldKind.Text;
        }

        if (fieldType == typeof(ContentRef))
        {
            return DefFieldKind.Reference;
        }

        if (fieldType == typeof(RuleModifier))
        {
            return DefFieldKind.Modifier;
        }

        return fieldType == typeof(RuleEffect) ? DefFieldKind.Effect : KindOfARule(fieldType);
    }

    // The four kinds of rule, each written as one text value the binder copies across. Which of them a field
    // holds is what says the result its rule must give.
    private static DefFieldKind? KindOfARule(Type fieldType) =>
        fieldType == typeof(StepFormula) || fieldType == typeof(WholeFormula)
            || fieldType == typeof(RuleCondition) || fieldType == typeof(TargetFormula)
            ? DefFieldKind.Rule
            : null;
}
