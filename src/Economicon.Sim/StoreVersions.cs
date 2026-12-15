// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// What version each store of one world holds its values at, and the steps that bring a store saved at an
/// older version up to it (design section 6). Built once at world build, in the order the world holds its
/// stores, so a save records a version per store by walking them and a load reads one by the place of the
/// store it is at.
/// </summary>
internal sealed class StoreVersions
{
    /// <summary>The version of a store no module gave one: the first version there is.</summary>
    internal const int First = 1;

    private readonly int[] _versions;

    // One array per store, indexed by the version the step reads less one, null for a store with no steps at
    // all. A null step inside an array is a version this build cannot bring a save up from.
    private readonly StoreMigration?[]?[] _steps;

    private StoreVersions(int[] versions, StoreMigration?[]?[] steps)
    {
        _versions = versions;
        _steps = steps;
    }

    /// <summary>
    /// The versions and migration steps <paramref name="versions"/> and <paramref name="migrations"/> declare
    /// for the stores of <paramref name="stores"/>, resolved once every module has registered.
    /// </summary>
    /// <exception cref="WorldLoadException">
    /// A version or a step names a store no module registered, a version is under 1, one store was given two
    /// versions, a step reads a version the store is not past, or two steps read one version of one store.
    /// </exception>
    internal static StoreVersions Of(
        WorldStores stores,
        List<StoreVersionRegistration> versions,
        List<StoreMigrationRegistration> migrations)
    {
        var declared = new int[stores.All.Length];
        Array.Fill(declared, First);
        var given = new bool[declared.Length];
        foreach (var registration in versions)
        {
            var at = OrderOf(stores, registration.Store, registration.Module, "is at a version of its own");
            if (registration.Version < First)
            {
                throw new WorldLoadException(Wrong(registration.Module, registration.Store, FormattableString
                    .Invariant($"at version {registration.Version}; a store's version is {First} or more")));
            }

            if (given[at])
            {
                throw new WorldLoadException(
                    Wrong(registration.Module, registration.Store, FormattableString.Invariant(
                        $"at version {registration.Version}, and it already has a version of its own: {declared[at]}")));
            }

            given[at] = true;
            declared[at] = registration.Version;
        }

        return new StoreVersions(declared, StepsOf(stores, declared, migrations));
    }

    /// <summary>The version the store at <paramref name="order"/> holds its values at.</summary>
    internal int At(int order) => _versions[order];

    /// <summary>
    /// The bytes of <paramref name="saved"/>'s stores brought up to the versions this world's stores are at,
    /// in the world's own store order, with nothing for a store <paramref name="savedAt"/> already holds at
    /// this world's version; nothing at all when no store of the save is behind, which is every snapshot
    /// taken in this process. <paramref name="savedAt"/> is one version per saved store in the save's own
    /// order and <paramref name="savedOrder"/> says where each store of this world sits in it, so a version
    /// belongs to the store it was saved beside however the save numbered them.
    /// </summary>
    /// <exception cref="ByteFormatException">
    /// A store was saved at a version this build's store is not at and cannot be brought up from: one newer
    /// than this build's, one under 1, or one with a step of the chain missing. Named with both versions.
    /// </exception>
    internal ReadOnlyMemory<byte>[]? BroughtUpToDate(
        ISavedWorldState saved,
        ReadOnlySpan<int> savedAt,
        ReadOnlySpan<int> savedOrder,
        ReadOnlySpan<IWorldStore> stores)
    {
        ReadOnlyMemory<byte>[]? migrated = null;
        if (savedAt.IsEmpty)
        {
            return migrated;
        }

        for (var at = 0; at < stores.Length; at++)
        {
            var was = savedAt[savedOrder[at]];
            if (was == _versions[at])
            {
                continue;
            }

            RefuseAVersionThisBuildCannotBringUp(at, stores[at].Id, was);
            migrated ??= new ReadOnlyMemory<byte>[stores.Length];
            migrated[at] = Migrated(at, stores[at].Id, was, saved.StoreBytesAt(savedOrder[at]));
        }

        return migrated;
    }

    // Every step each store's chain holds, by the version the step reads less one. Only as long as the store
    // has versions to bring a save up through, so a step that reads a version the store is not past is a
    // load error and not a step nothing could ever run.
    private static StoreMigration?[]?[] StepsOf(
        WorldStores stores, int[] declared, List<StoreMigrationRegistration> migrations)
    {
        var steps = new StoreMigration?[]?[declared.Length];
        foreach (var registration in migrations)
        {
            var at = OrderOf(stores, registration.Store, registration.Module, "is brought up a version");
            var version = registration.FromVersion;
            if (version < First || version >= declared[at])
            {
                throw new WorldLoadException(Wrong(registration.Module, registration.Store, FormattableString
                    .Invariant(
                        $"up from version {version} to {version + 1}, and the store is at version {declared[at]}: a step reads a version from {First} to {declared[at] - 1}")));
            }

            var ours = steps[at] ??= new StoreMigration?[declared[at] - 1];
            if (ours[version - 1] is not null)
            {
                throw new WorldLoadException(Wrong(registration.Module, registration.Store, FormattableString
                    .Invariant($"up from version {version}, which it is already brought up from")));
            }

            ours[version - 1] = registration.Migration;
        }

        return steps;
    }

    private static int OrderOf(WorldStores stores, NamespacedId store, NamespacedId module, string what)
    {
        var at = stores.OrderOf(store);
        return at < 0
            ? throw new WorldLoadException(Wrong(module, store, $"{what}, and no module registered it"))
            : at;
    }

    private static string Wrong(NamespacedId module, NamespacedId store, string what) =>
        $"Module '{module}' declares that store '{store}' {what}.";

    // A saved state's version is external input, whoever wrote it: a store the running code cannot bring up
    // is refused before any of its bytes is read, so a world that cannot take the save keeps what it had.
    private void RefuseAVersionThisBuildCannotBringUp(int order, NamespacedId store, int was)
    {
        var ours = _versions[order];
        if (was > ours)
        {
            throw Refused(store, FormattableString.Invariant(
                $"it was saved at version {was} and this build's store is at version {ours}: a newer version's values are not ones this build knows, so the save needs the build it was written by"));
        }

        if (was < First)
        {
            throw Refused(store, FormattableString.Invariant(
                $"it was saved at version {was} and this build's store is at version {ours}: a store's version is {First} or more"));
        }

        var steps = _steps[order];
        for (var from = was; from < ours; from++)
        {
            if (steps?[from - 1] is null)
            {
                throw Refused(store, FormattableString.Invariant(
                    $"it was saved at version {was} and this build's store is at version {ours}, and its module brings no store up from version {from} to {from + 1}"));
            }
        }
    }

    // Each step hands its table to the next, so a save several versions behind is read once and written once.
    private ReadOnlyMemory<byte> Migrated(int order, NamespacedId store, int was, ReadOnlySpan<byte> saved)
    {
        var steps = _steps[order]!;
        var table = TableStore.OfTheFormIn(store, saved);
        for (var from = was; from < _versions[order]; from++)
        {
            table = steps[from - 1]!(table) ?? throw Refused(store, FormattableString.Invariant(
                $"its module gave back no table at all bringing it up from version {from} to {from + 1}"));
        }

        var written = new ArrayBufferWriter<byte>();
        table.WriteBytes(written);
        return written.WrittenMemory;
    }

    // What a store cannot be brought up from is bytes that are not this build's state, which is the one
    // exception reading bytes back raises (design section 8), as a store of another shape is.
    private static ByteFormatException Refused(NamespacedId store, string reason) =>
        new($"Restoring a world, reading store '{store}': {reason}.", 0, store.ToString());
}
