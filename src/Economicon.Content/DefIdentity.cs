// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Content;

/// <summary>The body location and names shared by the entry and its checked record.</summary>
internal record DefIdentity(NamespacedId TypeId, NamespacedId Id, ContentLocation Where);
