// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.Sim;

// What a host can get wrong in the settings it builds a world with, refused as load errors before or while
// the modules register, so no world is built that could not hold what it was given.
public sealed partial class WorldBuilder
{
    private void RefuseSettingsNoWorldCanHave()
    {
        if (TimedTickCapacity < 1)
        {
            throw new WorldLoadException(FormattableString.Invariant(
                $"A world must keep at least one tick of its systems' times, not {TimedTickCapacity}."));
        }

        if (ChunkSize < 1)
        {
            throw new WorldLoadException(FormattableString.Invariant(
                $"A world's chunk size must be 1 element or more, not {ChunkSize}."));
        }

        if (CheckInterval is < 0)
        {
            throw new WorldLoadException(FormattableString.Invariant(
                $"A world's check interval is a number of ticks, 0 for one that never checks, not {CheckInterval}."));
        }

        if (HashInterval < 1)
        {
            throw new WorldLoadException(FormattableString.Invariant(
                $"A world must take its stores' hashes every 1 or more ticks, not {HashInterval}."));
        }

        if (StartingEntityRows < 0)
        {
            throw new WorldLoadException(FormattableString.Invariant(
                $"A world's archetype tables cannot start with {StartingEntityRows} rows."));
        }

        if (StartingEntityCommands < 0)
        {
            throw new WorldLoadException(FormattableString.Invariant(
                $"A world's entity command buffer cannot start with room for {StartingEntityCommands} spawns."));
        }

        if (HashTickCapacity < 1)
        {
            throw new WorldLoadException(FormattableString.Invariant(
                $"A world's hash trail must keep at least one hash tick, not {HashTickCapacity}."));
        }

        if (EventCapacity < 0)
        {
            throw new WorldLoadException(FormattableString.Invariant(
                $"A world's tick cannot publish {EventCapacity} events of one type."));
        }

        RefuseACommandQueueNoWorldCanHave();
    }

    // None is a queue too: a world built to take no commands refuses every one as it would a full queue's.
    private void RefuseACommandQueueNoWorldCanHave()
    {
        if (CommandCapacity < 0)
        {
            throw new WorldLoadException(FormattableString.Invariant(
                $"A world's command queue cannot hold {CommandCapacity} commands."));
        }

        if (CommandPayloadByteCapacity < 0)
        {
            throw new WorldLoadException(FormattableString.Invariant(
                $"A world's command queue cannot hold {CommandPayloadByteCapacity} payload bytes."));
        }

        if (CommandPayloadByteLimit < 0)
        {
            throw new WorldLoadException(FormattableString.Invariant(
                $"A command's payload cannot be limited to {CommandPayloadByteLimit} bytes."));
        }
    }

    // As with the systems' times below: how many stores registered is the modules' doing, so a capacity too
    // large for them is a load error.
    private void RefuseAHashTrailTheWorldCannotHold(int storeCount)
    {
        var hashes = (long)storeCount * HashTickCapacity;
        if (hashes > Array.MaxLength || HashTickCapacity > Array.MaxLength)
        {
            throw new WorldLoadException(string.Create(
                CultureInfo.InvariantCulture,
                $"A world of {storeCount} stores cannot keep {HashTickCapacity} hash ticks of their hashes: "
                + $"one array holds {Array.MaxLength} numbers."));
        }
    }

    // How many systems registered is not something a host can know before the modules have run, so a capacity
    // it chose being too large for them is a load error like the rest, not a bad argument.
    private void RefuseATimeRingTheWorldCannotHold(int systemCount)
    {
        var times = (long)systemCount * TimedTickCapacity;
        if (times > Array.MaxLength)
        {
            throw new WorldLoadException(string.Create(
                CultureInfo.InvariantCulture,
                $"A world of {systemCount} systems cannot keep {TimedTickCapacity} ticks of their times: "
                + $"that is {times} times, over the {Array.MaxLength} one array holds."));
        }
    }
}
