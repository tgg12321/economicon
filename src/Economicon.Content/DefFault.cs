// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// One thing wrong with one value in a def: what it is, where it was written, which field it is, and a plain
/// sentence saying why. The field path names a nested field as <c>part.weight</c> and a list item as
/// <c>steps[2]</c>.
/// </summary>
internal sealed record DefFault(DefFaultKind Kind, ContentPosition Position, string FieldPath, string Message);
