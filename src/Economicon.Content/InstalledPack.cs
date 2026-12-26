// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>One pack a player installed beside a game's program: where it is, and what it calls itself.</summary>
/// <param name="Folder">The folder the pack is in, as a load order names a source.</param>
/// <param name="Id">The ID its manifest declares, which every fault about it names it by.</param>
public readonly record struct InstalledPack(string Folder, string Id);
