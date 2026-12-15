// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Session;

namespace Economicon.Cli;

/// <summary>
/// One store whose state a peer did not share at a checkpoint, as a peered run's summary says it: the tick
/// the checkpoint was taken on, the peer that differed, the store, and both hashes as the text every hash
/// of this engine is written in. The ordering peer's hash is the expected one: it is the peer the group
/// compares the rest against.
/// </summary>
internal sealed record PeerMismatch(long Tick, int Peer, string Store, string Expected, string Found)
{
    /// <summary>The mismatch the group found, as a tool reads it.</summary>
    public static PeerMismatch Of(PeerHashMismatch found) =>
        new(
            found.Tick,
            found.Peer,
            found.Store.ToString(),
            StoreHashReport.Text(found.Expected),
            StoreHashReport.Text(found.Found));
}
