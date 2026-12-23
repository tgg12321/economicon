// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// One assembly a pack of the run brought, as a fingerprint holds it: which pack carried it, which file of
/// that pack it was, and a hash over exactly the bytes that were loaded. A mod's version is what its modder
/// wrote down and a rebuild need not change it, so this is what tells one build of a mod from another.
/// </summary>
/// <param name="PackId">The pack that carried the file, as its own manifest declares its ID.</param>
/// <param name="Path">The file's path inside that pack, which is what a difference names.</param>
/// <param name="Hash">The hash of the loaded bytes, the same number on every machine for the same file.</param>
public readonly record struct FingerprintedCode(string PackId, string Path, ulong Hash)
    : IComparable<FingerprintedCode>
{
    /// <summary>Whether <paramref name="left"/> sorts before <paramref name="right"/>.</summary>
    public static bool operator <(FingerprintedCode left, FingerprintedCode right) => left.CompareTo(right) < 0;

    /// <summary>Whether <paramref name="left"/> sorts before <paramref name="right"/> or is it.</summary>
    public static bool operator <=(FingerprintedCode left, FingerprintedCode right) => left.CompareTo(right) <= 0;

    /// <summary>Whether <paramref name="left"/> sorts after <paramref name="right"/>.</summary>
    public static bool operator >(FingerprintedCode left, FingerprintedCode right) => left.CompareTo(right) > 0;

    /// <summary>Whether <paramref name="left"/> sorts after <paramref name="right"/> or is it.</summary>
    public static bool operator >=(FingerprintedCode left, FingerprintedCode right) => left.CompareTo(right) >= 0;

    /// <summary>
    /// The order a fingerprint holds its code in: by pack, then by file, then by hash, all three compared as
    /// bytes rather than as words, because two machines of different languages compare this number. The hash
    /// is the last key so that two entries of one pack and file - which no load produces, but a claim off the
    /// wire can - fall in one order rather than whichever a sort happens to leave them in.
    /// </summary>
    public int CompareTo(FingerprintedCode other)
    {
        var pack = string.CompareOrdinal(PackId, other.PackId);
        if (pack != 0)
        {
            return pack;
        }

        var path = string.CompareOrdinal(Path, other.Path);
        return path != 0 ? path : Hash.CompareTo(other.Hash);
    }
}
