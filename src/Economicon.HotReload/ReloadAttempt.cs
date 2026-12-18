// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

using Economicon.Content;
using Economicon.Sim;

namespace Economicon.HotReload;

/// <summary>
/// What came of one edit: a candidate to apply, the faults that stopped it, the limits that refused it, or
/// the news that a newer edit overtook it. Every edit that starts a load ends in exactly one of these, so a host that polls can report
/// a failed attempt as surely as a successful one.
/// </summary>
/// <param name="Number">Which attempt this is, counted from one in the order loads started.</param>
/// <param name="Edit">The coalesced edit this attempt loaded for.</param>
/// <param name="Result">How it ended.</param>
/// <param name="Candidate">The content to swap in, or <see langword="null"/> unless it was prepared.</param>
/// <param name="Errors">
/// The loader's faults, each with the pack, file and line it was found at, or empty unless it failed. A
/// failed attempt has no new fingerprint: the content in use after it is the content that was in use before.
/// </param>
/// <param name="Refusals">
/// Why the engine will not make this reload, or empty unless it was refused. A refusal is reported the way a
/// fault is, so the content in use after it is the content that was in use before.
/// </param>
public sealed record ReloadAttempt(
    int Number,
    PackEdit Edit,
    ReloadAttemptResult Result,
    ReloadCandidate? Candidate,
    ImmutableArray<ContentError> Errors,
    ImmutableArray<ReloadRefusal> Refusals);
