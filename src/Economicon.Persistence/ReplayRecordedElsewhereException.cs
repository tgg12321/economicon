// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.Persistence;

/// <summary>
/// A replay was recorded on something this playback is not (design section 6): another engine version, or
/// another module list - a module missing, a module the replay does not name, or one at another version.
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
    /// <summary>What differs: the engine version, or the module list.</summary>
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

    /// <summary>The refusal of a run recorded on engine behaviour this build does not have.</summary>
    internal static ReplayRecordedElsewhereException OfTheEngineVersion(int recorded, int here) =>
        Of(
            "engine version",
            recorded.ToString(CultureInfo.InvariantCulture),
            here.ToString(CultureInfo.InvariantCulture));
}
