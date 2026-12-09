// SPDX-License-Identifier: AGPL-3.0-only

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
}
