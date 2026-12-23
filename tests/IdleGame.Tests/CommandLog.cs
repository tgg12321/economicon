// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace IdleGame.Tests;

/// <summary>
/// Everything a bot asked the world for, in the order it asked, kept the way a session or a save keeps it:
/// the command's type, slot, tick, sequence and a copy of its payload bytes. Taken after the bot has played
/// and before the tick runs, so the queue holds exactly that tick's commands. Playing the log back into a
/// fresh world of the same seed has to arrive at the state the bot's own run ended on.
/// </summary>
internal sealed class CommandLog
{
    private readonly List<Asked> _asked = [];

    internal int Count => _asked.Count;

    internal void TakeIn(World world)
    {
        for (var index = 0; index < world.QueuedCommandCount; index++)
        {
            var command = world.GetQueuedCommand(index);
            _asked.Add(new Asked(
                command.Type,
                command.PlayerSlot,
                command.TargetTick,
                command.Sequence,
                command.Payload.ToArray()));
        }
    }

    internal void PlayInto(World world, int ticks)
    {
        var next = 0;
        for (var tick = 0; tick < ticks; tick++)
        {
            while (next < _asked.Count && _asked[next].TargetTick == world.Tick)
            {
                var asked = _asked[next++];
                world.Submit(new Command(
                    asked.Type,
                    asked.PlayerSlot,
                    asked.TargetTick,
                    asked.Sequence,
                    asked.Payload));
            }

            world.Advance();
        }
    }

    private sealed record Asked(
        NamespacedId Type,
        int PlayerSlot,
        long TargetTick,
        long Sequence,
        byte[] Payload);
}
