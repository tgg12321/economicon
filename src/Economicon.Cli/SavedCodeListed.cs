// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// One file a save's content fingerprint recorded the code of: which pack brought it, which file of that pack
/// the bytes came from, and the hash of those bytes. A private library a pack's code turned out to need is
/// one of these as much as an assembly its manifest names, because the fingerprint hashes what was loaded.
/// </summary>
/// <param name="Pack">The pack whose code it is, as the save recorded the pack's ID.</param>
/// <param name="Path">The file inside that pack, relative to the pack's own folder.</param>
/// <param name="Hash">The hash of the bytes, as every answer about code writes it.</param>
internal sealed record SavedCodeListed(string Pack, string Path, string Hash);
