// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;

namespace IdleGame.Presentation.Tests;

/// <summary>
/// The content a screen of this game reads, at the shape the committed pack has: three goods, three kinds of
/// workshop and three upgrades, each named as content names it and the upgrades with what their defs cost.
/// Every fixture here builds its readings from this, so one list says what a row of each is called.
/// </summary>
internal static class AGameOfThreeOfEach
{
    internal static readonly string[] Goods = ["ore", "plate", "tool"];

    internal static readonly string[] Kinds = ["digsite", "pressworks", "toolworks"];

    internal static readonly ShownUpgrade[] Upgrades =
    [
        new("better tools", 500),
        new("bigger batches", 200),
        new("better prices", 1_000),
    ];

    /// <summary>Readings of such a game, with the fewest buffers a hand-over works with.</summary>
    internal static GameReadings Readings() =>
        new(PublicationHandover<long>.MinimumBufferCount, Goods, Kinds, Upgrades);
}
