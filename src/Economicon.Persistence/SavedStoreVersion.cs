// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence;

/// <summary>
/// One store of the saved world, with the version its module declares it at: a save outlives an update
/// through the migrations of the stores whose version has moved, so each store's version travels with it
/// rather than one number standing for the whole file (design section 6).
/// </summary>
public readonly record struct SavedStoreVersion(NamespacedId Id, int Version)
{
    /// <summary>
    /// Every store of <paramref name="world"/> at the version its module declared it at, in the world's own
    /// store order: a save records them in that order, so a load matches each version to its store by
    /// position.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> is null.</exception>
    public static SavedStoreVersion[] AllOf(World world)
    {
        ArgumentNullException.ThrowIfNull(world);

        var stores = new SavedStoreVersion[world.StoreCount];
        for (var at = 0; at < stores.Length; at++)
        {
            stores[at] = new SavedStoreVersion(world.GetStore(at).Id, world.StoreVersionAt(at));
        }

        return stores;
    }
}
