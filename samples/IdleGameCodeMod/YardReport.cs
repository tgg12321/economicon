// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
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

    /// <summary>The haul the caller is thinking of, which it names as <c>--units</c>.</summary>
    internal static ConsoleArgument Units => new(
        "units", ConsoleArgumentKind.WholeNumber, "How much scrap the haul would take, above zero.");

    /// <summary>
    /// The yard's answer about the haul <paramref name="request"/> names. A number of units that is not above
    /// zero is no haul at all, and is refused with what a haul is: a mod's input is checked where it arrives,
    /// as a pack's is. What was thrown is what the caller reads, so it names the command.
    /// </summary>
    internal static void Of(TableStore heap, in ControlRequest request, Utf8JsonWriter answer)
    {
        var units = ControlArguments.WholeNumber(request, Units);
        if (units <= 0)
        {
            throw new InvalidOperationException(string.Create(
                CultureInfo.InvariantCulture,
                $"'{Yard}' was asked about {units}, which is no haul: name the units to take as a whole number above zero."));
        }

        var onTheHeap = heap.Read<long>(SalvageModule.ScrapInTheHeap)[SalvageModule.TheHeap];
        answer.WriteStartObject();
        answer.WriteNumber("onTheHeap"u8, onTheHeap);
        answer.WriteNumber("takenOut"u8, heap.Read<long>(SalvageModule.ScrapTakenOut)[SalvageModule.TheHeap]);
        answer.WriteNumber("haul"u8, units);
        answer.WriteBoolean("canBeTaken"u8, units <= onTheHeap);
        answer.WriteEndObject();
    }
}
