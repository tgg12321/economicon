// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// Why the engine will not make a reload the content loaded cleanly for. A refusal is not a fault in the
/// content: the candidate is good content that this running world cannot move to, so the host reports it the
/// way it reports a failed load and keeps the content it has in use.
/// </summary>
/// <param name="Reason">Which limit the candidate crosses, as one of <see cref="ContentReloads"/>' names.</param>
/// <param name="Ids">
/// What the refusal is about, in the order the message names them: the def IDs added or removed, or the
/// changed fields as <c>pack:name.field</c>. Bounded by <see cref="ReloadLimits.MostIdsNamed"/>, with the
/// whole count in the message, so dropping a pack of thousands of defs still reports in one line.
/// </param>
/// <param name="Message">The refusal in words, naming the count and the limit it crosses.</param>
public sealed record ReloadRefusal(
    NamespacedId Reason,
    ImmutableArray<string> Ids,
    string Message);
