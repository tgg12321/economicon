// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Session;

namespace Economicon.Cli;

/// <summary>
/// What <c>econ run --peers --json</c> prints of a group whose start was refused: which peer would not have
/// simulated the same game, what of it differed, what that peer has, what the ordering peer has, the whole
/// content each of the two loaded where the difference is in content, and the line a person reads. It opens
/// with <c>pass</c>, as <see cref="PeeredRunSummary"/> does, so a tool reads whether a peered run held from
/// the same field whichever answer it got.
/// </summary>
internal sealed record PeersRefused(
    bool Pass,
    int Peer,
    string What,
    string Found,
    string? Expected,
    string? ExpectedContent,
    string? FoundContent,
    string Message)
{
    /// <summary>The refusal the group's start threw, as a tool reads it.</summary>
    public static PeersRefused Of(SessionStartRefusedException refused)
    {
        ArgumentNullException.ThrowIfNull(refused);
        return new(
            Pass: false,
            refused.Peer,
            refused.What,
            refused.Found,
            refused.Expected,
            refused.ExpectedContent,
            refused.FoundContent,
            refused.Message);
    }
}
