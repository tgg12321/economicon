// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One piece of content a saved state refers to and the content loaded here has not, with how many
/// references of the saved state name it, counted apart for what it holds and for what it has still to do.
/// </summary>
/// <param name="Name">The <c>pack:name</c> the save carried beside its number for this content.</param>
/// <param name="StateReferences">How many references in the saved stores name it.</param>
/// <param name="CommandReferences">
/// How many payloads of saved commands that have not been applied yet name it: orders the save was still to
/// carry out, counted apart so a game can say the save holds the content from a player's order waiting on it.
/// </param>
public readonly record struct MissingContentId(
    NamespacedId Name, long StateReferences, long CommandReferences);
