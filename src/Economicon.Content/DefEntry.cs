// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// One entry of a def file as the loader read it: the type and ID it names, what it does to the defs the
/// packs before it left, the record of fields that is about, where the entry itself is written, the def it
/// names as its parent if it names one, where its def belongs in the result, and the record it bound to if
/// one file holds it whole. Kept until every pack has been read, because the operations apply in load order
/// and a def is resolved against defs of packs read after its own.
/// </summary>
/// <remarks>
/// <c>Slot</c> is where this entry's def goes, so the result stays in the order the packs were read whether
/// a def bound as its file wrote it or only once what a later pack changed and its parent chain were
/// resolved. An entry that declares no def of its own - a patch or a remove - has none, and carries -1.
/// <para>
/// <c>Whole</c> is the record a def that inherits nothing already bound to in the binding stage. It stands
/// unless a later pack's operation merges something over it, which is what spares a pack of twenty thousand
/// defs a second walk over every one of them.
/// </para>
/// </remarks>
internal readonly record struct DefEntry(
    DefIdentity Identity,
    DefOperation Operation,
    ReadOnlyMemory<byte> Source,
    int Line,
    int Column,
    DefParent? Parent,
    int Slot)
{
    public NamespacedId TypeId => Identity.TypeId;
    public NamespacedId Id => Identity.Id;
    public CheckedDef? Whole => Identity as CheckedDef;
    public DefBody Body => new(Source, Identity.Where);

    // An explicit operation starts before its body, always in the same file.
    public ContentLocation Where => new(Identity.Where.Pack, Identity.Where.Path, Line, Column);
}
