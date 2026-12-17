// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Sim;

namespace Economicon.Persistence;

/// <summary>
/// A replay was recorded on something this playback is not (design section 6): another engine version,
/// another module list - a module missing, a module the replay does not name, or one at another version -
/// or other content than the playback's host brought.
/// Thrown before the world is built, so no tick of a replay that can mean nothing here ever runs.
/// </summary>
/// <remarks>
/// The parts of the refusal are kept beside the message so a tool can report them without reading English:
/// <see cref="What"/> differs, the replay records <see cref="Recorded"/>, and the playback has
/// <see cref="Here"/>. It is an <see cref="InvalidOperationException"/> because that is what a caller
/// playing a replay back already catches for a replay it cannot play.
/// </remarks>
/// <param name="message">What differs, naming both values.</param>
/// <param name="innerException">What led to it, when something did.</param>
public sealed class ReplayRecordedElsewhereException(string message, Exception? innerException = null)
    : InvalidOperationException(message, innerException)
{
    /// <summary>What differs: the engine version, the module list, or the content.</summary>
    public required string What { get; init; }

    /// <summary>What the replay records of it.</summary>
    public required string Recorded { get; init; }

    /// <summary>What the playback has instead.</summary>
    public required string Here { get; init; }

    /// <summary>
    /// The whole fingerprint of the content the replay was recorded over, with its parts. Null only where
    /// nothing was compared: a failure bundle refused on its engine version is read, not played back, so no
    /// content has been loaded to compare it with.
    /// </summary>
    public string? RecordedContent { get; init; }

    /// <summary>The whole fingerprint of what the playback loaded, with its parts. Null as above.</summary>
    public string? ContentHere { get; init; }

    /// <summary>
    /// Whether what differs is the content the playback loaded - the packs or the defs they resolved to -
    /// rather than the engine version or the module list the binary was built with. A tool reports the two
    /// differently: the content is the playback's to change by naming other packs, the binary is not.
    /// </summary>
    public bool OverOtherContent { get; init; }

    /// <summary>The refusal of a replay whose <paramref name="what"/> is not this playback's.</summary>
    internal static ReplayRecordedElsewhereException Of(
        string what,
        string recorded,
        string here,
        ContentFingerprint? recordedContent = null,
        ContentFingerprint? contentHere = null) =>
        new($"The replay was recorded on a different {what}: "
            + $"it records {recorded}, and the playback has {here}."
            + Both(recordedContent, contentHere))
        {
            What = what,
            Recorded = recorded,
            Here = here,
            RecordedContent = recordedContent?.WithItsParts(),
            ContentHere = contentHere?.WithItsParts(),
        };

    /// <summary>
    /// The refusal of a run recorded over content the playback did not load: the first of the three parts of
    /// the fingerprint that differs, which is the pack list, the module list or the hash over the defs the
    /// packs resolved to. The defs decide what the run's systems compute, so a playback over other content is
    /// another run.
    /// </summary>
    internal static ReplayRecordedElsewhereException OfTheContent(
        ContentDifference difference, ContentFingerprint recorded, ContentFingerprint here) =>
        new($"The replay was recorded over other content: {difference.Part} differs. It records "
            + $"{difference.Expected}, and the playback has {difference.Found}."
            + Both(recorded, here))
        {
            What = difference.Part,
            Recorded = difference.Expected,
            Here = difference.Found,
            RecordedContent = recorded.WithItsParts(),
            ContentHere = here.WithItsParts(),

            // The module list is part of the fingerprint but not of the content a playback loads: it is the
            // modules the binary brought, so a refusal on it is the binary's and not the packs'.
            OverOtherContent = !string.Equals(
                difference.Part, ContentDifference.TheModuleList, StringComparison.Ordinal),
        };

    /// <summary>
    /// The refusal of a playback handed another number of defs than the run read. The fingerprint catches
    /// content a recording names; this catches a host that hands a database in without a fingerprint of it,
    /// where the count is all the two sides have to compare.
    /// </summary>
    internal static ReplayRecordedElsewhereException OfTheDefCount(
        int recorded, int here, ContentFingerprint recordedContent, ContentFingerprint contentHere)
    {
        var recordedDefs = recorded.ToString(CultureInfo.InvariantCulture);
        var defsHere = here.ToString(CultureInfo.InvariantCulture);
        return new($"The replay was recorded over other content: it records a def count of {recordedDefs}, "
            + $"and the playback has {defsHere}. Load the packs the run named and hand the content to the "
            + "playback." + Both(recordedContent, contentHere))
        {
            What = "content",
            Recorded = recordedDefs,
            Here = defsHere,
            OverOtherContent = true,
            RecordedContent = recordedContent.WithItsParts(),
            ContentHere = contentHere.WithItsParts(),
        };
    }

    /// <summary>The refusal of a run recorded on engine behaviour this build does not have.</summary>
    internal static ReplayRecordedElsewhereException OfTheEngineVersion(
        int recorded,
        int here,
        ContentFingerprint? recordedContent = null,
        ContentFingerprint? contentHere = null) =>
        Of(
            "engine version",
            recorded.ToString(CultureInfo.InvariantCulture),
            here.ToString(CultureInfo.InvariantCulture),
            recordedContent,
            contentHere);

    // Every refusal of a playback carries what each side loaded, whatever it is refused on, so a report of
    // one says which side to change without the reader loading either (.claude/rules/visibility.md).
    private static string Both(ContentFingerprint? recorded, ContentFingerprint? here) =>
        recorded is null || here is null
            ? string.Empty
            : $" The replay recorded {recorded.WithItsParts()}; the playback loaded {here.WithItsParts()}.";
}
