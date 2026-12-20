// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// One def whose written fields were checked against its def type and found sound, held until the whole load
/// has been read and the dense IDs are known. A def's references are bound to the dense IDs of their targets,
/// and no pack's declarations are complete until the last file is read, so the record itself is built in a
/// second pass over these (progress.md, T7).
/// </summary>
/// <param name="TypeId">The def type the def named.</param>
/// <param name="Id">The def's own ID.</param>
/// <param name="Where">Where the def itself was written.</param>
/// <param name="Written">
/// The def's fields as the check wrote them for the generated deserializer: the one copy of a def kept
/// between the two passes, about 300 bytes for a def of the <c>content-read</c> shape.
/// </param>
/// <param name="Fields">Where every value of the def was written.</param>
/// <param name="References">Every reference the def wrote, with the <c>pack:name</c> it named.</param>
internal sealed record CheckedDef(
    NamespacedId TypeId,
    NamespacedId Id,
    ContentLocation Where,
    byte[] Written,
    ImmutableArray<BoundField> Fields,
    ImmutableArray<BoundReference> References) : DefIdentity(TypeId, Id, Where);
