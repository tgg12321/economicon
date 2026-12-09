// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>A bound field and where its value was written.</summary>
internal readonly record struct BoundField(string Path, ContentPosition Position);
