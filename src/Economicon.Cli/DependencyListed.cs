// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// One pack a manifest says its pack needs, as a player's mod screen and this tool show it: the pack's ID
/// and the versions of it the manifest asks for, written the way the manifest writes them.
/// </summary>
/// <param name="Id">The ID of the pack that must load first.</param>
/// <param name="Versions">
/// The versions of it this pack works with, in the bracket notation a manifest writes, or
/// <see langword="null"/> when the entry named the pack by ID alone, which means any version of it.
/// </param>
internal sealed record DependencyListed(string Id, string? Versions);
