// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// What a loaded save's code differs from this run's in, where it differs: the same three fields
/// <see cref="ReplayRefusal"/> reports a refused playback by, because a tool branching on a rebuilt mod
/// should not have to read one shape for a replay and another for a save. A save is not refused for this -
/// a mod rebuilt under the version it already had is not a changed module - so this is a verdict beside a
/// run that passed, not a failure.
/// </summary>
/// <param name="What">Which part of the fingerprint differs, always the pack code here.</param>
/// <param name="Recorded">What the save has there: the pack, the file and the hash it was made with.</param>
/// <param name="Here">What this run has there, named the same way.</param>
internal sealed record SavedCodeChanged(string What, string Recorded, string Here)
{
    /// <summary>That difference as a tool reads it, or null where the save's code is this run's code.</summary>
    public static SavedCodeChanged? Of(ContentDifference? difference) =>
        difference is { } changed ? new SavedCodeChanged(changed.Part, changed.Expected, changed.Found) : null;
}
