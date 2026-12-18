// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// The rules that failed while one peer of a group ticked. Every peer gets its own entry, in peer order, so
/// a reader can see that a failure happened the same way on all of them rather than being a source of drift.
/// </summary>
internal sealed record PeerRuleFailures(int Peer, RunRuleFailures Failures);
