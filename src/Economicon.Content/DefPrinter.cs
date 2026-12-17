// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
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

        var read = DefWalk.FieldsOf(
            RecordOf(def.TypeId, defTypes),
            def.Value,
            defTypes.Reading(),
            (path, _) => NameOfTarget(def, path));
        var printed = ImmutableArray.CreateBuilder<PrintedDefField>(read.Length);
        foreach (var field in read)
        {
            // A field whose value has no place of its own is printed at the def's own: the binder records a
            // place for every value a file wrote, so this is the merged tree's case, where a value came from
            // a parent def rather than from a line of this def (m3-inheritance-patching).
            printed.Add(new PrintedDefField(
                field.Path,
                field.Kind,
                field.Value,
                def.WhereOf(field.Path) ?? def.Where,
                field.Reference));
        }

        return printed.MoveToImmutable();
    }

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
}
