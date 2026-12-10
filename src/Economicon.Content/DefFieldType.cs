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
        if (fieldType == typeof(long))
        {
            return new DefFieldType(DefFieldKind.Whole, null);
        }

        if (fieldType == typeof(Fixed64))
        {
            return new DefFieldType(DefFieldKind.Step, null);
        }

        if (fieldType == typeof(bool))
        {
            return new DefFieldType(DefFieldKind.Truth, null);
        }

        if (fieldType == typeof(string))
        {
            return new DefFieldType(DefFieldKind.Text, null);
        }

        if (fieldType == typeof(NamespacedId))
        {
            return new DefFieldType(DefFieldKind.Reference, null);
        }

        // Anything else is a list or a nested record only if the compiler wrote metadata for it, which is
        // what tells a record apart from a type System.Text.Json merely knows how to read.
        if (!options.TryGetTypeInfo(fieldType, out var info))
        {
            return new DefFieldType(DefFieldKind.Unsupported, null);
        }

        if (info.Kind == JsonTypeInfoKind.Enumerable && info.ElementType is not null)
        {
            return new DefFieldType(DefFieldKind.List, info.ElementType);
        }

        return info.Kind == JsonTypeInfoKind.Object
            ? new DefFieldType(DefFieldKind.Record, null)
            : new DefFieldType(DefFieldKind.Unsupported, null);
    }
}
