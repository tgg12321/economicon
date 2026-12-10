// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// One pack a manifest says its pack needs, named by pack ID alone, and the line of the manifest that says
/// so - which is what a load-order fault about this dependency points the modder at.
/// </summary>
/// <param name="Id">The ID of the pack that must load first.</param>
/// <param name="Where">The manifest, and the line and column, this dependency was written at.</param>
public readonly record struct PackDependency(string Id, ContentLocation Where);
