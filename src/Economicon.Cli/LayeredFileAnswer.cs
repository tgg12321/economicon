// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Cli;

/// <summary>What one path means over a load order: the pack it comes from and the packs it overrides.</summary>
/// <param name="Path">The path that was asked about.</param>
/// <param name="Found">Whether any pack of the load order holds it.</param>
/// <param name="Pack">The pack it comes from - the latest in load order that holds it - or null.</param>
/// <param name="Overrides">The packs it overrides, oldest in load order first.</param>
internal sealed record LayeredFileAnswer(
    string Path, bool Found, string? Pack, ImmutableArray<string> Overrides);
