// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;

namespace Mercator.Content;

/// <summary>The def a def names in its parent field, and the place in the file it named it at.</summary>
internal sealed record DefParent(NamespacedId Id, ContentLocation Where);
