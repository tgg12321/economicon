// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>One entry of a world's <see cref="HashTrail"/>: the hash one store had when one hash tick closed.</summary>
/// <param name="Tick">The number of the tick whose close the hash was taken at.</param>
/// <param name="Store">The store's ID.</param>
/// <param name="Hash">The store's hash (<see cref="IStateStore.Hash"/>) at that moment.</param>
public readonly record struct HashTrailEntry(long Tick, NamespacedId Store, ulong Hash);
