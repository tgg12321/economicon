// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.Content;

/// <summary>
/// Where a value in a content pack was written: the pack that holds the file, the file inside that pack, and
/// the line in it. Every content error and every bound field names one (design section 7).
/// </summary>
internal readonly record struct ContentPosition(string Pack, string File, int Line)
{
    /// <summary>The pack, file and line as one line of text, for an error a person reads.</summary>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Pack}/{File}:{Line}");
}
