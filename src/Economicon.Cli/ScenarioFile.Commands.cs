// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// The commands a scenario file scripts, as its reader takes them: one for each order the file lists, with
/// the player slot that gives it, the tick it is submitted after, its command type and its payload bytes.
/// Everything the file alone can be wrong about is refused here, with the order's own entry named; whether
/// the world has the type and whether the bytes are that type's input needs the world, and is asked once it
/// is built (<see cref="ScriptedCommands"/>).
/// </summary>
internal sealed partial record ScenarioFile
{
    private static ScenarioCommand[] CommandsOf(string path, ScenarioCommandJson[]? read, int ticks, int slots)
    {
        if (read is null)
        {
            return [];
        }

        var commands = new ScenarioCommand[read.Length];
        for (var i = 0; i < read.Length; i++)
        {
            commands[i] = ACommand(
                path, FormattableString.Invariant($"commands[{i}]"), read[i], ticks, slots);
        }

        return commands;
    }

    // One scripted command: the slot that gives it, the tick it is submitted after, its type and its
    // payload. Whether the world has the type, and whether the bytes are that type's input, needs the world
    // and is asked once it is built (ScriptedCommands.Over).
    private static ScenarioCommand ACommand(
        string path, string field, ScenarioCommandJson read, int ticks, int slots)
    {
        var slot = read.Slot ?? throw Missing(path, $"{field}.slot");
        if ((uint)slot >= (uint)slots)
        {
            throw CannotRead(
                path,
                FormattableString.Invariant(
                    $"'{field}.slot' is {slot}, and the scenario's player slots are 0 to {slots - 1}."));
        }

        return new ScenarioCommand(
            slot,
            ASubmitTick(path, $"{field}.afterTick", read.AfterTick, ticks),
            AnId(path, $"{field}.type", read.Type),
            PayloadBytes(path, $"{field}.payload", read.Payload));
    }

    // The tick an order is submitted after: one the run ran, and one whose turn delay still lands inside the
    // run. An order the run could never apply is refused with the rest of the file rather than sitting in a
    // queue no tick of the run reaches.
    private static int ASubmitTick(string path, string field, int? tick, int ticks)
    {
        var after = tick ?? throw Missing(path, field);
        if (after < 0)
        {
            throw CannotRead(
                path,
                FormattableString.Invariant(
                    $"'{field}' is {after}, and the least it may be is 0: an order is submitted after a tick the run has run."));
        }

        var target = after + OnePlayerSession.TurnDelay;
        return target < ticks
            ? after
            : throw CannotRead(
                path,
                FormattableString.Invariant(
                    $"'{field}' is {after}, so the order would be applied in tick {target}, and the run's ticks are 0 to {ticks - 1}."));
    }

    // The payload's bytes in hexadecimal, two digits a byte, which is the form a scenario writes a command
    // payload in until command types have a text form (work/m2-play-sessions/questions.md, A5).
    private static byte[] PayloadBytes(string path, string field, string? text)
    {
        if (text is null)
        {
            throw Missing(path, field);
        }

        try
        {
            return Convert.FromHexString(text);
        }
        catch (FormatException notHex)
        {
            throw CannotRead(
                path,
                $"'{field}' is '{text}', which must be the payload's bytes in hexadecimal, two digits a "
                + $"byte: {notHex.Message}");
        }
    }

    private static ScenarioModule[] ModulesOf(string path, ScenarioModuleJson[]? read)
    {
        if (read is null)
        {
            throw Missing(path, "modules");
        }

        if (read.Length == 0)
        {
            throw CannotRead(path, "'modules' is empty: a world is built from the modules its scenario names.");
        }

        var modules = new ScenarioModule[read.Length];
        for (var i = 0; i < read.Length; i++)
        {
            modules[i] = new ScenarioModule(
                AnId(path, FormattableString.Invariant($"modules[{i}].id"), read[i].Id),
                AVersion(path, FormattableString.Invariant($"modules[{i}].version"), read[i].Version));
        }

        return modules;
    }

    private static ScenarioSettings SettingsOf(string path, ScenarioSettingsJson? read) =>
        read is null
            ? ScenarioSettings.Default
            : new ScenarioSettings(
                AtLeast(
                    path, "settings.checkpointInterval", read.CheckpointInterval, 1,
                    ScenarioSettings.DefaultCheckpointInterval),
                AtLeast(
                    path, "settings.hitchBudgetMicroseconds", read.HitchBudgetMicroseconds, 1,
                    ScenarioSettings.DefaultHitchBudgetMicroseconds),
                AtLeast(path, "settings.hitchLimit", read.HitchLimit, 0, ScenarioSettings.DefaultHitchLimit),
                AtLeast(path, "settings.pageSize", read.PageSize, 1, ScenarioSettings.DefaultPageSize),
                AtLeast(
                    path, "settings.maximumEntities", read.MaximumEntities, 1,
                    ScenarioSettings.DefaultMaximumEntities),
                read.WorkerThreads is null
                    ? ScenarioSettings.DefaultWorkerThreads
                    : AtLeast(path, "settings.workerThreads", read.WorkerThreads, least: 1));
}
