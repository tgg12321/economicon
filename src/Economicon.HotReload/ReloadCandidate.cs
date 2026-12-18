// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

using Economicon.Content;
using Economicon.Sim;

namespace Economicon.HotReload;

/// <summary>
/// Content read and checked off the tick loop, waiting to be swapped in. Everything in it is immutable, so
/// the tick that applies it only exchanges references.
/// </summary>
/// <param name="Defs">The defs the world would read after the swap.</param>
/// <param name="Rules">The rules compiled from that content.</param>
/// <param name="Packs">The packs it was read from, in load order, which outlive the pack set that read them.</param>
/// <param name="Fingerprint">
/// What this content hashes to, by the same reckoning an initial load uses, so a peer or a replay can tell
/// this content from the content in use.
/// </param>
public sealed record ReloadCandidate(
    DefDatabase Defs,
    CompiledRules Rules,
    ImmutableArray<OrderedPack> Packs,
    ContentFingerprint Fingerprint);
