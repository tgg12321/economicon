// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.Session;

/// <summary>
/// A group of peers that cannot play the game it was built for, refused before any peer has run a tick: a
/// world that runs a system no lockstep session may run, or peers whose modules are not the same game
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
    /// The module <paramref name="peer"/> has where the peer that orders the turns has another, each named
    /// as "module 'pack:name' version 1.2.3" or as "no module 'pack:name'".
    /// </summary>
    internal static SessionStartRefusedException OfAModuleList(int peer, string expected, string found) =>
        new(string.Create(
            CultureInfo.InvariantCulture,
            $"Peer {peer} has {found} where peer {PeerGroup.OrderingPeer} has {expected}, so the two would "
            + $"not simulate the same game."))
        {
            Peer = peer,
            What = "the module list",
            Expected = expected,
            Found = found,
        };
}
