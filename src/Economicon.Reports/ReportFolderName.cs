// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Security.Cryptography;

namespace Economicon.Reports;

/// <summary>
/// The name a report folder gets, and what a reader reads back out of it: whether a folder in the reports
/// folder is one this engine wrote, and when the report in it was written. The name is the whole of what a
/// report says about itself from the outside, so the writing of it and the reading of it live together.
/// </summary>
internal static class ReportFolderName
{
    /// <summary>What every report folder's name starts with, and nothing else in the reports folder does.</summary>
    private const string Prefix = "crash-";

    /// <summary>When the report was written, in its folder's name: fixed width, so names sort oldest first.</summary>
    private const string Stamp = "yyyyMMdd-HHmmss";

    // Six hex digits, as a run folder is named (Economicon.Cli.RunFolder): two crashes in the same second -
    // this process's and another's - still get folders of their own, with nothing for them to agree on.
    private const int RandomIdDigits = 6;

    /// <summary>The name a report written at <paramref name="now"/> goes under.</summary>
    internal static string Of(DateTimeOffset now) =>
        Prefix
        + now.ToString(Stamp, CultureInfo.InvariantCulture)
        + "-"
        + RandomNumberGenerator.GetHexString(RandomIdDigits, lowercase: true);

    /// <summary>
    /// Whether <paramref name="folderName"/> is the name of a folder this engine wrote a report in, which is
    /// what a start may remove when there are more reports than are kept
    /// (<see cref="ReportsInTheFolder"/>). The name alone says so, and not the manifest inside it: a run that
    /// died before it could finish its report left a folder of this engine's all the same, and that is
    /// exactly the litter worth removing.
    /// </summary>
    internal static bool IsOne(string folderName) =>
        folderName.Length == Prefix.Length + Stamp.Length + 1 + RandomIdDigits
        && folderName.StartsWith(Prefix, StringComparison.Ordinal)
        && NothingButAStampAndAnId(folderName.AsSpan(Prefix.Length));

    /// <summary>
    /// When the report in a folder of <paramref name="folderName"/> was written, from the stamp this engine
    /// put in that name, or none where the name is not one this engine gave: a report holds no other record
    /// of its own time, and a folder renamed by hand no longer carries one (<see cref="ReportOnDisk"/>).
    /// </summary>
    internal static DateTimeOffset? WhenItWasWritten(string folderName) =>
        IsOne(folderName)
        && DateTimeOffset.TryParseExact(
            folderName.AsSpan(Prefix.Length, Stamp.Length),
            Stamp,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out var written)
            ? written
            : null;

    // What this engine puts after the prefix: digits, the hexadecimal letters of the id, and the two
    // separators. A folder named in any other way is not one of ours to remove.
    private static bool NothingButAStampAndAnId(ReadOnlySpan<char> rest)
    {
        foreach (var letter in rest)
        {
            if (!char.IsAsciiDigit(letter) && !char.IsAsciiHexDigitLower(letter) && letter != '-')
            {
                return false;
            }
        }

        return true;
    }
}
