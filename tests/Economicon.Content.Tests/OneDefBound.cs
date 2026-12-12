// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Content.Tests;

/// <summary>
/// One def checked and bound by itself, which a test of the binder wants and a load never does: a load
/// checks every def of every pack first, numbers them all, and binds only then, because a reference field
/// holds the dense ID of the def it names (progress.md, T7). A reference to a def that is not the one bound
/// here therefore names nothing, and the name it was written with reads back from
/// <see cref="BoundDef.References"/>.
/// </summary>
internal static class OneDefBound
{
    public static BoundDef? BindOne(
        this DefBinder binder,
        NamespacedId typeId,
        NamespacedId id,
        WrittenFields def,
        ICollection<ContentError> faults)
    {
        var sound = binder.Check(typeId, id, def, faults);
        if (sound is null)
        {
            return null;
        }

        CheckedDef[] one = [sound.Value];
        return binder.Bind(one, DefSlots.Of(one))[0];
    }
}
