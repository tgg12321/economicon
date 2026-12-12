// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// One pack of the canonical form: its ID and how many defs its own folder holds. A def belongs to the pack
/// whose file declared the one that survived every patch, replace and remove, so these counts are what the
/// written folders hold and not what the packs' files declared.
/// </summary>
public readonly record struct CanonicalPack(string Id, int Defs);
