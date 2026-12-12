// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.Sim;

/// <summary>
/// What a world refuses to be built as: the settings its host got wrong, the machine it cannot run on, and
/// what only the modules together can get wrong. Every one of them is a <see cref="WorldLoadException"/>
/// before anything is returned, so no world exists half-loaded.
/// </summary>
public sealed partial class WorldBuilder
{
    // What only the modules together can get wrong, once every one of them has registered.
    private void RefuseWhatTheModulesGotWrong(
        WorldStores stores, EntityTables entities, RegisteredCommands commands, WorldEvents events)
    {
        // After the store ID check: the tables are ordered by their components' IDs, which only then are
        // known to be one component each.
        entities.Build();
        RefuseAHashTrailTheWorldCannotHold(stores.All.Length);
        commands.RefuseAnIdTwoRegistrationsHave();
        events.RefuseATypeNoModuleRegistered();
    }

    // A store's byte form is its values as they are in memory, and that form is little-endian: a world that
    // cannot give those bytes is never built, and the tick pays nothing for the check.
    private static void RefuseABigEndianMachine()
    {
        if (!BitConverter.IsLittleEndian)
        {
            throw new PlatformNotSupportedException(
                "A world cannot be built on a big-endian machine: its stores' byte forms are little-endian.");
        }
    }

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

        if (WatchedChangeCapacity < 1)
        {
            throw new WorldLoadException(FormattableString.Invariant(
                $"A world's watches must keep at least one change, not {WatchedChangeCapacity}."));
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
