// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// What the world a benchmark scenario ran held when its pass ended, as hashes: the world's final state hash
/// and the hash of each of its stores (<see cref="BenchmarkScenario.StateHashes"/>). The numbers cross over
/// as they are; <c>econ bench</c> writes each as the text every hash of its reports is written in.
/// </summary>
public sealed class ScenarioStateHashes
{
    /// <summary>The hashes of one world after one pass.</summary>
    /// <param name="final">The world's final state hash.</param>
    /// <param name="stores">
    /// Each store's hash, in the order the final state hash combines them in. Held as it is rather than
    /// copied: a scenario makes it once after its pass and hands it over.
    /// </param>
    public ScenarioStateHashes(ulong final, IReadOnlyList<ScenarioStoreHash> stores)
    {
        ArgumentNullException.ThrowIfNull(stores);
        Final = final;
        Stores = stores;
    }

    /// <summary>The world's final state hash: its stores' hashes combined into one number.</summary>
    public ulong Final { get; }

    /// <summary>Each store's hash, in the order the final state hash combines them in.</summary>
    public IReadOnlyList<ScenarioStoreHash> Stores { get; }
}
