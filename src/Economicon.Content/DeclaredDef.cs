// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// One def as a pack declared it: the type and ID the loader read off it, the record a file wrote, the def
/// it names as its parent if it names one, and where its bound form belongs in the result. Kept until every
/// pack has been read, because a def is resolved against defs of packs read after its own
/// (<see cref="DefParents"/>).
/// </summary>
/// <remarks>
/// <c>Slot</c> is where this def's bound form goes, so the result stays in the order the packs were read
/// whether a def bound as its file wrote it or only once its parent chain was resolved.
/// </remarks>
internal readonly record struct DeclaredDef(
    NamespacedId TypeId,
    NamespacedId Id,
    ContentValue Written,
    DefParent? Parent,
    int Slot);
