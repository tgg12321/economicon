// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Security.Cryptography;

namespace Economicon.Reports;

/// <summary>
/// The name a report folder gets, and what a reader reads back out of it: whether a folder in the reports
/// folder is one this engine wrote, which kind of report is in it, and when it was written. The name is the
/// whole of what a report says about itself from the outside, so the writing of it and the reading of it
/// live together.
/// </summary>
internal static class ReportFolderName
{
    /// <summary>When the report was written, in its folder's name: fixed width, so names sort oldest first.</summary>
    private const string Stamp = "yyyyMMdd-HHmmss";

    // Six hex digits, as a run folder is named (Economicon.Cli.RunFolder): two reports in the same second -
    // this process's and another's - still get folders of their own, with nothing for them to agree on.
    private const int RandomIdDigits = 6;

    /// <summary>What stands between the kind, the stamp and the random id in a report folder's name.</summary>
    private const string Separator = "-";

    /// <summary>
    /// What a report folder's name starts with, one word per kind and nothing else in the reports folder.
    /// The word is the kind, so a listing reads it off the name without opening the report, and a moment's
    /// id is never one a crash could have.
    /// </summary>
    private static readonly (ReportKind Kind, string Word)[] Words =
    [
        (ReportKind.Crash, "crash"),
        (ReportKind.Moment, "moment"),
    ];

    /// <summary>
    /// The one word this engine calls <paramref name="kind"/> by: the word its folder's name starts with,
    /// and the word a manifest that names its own kind uses (<see cref="MomentManifest"/>).
    /// </summary>
    internal static string WordFor(ReportKind kind)
    {
        foreach (var (which, word) in Words)
        {
            if (which == kind)
            {
                return word;
            }
        }

        throw new ArgumentOutOfRangeException(nameof(kind), kind, "No report folder is named for that kind.");
    }

    /// <summary>The name a report of <paramref name="kind"/> written at <paramref name="now"/> goes under.</summary>
    internal static string Of(ReportKind kind, DateTimeOffset now) =>
        PrefixOf(kind)
        + now.ToString(Stamp, CultureInfo.InvariantCulture)
        + Separator
        + RandomNumberGenerator.GetHexString(RandomIdDigits, lowercase: true);

    /// <summary>
    /// Which kind of report <paramref name="folderName"/> names, or none where the name is not one this
    /// engine gave. The name alone says so, and not the manifest inside it: a run that died before it could
    /// finish its report left a folder of this engine's all the same, and that is exactly the litter a start
    /// may remove (<see cref="ReportsInTheFolder"/>).
    /// </summary>
    internal static ReportKind? KindIn(string folderName)
    {
        foreach (var (kind, word) in Words)
        {
            var prefix = word + Separator;
            if (folderName.Length == prefix.Length + Stamp.Length + 1 + RandomIdDigits
                && folderName.StartsWith(prefix, StringComparison.Ordinal)
                && NothingButAStampAndAnId(folderName.AsSpan(prefix.Length)))
            {
                return kind;
            }
        }

        return null;
    }

    /// <summary>Whether <paramref name="folderName"/> is the name of a folder this engine wrote a report in.</summary>
    internal static bool IsOne(string folderName) => KindIn(folderName) is not null;

    /// <summary>
    /// When the report in a folder of <paramref name="folderName"/> was written, from the stamp this engine
    /// put in that name, or none where the name is not one this engine gave: a report holds no other record
    /// of its own time, and a folder renamed by hand no longer carries one (<see cref="ReportOnDisk"/>).
    /// </summary>
    internal static DateTimeOffset? WhenItWasWritten(string folderName) =>
        DateTimeOffset.TryParseExact(
            StampIn(folderName),
            Stamp,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out var written)
            ? written
            : null;

    /// <summary>
    /// Compares the names of two report folders oldest first, by the stamp in the name alone, with the name
    /// itself - and so the word for the kind in front of that stamp - only as a tie-break between two
    /// written in the same second. Sorting the names themselves would group the reports by kind, since the
    /// word comes first, and put every moment report after every crash report however old it was.
    /// </summary>
    internal static int OldestFirst(string leftName, string rightName)
    {
        var byWhenItWasWritten = StampIn(leftName).CompareTo(StampIn(rightName), StringComparison.Ordinal);
        return byWhenItWasWritten != 0 ? byWhenItWasWritten : string.CompareOrdinal(leftName, rightName);
    }

    private static string PrefixOf(ReportKind kind) => WordFor(kind) + Separator;

    // A name that is not one this engine gave carries no stamp at all: it compares as the empty span, which
    // is before every stamp, and parses as no time.
    private static ReadOnlySpan<char> StampIn(string folderName) =>
        KindIn(folderName) is { } kind
            ? folderName.AsSpan(WordFor(kind).Length + Separator.Length, Stamp.Length)
            : default;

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
