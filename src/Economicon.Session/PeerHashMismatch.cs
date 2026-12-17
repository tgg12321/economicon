// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Session;

/// <summary>
/// Where one peer's world differs from the peer that gathers the turns, at the checkpoint the two first
/// differed at (design section 8): the tick, the peer, the first store whose hash differs, and the hash the
/// peer that gathers holds against the one that peer holds. The store is named by its ID, so a report says
/// which part of the world drifted and not only that something did.
/// </summary>
/// <param name="Tick">The checkpoint tick the two peers differ at.</param>
/// <param name="Peer">The peer whose world differs from the peer that gathers the turns.</param>
/// <param name="Store">The first store of that tick, in the hash trail's order, whose hash differs.</param>
/// <param name="Expected">The hash the peer that gathers the turns holds for that store.</param>
/// <param name="Found">The hash <paramref name="Peer"/> holds for it.</param>
public readonly record struct PeerHashMismatch(
    long Tick, int Peer, NamespacedId Store, ulong Expected, ulong Found);
