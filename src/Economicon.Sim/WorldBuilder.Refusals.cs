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

    // How many ticks apart each store of the world is hashed between its checkpoints, in the order the world
    // holds its stores, so the tick reads an interval by the place of the store it is at. A run that hashes
    // every store every tick gives every store 1, and still refuses what a module got wrong: a mistake in a
    // pack is a load error on every run, not one a development run hides.
    private int[] HashIntervalsOf(WorldStores stores, List<HashIntervalRegistration> asked)
    {
        var intervals = new int[stores.All.Length];
        Array.Fill(intervals, HashesEveryStoreEveryTick ? 1 : StoreHashInterval);
        var given = new bool[intervals.Length];
        foreach (var registration in asked)
        {
            var at = stores.OrderOf(registration.Store);
            if (at < 0)
            {
                throw new WorldLoadException(
                    $"Module '{registration.Module}' asked for the hash of store '{registration.Store}' every "
                    + FormattableString.Invariant($"{registration.Ticks} ticks, which no module registered."));
            }

            if (registration.Ticks < 1)
            {
                throw new WorldLoadException(
                    $"Module '{registration.Module}' asked for the hash of store '{registration.Store}' every "
                    + FormattableString.Invariant(
                        $"{registration.Ticks} ticks; a store's hash is taken every 1 or more ticks."));
            }

            if (given[at])
            {
                throw new WorldLoadException(
                    $"Module '{registration.Module}' asked for the hash of store '{registration.Store}', which "
                    + "already has an interval of its own.");
            }

            given[at] = true;
            if (!HashesEveryStoreEveryTick)
            {
                intervals[at] = registration.Ticks;
            }
        }

        return intervals;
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

    // The three the loaded content can give, then the ones only the host names, then its command queue.
    private void RefuseSettingsNoWorldCanHave()
    {
        if (ChunkSize < 1)
        {
            throw new WorldLoadException(
                FormattableString.Invariant(
                    $"A world's chunk size must be 1 element or more, not {ChunkSize}.")
                + WhereItCameFrom("chunkSize"));
        }

        if (StoreHashInterval < 1)
        {
            throw new WorldLoadException(
                FormattableString.Invariant(
                    $"A world must take a store's hash every 1 or more ticks, not {StoreHashInterval}.")
                + WhereItCameFrom("storeHashInterval"));
        }

        if (EventCapacity < 0)
        {
            throw new WorldLoadException(
                FormattableString.Invariant(
                    $"A world's tick cannot publish {EventCapacity} events of one type.")
                + WhereItCameFrom("eventCapacity"));
        }

        RefuseWhatOnlyTheHostNames();
        RefuseACommandQueueNoWorldCanHave();
    }

    // How much of itself a world keeps for its host to read back, and how large its tables start: no pack
    // gives these, so a wrong one is the host's own and the refusal has nothing to add about where it came
    // from (work/m3-world-content/progress.md, T4).
    private void RefuseWhatOnlyTheHostNames()
    {
        if (TimedTickCapacity < 1)
        {
            throw new WorldLoadException(FormattableString.Invariant(
                $"A world must keep at least one tick of its systems' times, not {TimedTickCapacity}."));
        }

        if (CheckpointInterval < 1)
        {
            throw new WorldLoadException(FormattableString.Invariant(
                $"A world must record its stores' hashes every 1 or more ticks, not {CheckpointInterval}."));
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
    }

    // A def file's whole numbers are 64-bit and a world's settings are 32-bit counts of rows, bytes and
    // ticks. The six are checked the moment the content reaches the builder, not when the world is built, so
    // that nothing reads a wrapped size in between.
    private void RefuseWorldSettingsNoWorldCanHold()
    {
        if (_fromContent is null)
        {
            return;
        }

        RefuseASettingTooLargeForAWorld(_fromContent.ChunkSize, "chunkSize");
        RefuseASettingTooLargeForAWorld(_fromContent.StoreHashInterval, "storeHashInterval");
        RefuseASettingTooLargeForAWorld(_fromContent.CommandCapacity, "commandCapacity");
        RefuseASettingTooLargeForAWorld(_fromContent.CommandPayloadByteCapacity, "commandPayloadByteCapacity");
        RefuseASettingTooLargeForAWorld(_fromContent.CommandPayloadByteLimit, "commandPayloadByteLimit");
        RefuseASettingTooLargeForAWorld(_fromContent.EventCapacity, "eventCapacity");
    }

    private void RefuseASettingTooLargeForAWorld(long value, string field)
    {
        if (value is >= int.MinValue and <= int.MaxValue)
        {
            return;
        }

        throw new WorldLoadException(
            FormattableString.Invariant(
                $"A world setting cannot be {value}: none is larger than {int.MaxValue}.")
            + WhereItCameFrom(field));
    }

    // A number out of a def file is a modder's text: where the loaded content gave the setting, the refusal
    // says so and names the field, so its author looks at the world-settings def and not at the host that
    // built the world. Where no pack gave it, the number is the host's and there is nothing to add.
    private string WhereItCameFrom(string field) =>
        _fromContent is null
            ? string.Empty
            : $" The loaded content's world-settings def names it, in its '{field}' field.";

    // None is a queue too: a world built to take no commands refuses every one as it would a full queue's.
    private void RefuseACommandQueueNoWorldCanHave()
    {
        if (CommandCapacity < 0)
        {
            throw new WorldLoadException(
                FormattableString.Invariant(
                    $"A world's command queue cannot hold {CommandCapacity} commands.")
                + WhereItCameFrom("commandCapacity"));
        }

        if (CommandPayloadByteCapacity < 0)
        {
            throw new WorldLoadException(
                FormattableString.Invariant(
                    $"A world's command queue cannot hold {CommandPayloadByteCapacity} payload bytes.")
                + WhereItCameFrom("commandPayloadByteCapacity"));
        }

        if (CommandPayloadByteLimit < 0)
        {
            throw new WorldLoadException(
                FormattableString.Invariant(
                    $"A command's payload cannot be limited to {CommandPayloadByteLimit} bytes.")
                + WhereItCameFrom("commandPayloadByteLimit"));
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
