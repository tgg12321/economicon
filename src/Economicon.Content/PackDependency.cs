// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// One pack a manifest says its pack needs, and the versions of it this pack works with - which a manifest
/// either states or leaves out. The places are what a load-order fault about this dependency points the
/// modder at: the pack ID's for a dependency the set has not, the range's for one at a version outside it.
/// </summary>
/// <param name="Id">The ID of the pack that must load first.</param>
/// <param name="Where">The manifest, and the line and column, this dependency's pack ID was written at.</param>
/// <param name="Versions">
/// The versions of that pack this pack works with, or <see langword="null"/> when the manifest named the pack
/// by ID alone, which means any version of it.
/// </param>
/// <param name="VersionsWhere">
/// Where the range was written. It names no place when <paramref name="Versions"/> is
/// <see langword="null"/>, since there is then no range in the file to point at.
/// </param>
public readonly record struct PackDependency(
    string Id, ContentLocation Where, PackVersionRange? Versions, ContentLocation VersionsWhere);
