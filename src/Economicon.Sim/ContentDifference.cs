// SPDX-License-Identifier: AGPL-3.0-only

using static System.FormattableString;

namespace Economicon.Sim;

/// <summary>
/// The first difference between two content fingerprints: which of the four parts it is in, and what each
/// side has there. Session starts, saves and replays all refuse by this one comparison, so the part and the
/// two sides are fields a refusal reports as they are rather than text a reader has to pull apart.
/// </summary>
/// <param name="Part">
/// The part that differs: the pack list, the module list, the pack code or the content hash.
/// </param>
/// <param name="Expected">What the fingerprint the comparison was asked of has there.</param>
/// <param name="Found">What the other fingerprint has there.</param>
public readonly record struct ContentDifference(string Part, string Expected, string Found)
{
    /// <summary>The <see cref="Part"/> of a difference in which packs were loaded, or at which versions.</summary>
    public const string ThePackList = "the pack list";

    /// <summary>The <see cref="Part"/> of a difference in which modules ran, or at which versions.</summary>
    public const string TheModuleList = "the module list";

    /// <summary>
    /// The <see cref="Part"/> of a difference in the code the packs brought: the same packs at the same
    /// versions, and one of them rebuilt, so what ran is not what the versions say.
    /// </summary>
    public const string ThePackCode = "the pack code";

    /// <summary>
    /// The <see cref="Part"/> of a difference inside the packs themselves: the same packs and modules, and a
    /// def edited in one of them.
    /// </summary>
    public const string TheContentHash = "the content hash";

    /// <summary>The difference as one sentence, which is what a log line or a message reads.</summary>
    public string Reason => Invariant($"{Part} differs: {Expected} here and {Found} in the other fingerprint.");
}
