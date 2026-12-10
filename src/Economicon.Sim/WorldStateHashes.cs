// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// What a benchmark scenario that ran a world hands its report about the world's state: the final state hash
/// and each store's hash at the world's latest hash tick (<see cref="BenchmarkScenario.StateHashes"/>). Every
/// world scenario reports through this one path - the engine's and a mod's - as its systems' times do
/// (<see cref="WorldSystemTimes"/>).
/// </summary>
public static class WorldStateHashes
{
    /// <summary>
    /// The final state hash of <paramref name="world"/> and its stores' hashes at its latest hash tick, in the
    /// trail's order. Read once after a pass and never per tick: it makes one array.
    /// </summary>
    /// <exception cref="InvalidOperationException">The world has closed no hash tick yet.</exception>
    public static ScenarioStateHashes Of(World world)
    {
        ArgumentNullException.ThrowIfNull(world);

        // First, because it is what refuses a world with no hash tick: past it the trail holds one.
        var final = world.FinalStateHash();
        var trail = world.HashTrail;
        var stores = new ScenarioStoreHash[trail.StoreCount];
        var latest = trail.Count - stores.Length;
        for (var store = 0; store < stores.Length; store++)
        {
            var entry = trail[latest + store];
            stores[store] = new ScenarioStoreHash(entry.Store.ToString(), entry.Hash);
        }

        return new ScenarioStateHashes(final, stores);
    }

    /// <summary>
    /// The final state hashes of <paramref name="worlds"/>, each under the seed of the world it came from and
    /// in the order given, folded into one number: what a scenario whose tick advances several worlds reports
    /// about their state. The fold is the one a world combines its own stores' hashes by
    /// (<see cref="StateHash"/>), so the engine has one rule for combining hashes and the number says which
    /// world each hash came from.
    /// </summary>
    /// <exception cref="ArgumentException">No world at all.</exception>
    /// <exception cref="InvalidOperationException">A world has closed no hash tick yet.</exception>
    public static ScenarioStateHashes Over(IReadOnlyList<World> worlds)
    {
        ArgumentNullException.ThrowIfNull(worlds);
        if (worlds.Count == 0)
        {
            throw new ArgumentException("There is no world to read the state hashes of.", nameof(worlds));
        }

        var hashes = new ulong[worlds.Count];
        var perWorld = new ScenarioStoreHash[worlds.Count];
        for (var world = 0; world < hashes.Length; world++)
        {
            hashes[world] = worlds[world].FinalStateHash();
            perWorld[world] = new ScenarioStoreHash(NameOf(worlds[world]), hashes[world]);
        }

        // Hashed where they lie, as a hash tick's hashes are (HashTrail): as they are in memory is
        // little-endian wherever a world exists, since none is built on any other machine.
        return new ScenarioStateHashes(StateHash.Of(MemoryMarshal.AsBytes(hashes.AsSpan())), perWorld);
    }

    // A world's name in a report of several: its seed, which is what tells two worlds of one shape apart.
    private static string NameOf(World world) =>
        FormattableString.Invariant($"world seed {world.Seed.Value}");
}
