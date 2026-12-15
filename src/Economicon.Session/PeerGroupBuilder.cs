// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Persistence;
using Economicon.Sim;

namespace Economicon.Session;

/// <summary>
/// What a <see cref="PeerGroup"/> is built from: one world per peer, the player slots and the turn delay the
/// whole game plays at, the command types every peer carries, and a command log per peer for a host that
/// records them.
/// </summary>
/// <remarks>
/// The worlds come from the caller because only the caller knows what they are built from: the same content,
/// the same seed and the same capacities on every peer is what makes the peers comparable, and nothing here
/// can check it. A world is a peer's own - two peers never share one - so a caller that passes the same
/// world twice builds a game where one world takes every turn twice.
/// </remarks>
public sealed class PeerGroupBuilder
{
    private readonly World[] _worlds;

    /// <summary>A group over <paramref name="worlds"/>, one peer per world.</summary>
    /// <exception cref="ArgumentException">
    /// Fewer than two worlds, which is a <see cref="PlaySession"/> rather than a group, more than
    /// <see cref="PeerGroup.MostPeers"/> worlds, or a world that is null.
    /// </exception>
    public PeerGroupBuilder(IReadOnlyList<World> worlds)
    {
        ArgumentNullException.ThrowIfNull(worlds);
        if (worlds.Count < PeerGroup.FewestPeers)
        {
            throw new ArgumentException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"A group of peers plays {worlds.Count} world{(worlds.Count == 1 ? string.Empty : "s")} "
                    + $"here, and it takes {PeerGroup.FewestPeers}: one peer playing one world on its own is "
                    + $"a {nameof(PlaySession)}."),
                nameof(worlds));
        }

        if (worlds.Count > PeerGroup.MostPeers)
        {
            throw new ArgumentException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"A group of peers plays {worlds.Count} worlds here, and it plays at most "
                    + $"{PeerGroup.MostPeers}: every peer's claim of the modules it loaded waits in the "
                    + $"ordering peer's inbox until the game starts."),
                nameof(worlds));
        }

        _worlds = new World[worlds.Count];
        for (var peer = 0; peer < _worlds.Length; peer++)
        {
            _worlds[peer] = worlds[peer] ?? throw new ArgumentException(
                string.Create(CultureInfo.InvariantCulture, $"The world of peer {peer} is null."),
                nameof(worlds));
        }
    }

    /// <summary>How many player slots the game holds, over every peer.</summary>
    public required int SlotCount { get; init; }

    /// <summary>How many ticks ahead a submitted command targets: k of design section 8.</summary>
    public required int TurnDelay { get; init; }

    /// <summary>The command types every peer carries, which are the world's registered types.</summary>
    public required IReadOnlyList<NamespacedId> CommandTypes { get; init; }

    /// <summary>
    /// The modules each peer loaded, one list per peer, which is what each peer claims at the start of the
    /// game. They come from the caller because a world keeps its stores and systems, not the modules and
    /// versions they came from, and because the content fingerprint that joins the claim later is the host's
    /// too (work/m2-multi-peer-checks/progress.md, T3).
    /// </summary>
    public required IReadOnlyList<IReadOnlyList<IModule>> Modules { get; init; }

    /// <summary>
    /// Where each peer records every command of every turn, or null for a group that records none. One log
    /// per peer: comparing the peers' logs is how a host sees that they applied the same commands.
    /// </summary>
    public IReadOnlyList<CommandLogWriter>? CommandLogs { get; init; }

    /// <summary>Builds the group: one loopback network, and one session per peer over its own world.</summary>
    /// <exception cref="ArgumentException">
    /// The command logs are neither none nor one per peer, the module lists are not one per peer, or a peer
    /// loaded more modules than a claim carries.
    /// </exception>
    /// <exception cref="SessionStartRefusedException">
    /// A peer's world runs a system of the authority tier, or a peer claims modules the peer that orders the
    /// turns did not load (design section 8).
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// A slot count, turn delay or capacity no session can be built with
    /// (<see cref="PlaySessionBuilder.Build"/>).
    /// </exception>
    public PeerGroup Build() => new(_worlds, this);
}
