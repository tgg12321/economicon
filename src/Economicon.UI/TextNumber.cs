// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// A number code fills a text's <c>{name}</c> placeholder with: a whole number (a count, a quantity of
/// money, a tick) or an exact fraction (a price, a rate, a ratio), named for the numbers as a store's
/// <see cref="StoredValueKind"/> is. Both are carried as the eight bytes they are made of, so a frame hands
/// one to a <see cref="NumberText"/> without allocating and without a float anywhere on the way: a
/// <see cref="Fixed64"/> carries 64 significant bits where a double carries 53, so the nearest double to one
/// is often a different number (determinism rule, "Tier L").
/// </summary>
/// <param name="Raw">The whole number itself, or an exact fraction's count of 2⁻³² steps.</param>
/// <param name="IsExactFraction">Whether <paramref name="Raw"/> counts those steps rather than whole units.</param>
/// <param name="Places">
/// How many decimal places the wording asked an exact fraction to show, rounded to the nearest and never cut,
/// or <see cref="Fixed64.EveryPlace"/> where it asked for every place. A whole number has no places and
/// ignores it. A writing of a language's own reads it, so its digits round where the wording says they do.
/// </param>
public readonly record struct TextNumber(long Raw, bool IsExactFraction, int Places = Fixed64.EveryPlace)
{
    /// <summary>The exact fraction <see cref="Raw"/> counts the steps of.</summary>
    public Fixed64 ExactFraction => Fixed64.FromRaw(Raw);

    /// <summary>The whole number <paramref name="whole"/>, to be written without a fraction.</summary>
    public static TextNumber Of(long whole) => new(whole, IsExactFraction: false);

    /// <summary>The exact fraction <paramref name="fraction"/>, to be written to as many places as it takes.</summary>
    public static TextNumber Of(Fixed64 fraction) => new(fraction.Raw, IsExactFraction: true);
}
