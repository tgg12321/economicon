// SPDX-License-Identifier: AGPL-3.0-only

using static System.FormattableString;

namespace Economicon.Sim;

/// <summary>
/// The first difference between two content fingerprints: which of the three parts it is in, and what each
/// side has there. Session starts, saves and replays all refuse by this one comparison, so the part and the
/// two sides are fields a refusal reports as they are rather than text a reader has to pull apart.
/// </summary>
/// <param name="Part">The part that differs: the pack list, the module list or the content hash.</param>
/// <param name="Expected">What the fingerprint the comparison was asked of has there.</param>
/// <param name="Found">What the other fingerprint has there.</param>
public readonly record struct ContentDifference(string Part, string Expected, string Found)
{
    /// <summary>The difference as one sentence, which is what a log line or a message reads.</summary>
    public string Reason => Invariant($"{Part} differs: {Expected} here and {Found} in the other fingerprint.");
}
