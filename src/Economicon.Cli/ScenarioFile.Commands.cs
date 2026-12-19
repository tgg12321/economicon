// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;
using Economicon.Sim;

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
        var ofATick = new Dictionary<int, TickOrders>();
        for (var i = 0; i < read.Length; i++)
        {
            var field = FormattableString.Invariant($"commands[{i}]");
            commands[i] = ACommand(path, field, read[i], ticks, slots);
            RefuseMoreThanOneTickCarries(path, field, commands[i], ofATick);
        }

        return commands;
    }

    // What one tick's orders come to as the file is read, so the order that puts a tick over what the
    // session and the world can hold is refused with the rest of the file. Refusing it here is the whole
    // point: the session takes an order as a tick closes, and a refusal there is an exception the run cannot
    // answer - the tick is already under way, and the run folder would be left with a report that has no
    // verdict in it (adversary round 1, finding 2).
    private static void RefuseMoreThanOneTickCarries(
        string path, string field, ScenarioCommand command, Dictionary<int, TickOrders> ofATick)
    {
        ofATick.TryGetValue(command.AfterTick, out var counted);
        var orders = counted.Count + 1;
        var payloadBytes = counted.PayloadBytes + command.Payload.Length;
        ofATick[command.AfterTick] = new TickOrders(orders, payloadBytes);
        if (orders > OnePlayerSession.OrdersOfOneTick)
        {
            throw CannotRead(
                path,
                FormattableString.Invariant(
                    $"'{field}' is order {orders} submitted after tick {command.AfterTick}, and one tick of a run carries {OnePlayerSession.OrdersOfOneTick} orders."));
        }

        if (payloadBytes > OnePlayerSession.PayloadBytesOfOneTick)
        {
            throw CannotRead(
                path,
                FormattableString.Invariant(
                    $"'{field}' takes the orders submitted after tick {command.AfterTick} to {payloadBytes} payload bytes, and one tick of a run carries {OnePlayerSession.PayloadBytesOfOneTick}."));
        }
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

        var type = AnId(path, $"{field}.type", read.Type);
        if (type == new NamespacedId(ContentReloads.CommandType))
        {
            throw CannotRead(path, $"'{field}.type' is '{type}', which only the host may submit after preparing a reload candidate.");
        }

        return new ScenarioCommand(
            slot,
            ASubmitTick(path, $"{field}.afterTick", read.AfterTick, ticks),
            type,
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

        // In long: at the largest int the sum wraps negative and would pass as inside the run.
        var target = (long)after + OnePlayerSession.TurnDelay;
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

                // 0 is a world that never checks its rules, so the least an interval may be is 0 and not 1.
                // A file silent about it leaves the engine's own switch to decide.
                read.CheckInterval is null
                    ? ScenarioSettings.DefaultCheckInterval
                    : AtLeast(path, "settings.checkInterval", read.CheckInterval, least: 0),
                BundleLogLinesOf(path, read.BundleLogLines),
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

    private static int BundleLogLinesOf(string path, int? value)
    {
        var lines = AtLeast(path, "settings.bundleLogLines", value, 0, ScenarioSettings.DefaultBundleLogLines);
        return lines <= ScenarioSettings.MaximumBundleLogLines
            ? lines
            : throw CannotRead(
                path,
                FormattableString.Invariant(
                    $"'settings.bundleLogLines' is {lines}, and the most it may be is {ScenarioSettings.MaximumBundleLogLines}."));
    }

    // How many orders one tick has so far and what their payloads come to: counted in a long, because what
    // a file lists is bounded by nothing this engine chose.
    [StructLayout(LayoutKind.Auto)]
    private readonly record struct TickOrders(int Count, long PayloadBytes);
}
