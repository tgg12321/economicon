// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections;
using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// Prints one bound def: every field the def was written with, in the order its def type declares them, each
/// with its value as text and the pack, file and line that value came from. A list and a nested record are
/// printed as well as their parts, so a field a def file wrote keeps its own place whether or not it holds a
/// value of its own.
/// </summary>
/// <remarks>
/// The declaration order and not the order the file wrote its fields, so two defs of one def type print
/// their fields alike and a def whose fields come from more than one file - a merged tree - prints in an
/// order no file decides.
/// </remarks>
public static class DefPrinter
{
    /// <summary>
    /// The fields of <paramref name="def"/>, each with its path, what it holds, its value and its place.
    /// </summary>
    /// <param name="def">The def to print, as a load bound it.</param>
    /// <param name="defTypes">
    /// The def types of the load that bound it, which say what each field of its def type holds.
    /// </param>
    /// <exception cref="ArgumentException">
    /// <paramref name="defTypes"/> has no def type of the def's own: nothing then says what the def's fields
    /// are, so it cannot be printed at all.
    /// </exception>
    public static ImmutableArray<PrintedDefField> FieldsOf(BoundDef def, DefTypeRegistry defTypes)
    {
        ArgumentNullException.ThrowIfNull(def);
        ArgumentNullException.ThrowIfNull(defTypes);

        var options = defTypes.Reading();
        var printed = ImmutableArray.CreateBuilder<PrintedDefField>();
        OfRecord(
            printed, def, options, options.GetTypeInfo(RecordOf(def.TypeId, defTypes)), def.Value,
            string.Empty);
        return printed.DrainToImmutable();
    }

    private static void OfRecord(
        ImmutableArray<PrintedDefField>.Builder printed,
        BoundDef def,
        JsonSerializerOptions options,
        JsonTypeInfo record,
        object holder,
        string path)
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
                OfList(printed, def, options, field.Element!, value, at);
                continue;
            }

            OfValue(printed, def, options, property.PropertyType, field.Kind, value, at);
        }
    }

    private static void OfList(
        ImmutableArray<PrintedDefField>.Builder printed,
        BoundDef def,
        JsonSerializerOptions options,
        Type element,
        object written,
        string path)
    {
        // Read out before the list itself is printed, because what a list holds is how many items it has,
        // and a list says so before its items follow.
        var items = new List<object?>();
        foreach (var item in (IEnumerable)written)
        {
            items.Add(item);
        }

        printed.Add(Field(def, path, "list", items.Count.ToString(CultureInfo.InvariantCulture), ContentRef.None));
        var holds = DefFieldType.Of(element, options).Kind;
        for (var at = 0; at < items.Count; at++)
        {
            if (items[at] is { } item)
            {
                OfValue(printed, def, options, element, holds, item,
                    FormattableString.Invariant($"{path}[{at}]"));
            }
        }
    }

    private static void OfValue(
        ImmutableArray<PrintedDefField>.Builder printed,
        BoundDef def,
        JsonSerializerOptions options,
        Type held,
        DefFieldKind kind,
        object value,
        string path)
    {
        printed.Add(Field(
            def,
            path,
            NameOf(kind),
            TextOf(def, path, kind, value),
            kind == DefFieldKind.Reference ? (ContentRef)value : ContentRef.None));
        if (kind is DefFieldKind.Record or DefFieldKind.Modifier or DefFieldKind.Effect)
        {
            OfRecord(printed, def, options, options.GetTypeInfo(held), value, path);
        }
    }

    // A field whose value has no place of its own is printed at the def's own: the binder records a place
    // for every value a file wrote, so this is the merged tree's case, where a value came from a parent
    // def rather than from a line of this def (m3-inheritance-patching).
    private static PrintedDefField Field(
        BoundDef def, string path, string kind, string value, ContentRef reference) =>
        new(path, kind, value, def.WhereOf(path) ?? def.Where, reference);

    private static Type RecordOf(NamespacedId typeId, DefTypeRegistry defTypes)
    {
        foreach (var (registered, record) in defTypes.DefTypes)
        {
            if (registered.Equals(typeId))
            {
                return record;
            }
        }

        throw new ArgumentException(
            $"No def type '{typeId}' is registered here, so nothing says what fields a def of it has.",
            nameof(defTypes));
    }

    /// <summary>
    /// The <c>pack:name</c> the def file wrote in this reference field, which is what names the target to a
    /// reader and to every mod. The record holds the target's dense ID alone, so the name comes from what the
    /// check recorded beside it; a value that came from a parent def rather than from a line of this def has
    /// none here, and the dense ID stands in for it (m3-inheritance-patching).
    /// </summary>
    private static string NameOfTarget(BoundDef def, string path)
    {
        foreach (var (at, target) in def.References)
        {
            if (string.Equals(at, path, StringComparison.Ordinal))
            {
                return target.ToString();
            }
        }

        return string.Empty;
    }

    /// <summary>
    /// The value as text, culture-invariant throughout, so a printed def reads the same on every machine
    /// (.claude/rules/determinism.md). A record prints nothing of its own: its parts follow under their own
    /// paths.
    /// </summary>
    private static string TextOf(BoundDef def, string path, DefFieldKind kind, object value) => kind switch
    {
        DefFieldKind.Whole => ((long)value).ToString(CultureInfo.InvariantCulture),
        DefFieldKind.Step => ((Fixed64)value).ToString(),
        DefFieldKind.Truth => (bool)value ? "true" : "false",
        DefFieldKind.Text => (string)value,
        DefFieldKind.Reference => NameOfTarget(def, path),
        DefFieldKind.Rule => ((WrittenRule)value).Text,
        _ => string.Empty,
    };

    /// <summary>The word a kind of field is printed under, which a tool reading a printed def matches on.</summary>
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
