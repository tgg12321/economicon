// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// The hash one store of the world a benchmark scenario ran had when the world's latest hash tick closed
/// (<see cref="ScenarioStateHashes"/>).
/// </summary>
/// <param name="Store">The store's stable ID, <c>pack:name</c>.</param>
/// <param name="Hash">The store's hash at that moment.</param>
public readonly record struct ScenarioStoreHash(string Store, ulong Hash);
