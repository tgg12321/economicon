// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// What the report says about where a run's results hold: the stores of decimal numbers the world keeps and
/// whether no two peers of a lockstep game could run it, with the reason (design section 5). A reader has to
/// know both before it compares the run's hashes with another machine's.
/// </summary>
internal sealed partial class RunReport
{
    /// <summary>
    /// The stores of the run's world that hold decimal numbers, by <c>pack:name</c>, in the order the world
    /// holds them: a run of any of them holds on the machine and build that ran it alone (design section 5),
    /// which a reader of the report has to know before comparing it with another machine's. Empty for a
    /// world of whole numbers, and written for every run, so no reader has to tell a world of whole numbers
    /// from a report that predates the field.
    /// </summary>
    public void StoresOfDecimalNumbers(World world)
    {
        ArgumentNullException.ThrowIfNull(world);

        _writer.WriteStartArray("storesOfDecimalNumbers");
        foreach (var store in world.StoresOfDecimalNumbers)
        {
            _writer.WriteStringValue(store.ToString());
            FlushWhenTheBufferIsFull();
        }

        _writer.WriteEndArray();
    }

    /// <summary>
    /// Whether no two peers of a lockstep game could run this run's world, and why: a world running a system
    /// built to the authority tier, or holding decimal numbers, reaches the same state only on the machine
    /// and build that ran it (design section 5), which is what a session start refuses it for. <c>systems</c>
    /// names every authority-tier system in the world's run order, whatever brought it - the engine's own
    /// code or a mod's, read off the assembly the loader opened - and the stores are named above. <c>why</c>
    /// is null for a world every peer may run. Written for every run, so no reader has to tell a lockstep
    /// world from a report that predates the field.
    /// </summary>
    public void SingleMachine(World world)
    {
        ArgumentNullException.ThrowIfNull(world);

        var systems = TheAuthorityTierSystemsOf(world);
        _writer.WriteStartObject("singleMachine");
        _writer.WriteBoolean("is", systems.Count > 0 || world.StoresOfDecimalNumbers.Length > 0);
        WriteWhyItHoldsOnOneMachine(world, systems);
        _writer.WriteStartArray("systems");
        foreach (var system in systems)
        {
            _writer.WriteStringValue(system);
            FlushWhenTheBufferIsFull();
        }

        _writer.WriteEndArray();
        _writer.WriteEndObject();
        FlushWhenTheBufferIsFull();
    }

    // Every system the world runs that was built to the authority tier, in the order a tick runs them. The
    // tier comes from the assembly the system's type lives in, so a mod whose code a pack brought counts
    // exactly as the engine's own does.
    private static List<string> TheAuthorityTierSystemsOf(World world)
    {
        var systems = new List<string>();
        for (var order = 0; order < world.SystemCount; order++)
        {
            if (world.GetSystemTier(order) == SimTier.A)
            {
                systems.Add(world.GetSystem(order).ToString());
            }
        }

        return systems;
    }

    // The first cause, in the order a session start checks them (PeerGroup): the tier a system was built to,
    // then the kind of number a store holds. Null where neither holds.
    private void WriteWhyItHoldsOnOneMachine(World world, List<string> authorityTierSystems)
    {
        if (authorityTierSystems.Count > 0)
        {
            var system = authorityTierSystems[0];
            _writer.WriteString("why", string.Create(
                CultureInfo.InvariantCulture,
                $"The world runs system '{system}' of the authority tier: its results hold on one machine."));
            return;
        }

        var stores = world.StoresOfDecimalNumbers;
        if (stores.Length > 0)
        {
            var store = stores[0];
            _writer.WriteString("why", string.Create(
                CultureInfo.InvariantCulture,
                $"Store '{store}' holds decimal numbers: its results hold on one machine and build."));
            return;
        }

        _writer.WriteNull("why");
    }
}
