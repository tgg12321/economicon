// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// An engine error one peer of a peered run met: which peer's world it happened in, and the error itself.
/// The peer is part of it because every peer runs the same systems over the same state, so which world
/// broke is what a reader needs to tell a broken system from a peer that had drifted into one.
/// </summary>
internal sealed record PeerError(int Peer, RunError Error);
