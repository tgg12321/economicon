// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// Where something is: the pack, the path inside that pack, and the line and column within that file, both
/// 1-based, the column in UTF-16 code units so it is the caret column an editor shows. A line of 0 means
/// there is no place in a file to name - a pack with no manifest at all, for instance.
/// </summary>
/// <param name="Pack">The ID of the pack the file came from.</param>
/// <param name="Path">The file's path inside the pack, separated by forward slashes.</param>
/// <param name="Line">The 1-based line, or 0 when there is none.</param>
/// <param name="Column">The 1-based column in UTF-16 code units, or 0 when there is none.</param>
public readonly record struct ContentLocation(string Pack, string Path, int Line, int Column)
{
    public override string ToString()
    {
        // Invariant, so the line and column of a fault read the same whatever language the machine is in.
        var at = FormattableString.Invariant($"{Pack}/{Path}:{Line}:{Column}");
        return Line == 0 ? $"{Pack}/{Path}" : at;
    }
}
