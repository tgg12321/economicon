// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// One file of one pack, as the lookup over a load order hands it out: which pack it came from and its path
/// inside that pack.
/// </summary>
/// <param name="Pack">The pack holding the file.</param>
/// <param name="Path">The file's path inside the pack, separated by forward slashes.</param>
public readonly record struct PackFile(ContentPack Pack, string Path)
{
    /// <summary>Reads the file's bytes, stopping at the pack's limits as they arrive.</summary>
    public PackFileResult Read() => Pack.Read(Path);

    /// <inheritdoc cref="ContentPack.OpenRead"/>
    public PackFileOpen OpenRead() => Pack.OpenRead(Path);
}
