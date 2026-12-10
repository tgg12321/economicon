// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// What the loader reads off every entry of a def file, whatever def type the entry turns out to be: the
/// type it names, the ID it claims and the def it inherits from. These names are the reserved ones
/// (<see cref="ReservedFieldNames"/>), so no def type can declare a field under any of them and nothing
/// here can be confused with a field of the def itself.
/// </summary>
public sealed partial class DefSet
{
    /// <summary>
    /// The def type a def names, or null when it has none the load can bind a def to. The bytes the file
    /// wrote are matched against the registered type IDs first, so a def of a def type the load knows costs
    /// neither a string nor an ID of its own (progress.md, T10); anything else goes the long way, where a
    /// name that is not an ID at all and an ID nobody registered are told apart.
    /// </summary>
    private static NamespacedId? TypeOf(
        ContentValue written, DefBinder binder, ImmutableArray<ContentError>.Builder faults)
    {
        var named = Named(written, ReservedFieldNames.TypeInBytes);
        if (named.Kind == ContentValueKind.Member
            && named.Child(0) is { Kind: ContentValueKind.Text } text
            && binder.TryTypeNamed(text.RawText, out var known))
        {
            return known;
        }

        // Not a type this load can bind a def to. NamedBy says what is wrong with the field itself, and
        // what it accepts is a well-formed ID, so what is left here is an ID nobody registered.
        if (NamedBy(written, ReservedFieldNames.TypeInBytes, ReservedFieldNames.Type, [], faults)
            is not { } typeId)
        {
            return null;
        }

        if (binder.Knows(typeId))
        {
            return typeId;
        }

        faults.Add(Fault(
            ContentErrorKind.UnknownDefType,
            named.Child(0).Where,
            $"no def type '{typeId}' is registered, so nothing says what fields a def of it has",
            [typeId.ToString()]));
        return null;
    }

    /// <summary>
    /// The ID a def writes in one of the two fields the loader reads off every def, or null when it is not
    /// there or is not an ID.
    /// </summary>
    private static NamespacedId? NamedBy(
        ContentValue written,
        ReadOnlySpan<byte> fieldInBytes,
        string field,
        ImmutableArray<string> ids,
        ImmutableArray<ContentError>.Builder faults)
    {
        var member = Named(written, fieldInBytes);
        if (member.Kind != ContentValueKind.Member)
        {
            faults.Add(Fault(ContentErrorKind.MissingField, written.Where,
                $"every def says what it is in a '{field}' field, and this one has none", [.. ids, field]));
            return null;
        }

        var value = member.Child(0);
        if (value.Kind != ContentValueKind.Text)
        {
            faults.Add(Fault(ContentErrorKind.WrongFieldType, value.Where,
                $"the '{field}' of a def is text of the form 'pack:name'", [.. ids, field]));
            return null;
        }

        var text = value.Text;
        if (NamespacedId.ReasonItIsNotAnId(text) is { } reason)
        {
            faults.Add(Fault(ContentErrorKind.WrongFieldType, value.Where,
                $"'{text}' is not a name of the form 'pack:name': {reason}", [.. ids, field]));
            return null;
        }

        return new NamespacedId(text);
    }

    // By the file's own bytes: every def is scanned for both of the loader's fields, so a string per
    // member name scanned is tens of thousands of strings a load (progress.md, T10).
    private static ContentValue Named(ContentValue written, ReadOnlySpan<byte> field)
    {
        for (var at = 0; at < written.ChildCount; at++)
        {
            var member = written.Child(at);
            if (member.RawText.SequenceEqual(field))
            {
                return member;
            }
        }

        return default;
    }

    private static ContentError Fault(
        ContentErrorKind kind, ContentLocation where, string message, ImmutableArray<string> ids) =>
        new(kind, ContentStage.Binding, where, message) { Ids = ids };
}
