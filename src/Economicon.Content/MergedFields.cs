// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Content;

/// <summary>
/// The fields of one def, or of one nested record inside it, after one tree was written over another: the one
/// thing inheritance and a patch both do, a child resolved over its parent and a patch body written over the
/// def it names. One entry per field name, each still the member some file wrote, so every value that comes
/// out of a merge names the pack, file, line and column it was written at and nothing is copied
/// (goal.md, "Where each value came from").
/// </summary>
/// <remarks>
/// The rules, chosen in progress.md's decision record for T1: a value is written over by the value written
/// over it, a record that both trees wrote is merged field by field, and a list is replaced whole. A field
/// that is a record in one tree and not in the other is the one pair the rules do not answer, and is
/// refused.
/// <para>
/// Merging a nested record recurses, which is safe because merging never deepens a tree: both trees came
/// through the reader, which refuses anything nested past <see cref="ContentReader.MaxDepth"/>, so the
/// recursion is that many frames deep at the very most whatever an untrusted pack writes. The parent chain
/// is the unbounded one, and it is walked iteratively instead (goal.md, "Rejected").
/// </para>
/// </remarks>
internal sealed class MergedFields
{
    private readonly ImmutableArray<MergedField> _fields;

    private MergedFields(ContentLocation where, ImmutableArray<MergedField> fields)
    {
        Where = where;
        _fields = fields;
    }

    /// <summary>
    /// Where the def or the nested record itself is, which a field missing from the merged form is reported
    /// at. The caller says which of the two trees that is: a resolved child is reported at its own line,
    /// while a patched def is reported at the line of the def that was patched.
    /// </summary>
    public ContentLocation Where { get; }

    /// <summary>How many fields the merged form has.</summary>
    public int Count => _fields.Length;

    /// <summary>One merged field, in the order they are to be read.</summary>
    public MergedField At(int index) => _fields[index];

    /// <summary>
    /// <paramref name="over"/>'s fields written over <paramref name="under"/>'s, or null when the two wrote a
    /// field the rules cannot merge, which is reported to <paramref name="faults"/>.
    /// </summary>
    /// <param name="where">Where the merged def or record itself is (<see cref="Where"/>).</param>
    /// <param name="under">The fields being written over, themselves a file's record or an earlier merge.</param>
    /// <param name="over">
    /// The fields written over them: a def's own fields or a patch body as a file wrote them, or either of
    /// those after an earlier merge of its own.
    /// </param>
    /// <param name="faults">Where a pair the rules do not merge is reported.</param>
    public static MergedFields? Of(
        ContentLocation where, WrittenFields under, WrittenFields over, ICollection<ContentError> faults)
    {
        var before = faults.Count;

        // The fields underneath in their own order, with the overriding tree's new ones after them, so one
        // pack set always merges to one order whatever order the trees were read in.
        var fields = ImmutableArray.CreateBuilder<MergedField>(under.Count + over.Count);
        for (var at = 0; at < under.Count; at++)
        {
            fields.Add(under.At(at));
        }

        for (var at = 0; at < over.Count; at++)
        {
            var field = over.At(at);
            var found = IndexOfFieldNamed(fields, field.Member.RawText);
            if (found < 0)
            {
                fields.Add(field);
                continue;
            }

            fields[found] = Written(fields[found], field, faults);
        }

        // Nothing merged from a pair the rules cannot merge: a half-merged def would bind to a record whose
        // values no file agrees on.
        return faults.Count == before ? new MergedFields(where, fields.DrainToImmutable()) : null;
    }

    /// <summary>One field of the tree underneath with the overriding tree's field written over it.</summary>
    private static MergedField Written(MergedField under, MergedField over, ICollection<ContentError> faults)
    {
        if (IsARecord(under) && IsARecord(over))
        {
            var written = over.Member.Child(0);
            return new MergedField(over.Member, Of(written.Where, Inside(under), Inside(over), faults));
        }

        if (IsARecord(under) || IsARecord(over))
        {
            faults.Add(CannotBeMerged(under, over.Member));
            return under;
        }

        // Everything else is the overriding tree's value with its own place: a value is written over, and a
        // list is replaced whole rather than item by item.
        return over;
    }

    // A merged field is already known to be a record; an unmerged one is one as its file wrote it.
    private static bool IsARecord(MergedField field) =>
        field.Nested is not null || field.Member.Child(0).Kind == ContentValueKind.Record;

    private static WrittenFields Inside(MergedField field) =>
        field.Nested is { } merged ? new WrittenFields(merged) : new WrittenFields(field.Member.Child(0));

    /// <summary>
    /// A record written over something that is not one, or the other way round: field by field is impossible
    /// and writing one over the other would quietly drop everything the other holds, so neither is guessed
    /// at. Both places are named, because a modder has to see the pair to know which to change.
    /// </summary>
    /// <remarks>
    /// No pack can reach this through <see cref="DefSet"/>: a def type fixes whether a field is a record,
    /// and the binding stage judges every tree - a def's own fields, a patch body, a replacing def's -
    /// against it before anything is merged, so a tree that wrote a value where a record belongs is already
    /// a <see cref="ContentErrorKind.WrongFieldType"/> of that stage and the load never resolves. The fuzz
    /// run reached it in none of 12,000 pack sets (progress.md, T7). It is defence for a caller that merges
    /// two trees of different def types, which this one never hands it; <c>MergedFieldsTests</c> holds it
    /// to reporting rather than guessing.
    /// </remarks>
    private static ContentError CannotBeMerged(MergedField under, ContentValue over)
    {
        var name = over.Text;
        return new ContentError(
            ContentErrorKind.WrongFieldType,
            ContentStage.Resolving,
            over.Child(0).Where,
            $"'{name}' is a record here and not where it was written before, or the other way round, so the "
            + "two cannot be merged field by field")
        {
            Also = under.Member.Child(0).Where,
            Ids = [name],
        };
    }

    // By the files' own bytes, as the binder matches a field name: a def has a dozen fields, so a scan of
    // them costs less than the string each name would otherwise become (DefBinding).
    private static int IndexOfFieldNamed(ImmutableArray<MergedField>.Builder fields, ReadOnlySpan<byte> name)
    {
        for (var at = 0; at < fields.Count; at++)
        {
            if (fields[at].Member.RawText.SequenceEqual(name))
            {
                return at;
            }
        }

        return -1;
    }
}
