// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// One def as it stands once every pack has had its say (<see cref="DefOperations"/>): the type and ID it
/// goes by, the fields the pack that declared it wrote with every later pack's patches over them, the def it
/// names as its parent if it names one, where it belongs in the result, and the record it bound to in the
/// binding stage if nothing has been merged over it since.
/// </summary>
internal readonly record struct DeclaredDef(
    DefEntry Entry,
    MergedFields? Patched = null)
{
    public NamespacedId TypeId => Entry.TypeId;
    public NamespacedId Id => Entry.Id;
    public DefBody Fields => Entry.Body;
    public DefParent? Parent => Entry.Parent;
    public int Slot => Entry.Slot;
    public CheckedDef? Whole => Patched is null ? Entry.Whole : null;

    public WrittenFields Open() => Patched is null ? Fields.Open() : new WrittenFields(Patched);
}
