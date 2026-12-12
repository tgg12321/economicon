// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// One field of a def as it stands after merging: the member whichever file wrote the value that won, whose
/// text is the field's name and whose one child is that value, and - when both trees wrote a record there -
/// that record's own merged fields (<see cref="MergedFields"/>).
/// </summary>
internal readonly record struct MergedField(ContentValue Member, MergedFields? Nested);
