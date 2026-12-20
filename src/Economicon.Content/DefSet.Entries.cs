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
        if (NamedBy(binder, written, ReservedFieldNames.TypeInBytes, ReservedFieldNames.Type, [], faults)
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
    /// What the entry asks for and the record of fields it is about, or null when its form is one this
    /// engine refuses (progress.md, T1): a def writes no operation field and is its own record of fields,
    /// and each of the four operations writes one field holding a record of the fields it is about.
    /// </summary>
    private static WrittenOperation? OperationOf(
        ContentValue written,
        NamespacedId typeId,
        NamespacedId id,
        ImmutableArray<ContentError>.Builder faults)
    {
        var found = new WrittenOperation(DefOperation.Declare, written);
        for (var at = 0; at < written.ChildCount; at++)
        {
            var member = written.Child(at);
            if (ReservedFieldNames.TheOperationNamed(member.RawText) is not { } named)
            {
                continue;
            }

            if (found.Kind != DefOperation.Declare)
            {
                faults.Add(Fault(ContentErrorKind.WrongFieldType, member.Where,
                    "an entry of a def file does one thing: it is a def, or it writes one of "
                    + $"'{string.Join("', '", ReservedFieldNames.Operations)}' and no other",
                    [typeId.ToString(), id.ToString()]));
                return null;
            }

            found = new WrittenOperation(named, member.Child(0));
        }

        return found.Kind == DefOperation.Declare || TheBodyHolds(found, typeId, id, faults) ? found : null;
    }

    /// <summary>
    /// Whether an operation's field holds what an operation is about: the fields of the def, as a record,
    /// and none of the names the loader reads off the entry itself. A remove is about no field at all.
    /// </summary>
    private static bool TheBodyHolds(
        WrittenOperation operation,
        NamespacedId typeId,
        NamespacedId id,
        ImmutableArray<ContentError>.Builder faults)
    {
        var name = ReservedFieldNames.NameOf(operation.Kind);
        var ids = ImmutableArray.Create(typeId.ToString(), id.ToString(), name);
        var body = operation.Body;
        if (body.Kind != ContentValueKind.Record)
        {
            faults.Add(Fault(ContentErrorKind.WrongFieldType, body.Where,
                $"a '{name}' holds the fields it is about as a record of them, in braces", ids));
            return false;
        }

        if (operation.Kind == DefOperation.Remove && body.ChildCount > 0)
        {
            faults.Add(Fault(ContentErrorKind.WrongFieldType, body.Where,
                $"a '{name}' takes the whole def away, so it holds no fields: write it as empty braces", ids));
            return false;
        }

        for (var at = 0; at < body.ChildCount; at++)
        {
            var member = body.Child(at);
            if (ReservedFieldNames.AreTheLoaders(member.RawText))
            {
                faults.Add(Fault(ContentErrorKind.WrongFieldType, member.Where,
                    $"'{member.Text}' is written on the entry itself and not inside a '{name}', which holds "
                    + "the def's own fields", ids));
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Reports every member of an operation entry that belongs inside the operation's body instead: an entry
    /// that writes an operation carries the names the loader reads off it and that operation, and the def's
    /// own fields live in the body. The def form and the operation form differ by one level of nesting, so
    /// this is the likeliest mistake in the form, and passing the field over would let a pack mean something
    /// its author never saw (progress.md, T11). The mirror of the body's own check in
    /// <see cref="TheBodyHolds"/>, and the same fault kind a field of no def type gets on a def itself, so a
    /// tool matching on <c>unknown-field</c> finds the mistake whichever level it was written at.
    /// </summary>
    private static void NoFieldBesideTheOperation(
        ContentValue written,
        WrittenOperation operation,
        NamespacedId typeId,
        NamespacedId id,
        ImmutableArray<ContentError>.Builder faults)
    {
        var name = ReservedFieldNames.NameOf(operation.Kind);
        for (var at = 0; at < written.ChildCount; at++)
        {
            var member = written.Child(at);
            if (ReservedFieldNames.AreTheLoaders(member.RawText))
            {
                continue;
            }

            faults.Add(Fault(ContentErrorKind.UnknownField, member.Where,
                $"'{member.Text}' is a field of the def, so it goes inside the '{name}' and not beside it",
                [typeId.ToString(), id.ToString(), name]));
        }
    }

    /// <summary>
    /// The ID a def writes in one of the two fields the loader reads off every def, or null when it is not
    /// there or is not an ID.
    /// </summary>
    private static NamespacedId? NamedBy(
        DefBinder binder,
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

        return binder.Share(text);
    }

    /// <summary>
    /// The def a parent field names, or null when the entry may not name one or what the field holds is not
    /// a name at all, both of which are reported: such a def inherits from nothing, and is neither resolved
    /// nor judged as a def that has no parent.
    /// </summary>
    private static DefParent? ParentNamedBy(
        DefBinder binder,
        ContentValue member,
        WrittenOperation operation,
        NamespacedId typeId,
        NamespacedId id,
        ImmutableArray<ContentError>.Builder faults)
    {
        var value = member.Child(0);

        // What a def inherits from is written where the def is declared: a patch changes a def's fields and
        // a remove takes it away, and neither says what kind of thing it is (questions.md, A9).
        if (!operation.Declares)
        {
            faults.Add(Fault(ContentErrorKind.WrongFieldType, value.Where,
                $"a '{ReservedFieldNames.NameOf(operation.Kind)}' entry does not say what a def inherits "
                + $"from: write the '{ReservedFieldNames.Parent}' where the def itself is declared",
                [typeId.ToString(), id.ToString(), ReservedFieldNames.Parent]));
            return null;
        }

        if (value.Kind != ContentValueKind.Text || NamespacedId.ReasonItIsNotAnId(value.Text) is not null)
        {
            faults.Add(Fault(ContentErrorKind.WrongFieldType, value.Where,
                $"the '{ReservedFieldNames.Parent}' of a def names another def of its own type, as text of "
                + "the form 'pack:name'",
                [typeId.ToString(), id.ToString(), ReservedFieldNames.Parent]));
            return null;
        }

        return new DefParent(binder.Share(value.Text), value.Where);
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
