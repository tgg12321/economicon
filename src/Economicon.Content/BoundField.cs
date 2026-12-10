// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// One bound field of a def and where its value was written. The path names a nested field as
/// <c>part.weight</c> and a list item as <c>steps[2]</c>.
/// </summary>
public readonly record struct BoundField(string Path, ContentLocation Where);
