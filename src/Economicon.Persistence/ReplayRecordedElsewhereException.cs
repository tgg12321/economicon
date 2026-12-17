// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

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

    /// <summary>The refusal of a replay whose <paramref name="what"/> is not this playback's.</summary>
    internal static ReplayRecordedElsewhereException Of(string what, string recorded, string here) =>
        new($"The replay was recorded on a different {what}: "
            + $"it records {recorded}, and the playback has {here}.")
        {
            What = what,
            Recorded = recorded,
            Here = here,
        };

    /// <summary>
    /// The refusal of a run recorded over content the playback does not have. A replay carries no pack, so
    /// all it records of the content is how many defs the run read; a playback whose host brought another
    /// number is another run, and the defs decide what its systems compute.
    /// </summary>
    internal static ReplayRecordedElsewhereException OfTheContent(int recorded, int here)
    {
        var recordedDefs = recorded.ToString(CultureInfo.InvariantCulture);
        var defsHere = here.ToString(CultureInfo.InvariantCulture);
        return new($"The replay was recorded over other content: it records a def count of {recordedDefs}, "
            + $"and the playback has {defsHere}. Load the packs the run named and hand the content to the "
            + "playback.")
        {
            What = "content",
            Recorded = recordedDefs,
            Here = defsHere,
        };
    }

    /// <summary>The refusal of a run recorded on engine behaviour this build does not have.</summary>
    internal static ReplayRecordedElsewhereException OfTheEngineVersion(int recorded, int here) =>
        Of(
            "engine version",
            recorded.ToString(CultureInfo.InvariantCulture),
            here.ToString(CultureInfo.InvariantCulture));
}
