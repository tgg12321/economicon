// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What one peer's claims came to. A scenario's claims are judged once per peer, because each peer holds a
/// world of its own, so the summary of a peered run holds one of these per peer rather than one list over
/// all of them: a claim that held on one peer and not on another is the kind of thing this run looks for.
/// </summary>
internal sealed record PeerClaims(int Peer, RunClaims Claims);
