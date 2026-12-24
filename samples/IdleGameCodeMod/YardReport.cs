// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Sim;

namespace IdleGameCodeMod;

/// <summary>
/// What the yard says when it is asked: how much scrap is on the heap, how much the run has taken off it,
/// and whether the haul the caller is thinking of could be taken right now - the question to ask before
/// sending the order, since an order the heap cannot fill is refused in the tick it lands in. It reads the
/// heap and changes nothing; taking the scrap is the order's work, not the question's.
/// </summary>
internal static class YardReport
{
    /// <summary>The ID of the mod's console command, which a console, the CLI or a tool asks by name.</summary>
    internal static NamespacedId Yard => new("idle.code:yard");

    /// <summary>What asking for it does, as whoever lists a world's console commands prints it.</summary>
    internal const string Means =
        "Says what the salvage yard holds and whether the haul of scrap you name could be taken now.";

    /// <summary>
    /// The yard's answer to a haul of <paramref name="argument"/> units. An argument that is not a whole
    /// number of units above zero is no haul at all, and is refused with what a haul is: a mod's input is
    /// checked where it arrives, as a pack's is.
    /// </summary>
    internal static ConsoleAnswer Of(TableStore heap, string argument)
    {
        if (!long.TryParse(argument, NumberStyles.None, CultureInfo.InvariantCulture, out var units)
            || units <= 0)
        {
            return ConsoleAnswer.Refuses(
                $"'{argument}' is no haul: name the units to take as a whole number above zero.");
        }

        var onTheHeap = heap.Read<long>(SalvageModule.ScrapInTheHeap)[SalvageModule.TheHeap];
        var takenOut = heap.Read<long>(SalvageModule.ScrapTakenOut)[SalvageModule.TheHeap];
        return ConsoleAnswer.Says(string.Create(
            CultureInfo.InvariantCulture,
            $"the heap holds {onTheHeap} scrap and has given up {takenOut}; a haul of {units} "
            + $"{(units <= onTheHeap ? "can" : "cannot")} be taken"));
    }
}
