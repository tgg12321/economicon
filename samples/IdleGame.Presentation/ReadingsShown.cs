// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace IdleGame.Presentation;

/// <summary>
/// What the game's screens were showing when the run ended: the tick the numbers came from, the purse, how
/// many goods, kinds of workshop and upgrades there were, how many of those upgrades are bought, the good
/// whose price the chart follows and how many of its prices the chart holds. An agent reads it instead of
/// opening a window (design principle 7).
/// </summary>
/// <param name="ShownTick">The tick the numbers were published at, or null before the first publication.</param>
/// <param name="Purse">The coins the player had to spend.</param>
/// <param name="Goods">How many goods the loaded content holds, which is how many rows the market shows.</param>
/// <param name="Kinds">How many kinds of workshop it holds.</param>
/// <param name="Upgrades">How many upgrades it holds.</param>
/// <param name="Bought">How many of those upgrades the player has bought.</param>
/// <param name="ShownGood">Which good the market screen shows, by its row among the goods.</param>
/// <param name="ShownPrice">What a unit of that good sold for at that tick.</param>
/// <param name="PricePoints">How many of the game's publications the price chart holds a point of.</param>
public sealed record ReadingsShown(
    long? ShownTick,
    long Purse,
    int Goods,
    int Kinds,
    int Upgrades,
    int Bought,
    int ShownGood,
    double ShownPrice,
    int PricePoints)
{
    /// <summary>Writes the readings as one JSON object, under the property name the caller gives.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="json"/> is null.</exception>
    public void Write(Utf8JsonWriter json, string property)
    {
        ArgumentNullException.ThrowIfNull(json);
        json.WriteStartObject(property);
        if (this.ShownTick is { } tick)
        {
            json.WriteNumber("shownTick", tick);
        }
        else
        {
            json.WriteNull("shownTick");
        }

        json.WriteNumber("purse", this.Purse);
        json.WriteNumber("goods", this.Goods);
        json.WriteNumber("kinds", this.Kinds);
        json.WriteNumber("upgrades", this.Upgrades);
        json.WriteNumber("bought", this.Bought);
        json.WriteNumber("shownGood", this.ShownGood);
        json.WriteNumber("shownPrice", this.ShownPrice);
        json.WriteNumber("pricePoints", this.PricePoints);
        json.WriteEndObject();
    }
}
