// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Content;

/// <summary>The def a def names in its parent field, and the place in the file it named it at.</summary>
internal readonly record struct DefParent(NamespacedId Id, ContentLocation Where);
