// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections;
using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// Walks one def's record and reads out every field it holds, in the order its def type declares them. A
/// list and a nested record are read out as well as their parts, so a field a def file wrote keeps its own
/// place whether or not it holds a value of its own.
/// </summary>
/// <remarks>
/// The declaration order and not the order a file wrote its fields, so two defs of one def type read alike
/// and a def whose fields come from more than one file - a merged tree - reads in an order no file decides.
/// </remarks>
internal static class DefWalk
{
    /// <summary>
    /// Every field of <paramref name="value"/>, the def record under <paramref name="record"/>.
    /// </summary>
    /// <param name="record">The record type of the def's own def type, which says what its fields are.</param>
    /// <param name="value">The def record itself.</param>
    /// <param name="options">The reading options of the def types that bound it.</param>
    /// <param name="nameOfTarget">
    /// What to call the target of a reference field, given the field's path and what it points at. A load
    /// knows the <c>pack:name</c> its file wrote; a database knows the one its slot holds.
    /// </param>
    public static ImmutableArray<DefField> FieldsOf(
        Type record,
        object value,
        JsonSerializerOptions options,
        Func<string, ContentRef, string> nameOfTarget)
    {
        var read = ImmutableArray.CreateBuilder<DefField>();
        OfRecord(read, options, options.GetTypeInfo(record), value, string.Empty, nameOfTarget);
        return read.DrainToImmutable();
    }

    private static void OfRecord(
        ImmutableArray<DefField>.Builder read,
        JsonSerializerOptions options,
        JsonTypeInfo record,
        object holder,
        string path,
        Func<string, ContentRef, string> nameOfTarget)
    {
        foreach (var property in record.Properties)
        {
            // A field with nothing in it is a field the file left out: the binder refuses a null value, and
            // the registry refuses a def type whose optional field could not be null (DefTypeRegistry).
            if (property.Get!(holder) is not { } value)
            {
                continue;
            }

            var at = path.Length == 0 ? property.Name : $"{path}.{property.Name}";
            var field = DefFieldType.Of(property.PropertyType, options);
            if (field.Kind == DefFieldKind.List)
            {
                OfList(read, options, field.Element!, value, at, nameOfTarget);
                continue;
            }

            OfValue(read, options, property.PropertyType, field.Kind, value, at, nameOfTarget);
        }
    }

    private static void OfList(
        ImmutableArray<DefField>.Builder read,
        JsonSerializerOptions options,
        Type element,
        object written,
        string path,
        Func<string, ContentRef, string> nameOfTarget)
    {
        // Read out before the list itself is, because what a list holds is how many items it has, and a
        // list says so before its items follow.
        var items = new List<object?>();
        foreach (var item in (IEnumerable)written)
        {
            items.Add(item);
        }

        read.Add(new DefField(path, "list", items.Count.ToString(CultureInfo.InvariantCulture), ContentRef.None));
        var holds = DefFieldType.Of(element, options).Kind;
        for (var at = 0; at < items.Count; at++)
        {
            if (items[at] is { } item)
            {
                OfValue(read, options, element, holds, item,
                    FormattableString.Invariant($"{path}[{at}]"), nameOfTarget);
            }
        }
    }

    private static void OfValue(
        ImmutableArray<DefField>.Builder read,
        JsonSerializerOptions options,
        Type held,
        DefFieldKind kind,
        object value,
        string path,
        Func<string, ContentRef, string> nameOfTarget)
    {
        var reference = kind == DefFieldKind.Reference ? (ContentRef)value : ContentRef.None;
        read.Add(new DefField(path, NameOf(kind), TextOf(kind, value, path, reference, nameOfTarget), reference));
        if (kind is DefFieldKind.Record or DefFieldKind.Modifier or DefFieldKind.Effect)
        {
            OfRecord(read, options, options.GetTypeInfo(held), value, path, nameOfTarget);
        }
    }

    /// <summary>
    /// The value as text, culture-invariant throughout, so a def reads the same on every machine
    /// (.claude/rules/determinism.md). A record reads as nothing of its own: its parts follow under their
    /// own paths.
    /// </summary>
    private static string TextOf(
        DefFieldKind kind,
        object value,
        string path,
        ContentRef reference,
        Func<string, ContentRef, string> nameOfTarget)
    {
        return kind switch
        {
            DefFieldKind.Whole => ((long)value).ToString(CultureInfo.InvariantCulture),
            DefFieldKind.Step => ((Fixed64)value).ToString(),
            DefFieldKind.Truth => (bool)value ? "true" : "false",
            DefFieldKind.Text => (string)value,
            DefFieldKind.Reference => nameOfTarget(path, reference),
            DefFieldKind.Rule => ((WrittenRule)value).Text,
            _ => string.Empty,
        };
    }

    /// <summary>The word a kind of field is read out under, which a tool reading a def matches on.</summary>
    private static string NameOf(DefFieldKind kind) => kind switch
    {
        DefFieldKind.Whole => "whole",
        DefFieldKind.Step => "step",
        DefFieldKind.Truth => "truth",
        DefFieldKind.Text => "text",
        DefFieldKind.Reference => "reference",
        DefFieldKind.Rule => "rule",
        DefFieldKind.Modifier => "modifier",
        DefFieldKind.Effect => "effect",
        _ => "record",
    };
}
