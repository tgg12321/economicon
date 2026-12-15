// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Session;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The commands a scenario file scripts, resolved against the world that will take them and handed to its
/// session tick by tick. What the file alone cannot be right about is refused here, before a single tick
/// runs: a command type no module of the scenario registered, and payload bytes that are not that type's
/// input. Both would otherwise be a run whose every order was refused, which a scenario's claims would
/// report as a world that did nothing (docs/formats/scenario-file.md).
/// </summary>
/// <remarks>
/// The orders are walked in the order of the ticks they are submitted after, and within one tick in the
/// order the file wrote them, which is the order the session gives them their sequence numbers in. A tick
/// that has none costs one comparison and allocates nothing.
/// </remarks>
internal sealed class ScriptedCommands
{
    private readonly ScenarioCommand[] _commands;

    // The orders in the order they are submitted: by the tick each is submitted after, and then by where the
    // file wrote it, so two orders of one tick reach the session as the file listed them.
    private readonly int[] _inSubmitOrder;

    private int _submitted;

    private ScriptedCommands(ScenarioCommand[] commands, int[] inSubmitOrder)
    {
        _commands = commands;
        _inSubmitOrder = inSubmitOrder;
    }

    /// <summary>How many orders the scenario scripts.</summary>
    public int Count => _commands.Length;

    /// <summary>
    /// The scenario's orders against <paramref name="world"/>, ready to be submitted as its ticks close.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// An order names a command type no module of the scenario registered, or carries bytes that are not
    /// that type's input. The message names the file, the order's own entry and the part that is wrong.
    /// </exception>
    public static ScriptedCommands Over(ScenarioFile scenario, World world)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        ArgumentNullException.ThrowIfNull(world);

        var commands = new ScenarioCommand[scenario.Commands.Count];
        for (var i = 0; i < commands.Length; i++)
        {
            commands[i] = Resolved(scenario, i, world);
        }

        var inSubmitOrder = new int[commands.Length];
        for (var i = 0; i < commands.Length; i++)
        {
            inSubmitOrder[i] = i;
        }

        Array.Sort(inSubmitOrder, (left, right) => commands[left].AfterTick != commands[right].AfterTick
            ? commands[left].AfterTick.CompareTo(commands[right].AfterTick)
            : left.CompareTo(right));
        return new ScriptedCommands(commands, inSubmitOrder);
    }

    /// <summary>
    /// Submits every order the scenario scripted after <paramref name="tick"/> to
    /// <paramref name="session"/>, which gives each its slot's next sequence number and the tick its turn
    /// delay points at, and counts them in <paramref name="tally"/>. Ticks come in order, so the orders
    /// still to come stay where they are.
    /// </summary>
    public void SubmitThoseAfter(long tick, PlaySession session, CommandTally tally)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(tally);

        while (_submitted < _inSubmitOrder.Length && _commands[_inSubmitOrder[_submitted]].AfterTick == tick)
        {
            var command = _commands[_inSubmitOrder[_submitted]];
            session.Submit(command.Slot, command.Type, command.Payload);
            tally.Submitting(command.Slot);
            _submitted++;
        }
    }

    /// <summary>
    /// Submits every order the scenario scripted after <paramref name="tick"/> through
    /// <paramref name="peers"/>, which hands each to the peer that owns its player slot, so an order is
    /// submitted by the peer a game's own player would submit it from (<see cref="PeerGroup.Submit"/>).
    /// </summary>
    public void SubmitThoseAfter(long tick, PeerGroup peers)
    {
        ArgumentNullException.ThrowIfNull(peers);

        while (_submitted < _inSubmitOrder.Length && _commands[_inSubmitOrder[_submitted]].AfterTick == tick)
        {
            var command = _commands[_inSubmitOrder[_submitted]];
            peers.Submit(command.Slot, command.Type, command.Payload);
            _submitted++;
        }
    }

    private static ScenarioCommand Resolved(ScenarioFile scenario, int order, World world)
    {
        var command = scenario.Commands[order];
        var entry = FormattableString.Invariant($"commands[{order}]");
        if (!Registers(world, command.Type))
        {
            throw Refused(
                scenario,
                entry,
                $"names a command type '{command.Type}' no module of this scenario registers. It registers: "
                + $"{TypesOf(world, scenario.Settings.PageSize)}");
        }

        return world.CommandPayloadReads(command.Type, command.Payload)
            ? command
            : throw Refused(
                scenario,
                entry,
                FormattableString.Invariant(
                    $"carries a payload of {command.Payload.Length} bytes that does not read as the input of command type '{command.Type}'"));
    }

    private static bool Registers(World world, NamespacedId type)
    {
        for (var order = 0; order < world.CommandTypeCount; order++)
        {
            if (world.GetCommandType(order) == type)
            {
                return true;
            }
        }

        return false;
    }

    // Bounded, as every list a verb prints is (.claude/rules/visibility.md): a world of many command types
    // names a page of them and says how many there are in all.
    private static string TypesOf(World world, int pageSize)
    {
        var listed = new List<string>(int.Min(pageSize, world.CommandTypeCount));
        for (var order = 0; order < world.CommandTypeCount && listed.Count < pageSize; order++)
        {
            listed.Add(world.GetCommandType(order).ToString());
        }

        var named = string.Join(", ", listed);
        return world.CommandTypeCount <= pageSize
            ? named
            : FormattableString.Invariant(
                $"{named} and {world.CommandTypeCount - pageSize} more of {world.CommandTypeCount}");
    }

    private static InvalidOperationException Refused(ScenarioFile scenario, string entry, string reason) =>
        new($"Cannot run '{scenario.Path}': its order '{entry}' {reason}.");
}
