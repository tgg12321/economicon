// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One piece of content a saved state refers to and the content loaded here has not, with how many
/// references of the saved state's stores name it.
/// </summary>
/// <param name="Name">The <c>pack:name</c> the save carried beside its number for this content.</param>
/// <param name="StateReferences">How many references in the saved stores name it.</param>
public readonly record struct MissingContentId(NamespacedId Name, long StateReferences);
