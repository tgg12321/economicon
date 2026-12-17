// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Sim;

namespace Economicon.Session;

/// <summary>
/// A group of peers that cannot play the game it was built for, refused before any peer has run a tick: a
/// world that runs a system no lockstep session may run, or peers whose content is not the same game
/// (design section 8). The fields are the refusal a host reports as JSON without reading the message
/// (.claude/rules/visibility.md).
/// </summary>
public sealed class SessionStartRefusedException(string message) : InvalidOperationException(message)
{
    /// <summary>The peer the refusal is about: the one whose world or module list cannot play.</summary>
    public required int Peer { get; init; }

    /// <summary>What was wrong, in the fewest words: "a system of the authority tier", "the module list".</summary>
    public required string What { get; init; }

    /// <summary>What that peer has, as the refusal names it.</summary>
    public required string Found { get; init; }

    /// <summary>
    /// What the ordering peer has, where the refusal is a difference between two peers, and null where it is
    /// one peer's world on its own.
    /// </summary>
    public string? Expected { get; init; }

    /// <summary>
    /// The whole content fingerprint of the ordering peer, with its three parts, where the refusal is a
    /// difference in content, and null where it is one peer's world on its own. One line of text rather than
    /// a shape of its own, so a host reports it as JSON without a type per part
    /// (work/m3-schema-session-checks/questions.md, A15).
    /// </summary>
    public string? ExpectedContent { get; init; }

    /// <summary>The whole content fingerprint of <see cref="Peer"/>, with its three parts, or null as above.</summary>
    public string? FoundContent { get; init; }

    /// <summary>The system of <paramref name="tier"/> that no lockstep session runs, on <paramref name="peer"/>.</summary>
    internal static SessionStartRefusedException OfASystemsTier(int peer, string system, string tier) =>
        new(string.Create(
            CultureInfo.InvariantCulture,
            $"Peer {peer} runs system '{system}' from a tier {tier} assembly, whose results hold on one "
            + $"machine alone, so the peers of a lockstep game cannot run that world (design section 5)."))
        {
            Peer = peer,
            What = "a system of the authority tier",
            Found = system,
        };

    /// <summary>
    /// The store <paramref name="peer"/> holds decimal numbers in, which no lockstep session runs whatever
    /// tier its systems come from.
    /// </summary>
    internal static SessionStartRefusedException OfAStoreOfDecimalNumbers(int peer, string store) =>
        new(string.Create(
            CultureInfo.InvariantCulture,
            $"Peer {peer} holds '{store}', a store of decimal numbers, whose results hold on one machine "
            + $"alone, so the peers of a lockstep game cannot run that world (design section 5)."))
        {
            Peer = peer,
            What = "a store of decimal numbers",
            Found = store,
        };

    /// <summary>
    /// The first part of the content <paramref name="peer"/> and the ordering peer do not agree on, with
    /// both fingerprints spelled out so a log line says what each peer loaded without another lookup.
    /// </summary>
    internal static SessionStartRefusedException OfTheContent(
        int peer, ContentDifference difference, ContentFingerprint ordering, ContentFingerprint claimed) =>
        new(string.Create(
            CultureInfo.InvariantCulture,
            $"{Sentence(peer, difference)} Peer {PeerGroup.OrderingPeer} loaded {ordering.WithItsParts()}; "
            + $"peer {peer} loaded {claimed.WithItsParts()}."))
        {
            Peer = peer,
            What = difference.Part,
            Expected = difference.Expected,
            Found = difference.Found,
            ExpectedContent = ordering.WithItsParts(),
            FoundContent = claimed.WithItsParts(),
        };

    // Packs and modules are named things a reader can look for; the content hash is a number, and a peer
    // whose number alone differs loaded the same packs and modules with something edited inside one of them.
    private static string Sentence(int peer, ContentDifference difference) =>
        string.Equals(difference.Part, ContentDifference.TheContentHash, StringComparison.Ordinal)
            ? string.Create(
                CultureInfo.InvariantCulture,
                $"Peer {peer} loaded the same packs and modules as peer {PeerGroup.OrderingPeer} and other "
                + $"content: {difference.Found} where peer {PeerGroup.OrderingPeer} has {difference.Expected}, "
                + $"so the two would not simulate the same game.")
            : string.Create(
                CultureInfo.InvariantCulture,
                $"Peer {peer} has {difference.Found} where peer {PeerGroup.OrderingPeer} has "
                + $"{difference.Expected}, so the two would not simulate the same game.");
}
