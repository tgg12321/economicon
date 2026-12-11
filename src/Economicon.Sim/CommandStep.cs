// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.Metrics;
using Economicon.Core;
using Microsoft.Extensions.Logging;

namespace Economicon.Sim;

/// <summary>
/// The engine's step that applies a tick's commands: the front of the queue, in apply order, each through
/// the command type a module registered under its type ID. Every world has it, and it runs before any
/// module's system of the ApplyCommands phase, so those systems see the tick's commands already applied.
/// A command a validation refuses, or one the engine itself refuses, changes nothing and leaves one line in
/// the world's log with its reason; how many of each the tick had is on the world's metrics.
/// </summary>
internal sealed partial class CommandStep : ISystem
{
    /// <summary>The module the engine registers the command step and the rejection event type under.</summary>
    internal const string EngineModule = "engine:commands";

    private const string StepId = "engine:apply-commands";
    private const string EnginePack = "engine";

    /// <summary>How many of a tick's commands were applied, and how many were rejected.</summary>
    private const string AppliedSeries = "engine:commands.applied";
    private const string RejectedSeries = "engine:commands.rejected";

    private readonly CommandQueue _queue;
    private readonly WorldEvent<CommandRejected> _rejections;
    private readonly RejectedCommands _refused;
    private readonly NamespacedId _noSuchCommandType;
    private readonly JsonLinesLogger _logger;
    private readonly Counter<long> _applied;
    private readonly Counter<long> _rejected;

    // The registered command types and their IDs side by side, in ID order: a command's type is found by a
    // binary search and no dictionary is asked.
    private readonly NamespacedId[] _typeIds;
    private readonly CommandType[] _types;

    private CommandStep(
        CommandQueue queue,
        WorldEvent<CommandRejected> rejections,
        RejectedCommands refused,
        RegisteredCommands registered,
        NamespacedId[] typeIds,
        CommandType[] types,
        JsonLinesLog log,
        MetricSampler metrics)
    {
        _queue = queue;
        _rejections = rejections;
        _refused = refused;
        _noSuchCommandType = registered.NoSuchCommandType;
        _typeIds = typeIds;
        _types = types;
        _logger = log.CreateLogger(EngineModule);

        var meter = metrics.CreateMeter(EnginePack);
        _applied = meter.CreateCounter<long>(AppliedSeries);
        _rejected = meter.CreateCounter<long>(RejectedSeries);
    }

    /// <summary>
    /// The step as the schedule takes it, for a world whose modules registered <paramref name="registered"/>
    /// and <paramref name="moduleSystems"/>. It is ordered before every one of those systems that is in its
    /// phase by the schedule's own before constraints, so nothing about the run order is special to it, and
    /// it is timed, profiled and named in log lines as any step is. It declares the stores the actions
    /// declared, because the actions run inside it.
    /// </summary>
    internal static SystemRegistration For(
        CommandQueue queue,
        WorldEvent<CommandRejected> rejections,
        RejectedCommands refused,
        RegisteredCommands registered,
        List<SystemRegistration> moduleSystems,
        JsonLinesLog log,
        MetricSampler metrics)
    {
        var types = registered.Types.ToArray();
        var typeIds = new NamespacedId[types.Length];
        for (var i = 0; i < types.Length; i++)
        {
            typeIds[i] = types[i].Id;
        }

        Array.Sort(typeIds, types);

        var before = new List<NamespacedId>();
        foreach (var system in moduleSystems)
        {
            if (system.Declaration.Phase == SystemPhase.ApplyCommands)
            {
                before.Add(system.Declaration.Id);
            }
        }

        var reads = new List<NamespacedId>();
        var writes = new List<NamespacedId>();
        registered.CollectActionStores(reads, writes);

        var step = new SystemDeclaration(
            new NamespacedId(StepId),
            SystemPhase.ApplyCommands,
            new CommandStep(queue, rejections, refused, registered, typeIds, types, log, metrics))
        {
            Before = before,
            Reads = reads,
            Writes = writes,
        };
        return new SystemRegistration(step, new NamespacedId(EngineModule), isEngineStep: true);
    }

    public void Run(in SystemContext context)
    {
        var applied = 0;
        var rejected = 0;
        try
        {
            while (applied + rejected < _queue.Count)
            {
                var command = _queue[applied + rejected];
                if (command.TargetTick != context.Tick)
                {
                    break;
                }

                var verdict = VerdictOn(in context, in command);
                if (verdict.IsAccepted)
                {
                    applied++;
                }
                else
                {
                    rejected++;
                    Report(in context, in command, verdict.Reason);
                }
            }
        }
        finally
        {
            // Also when an action threw: a command this tick applied is not the tick that runs again to
            // apply once more, and the command the action threw on is left at the front of the queue, so
            // that tick applies it and the ones behind it exactly once each.
            //
            // Once a tick with the tick's counts: a counter's sample is what the ticks it covers added, so a
            // tick that had no command still costs a count and nothing is recorded per command.
            _applied.Add(applied);
            _rejected.Add(rejected);
            _queue.RemoveFirst(applied + rejected);
        }
    }

    // The reason an agent reads for every refused command: the tick and this step come from the log itself,
    // which the world sets around each system's run.
    [LogMessage(
        LogLevel.Information,
        "Rejected command '{CommandType}' from player slot {PlayerSlot} with sequence {Sequence}: {Reason}")]
    private static partial void CommandRejected(
        JsonLinesLogger logger, string commandType, long playerSlot, long sequence, string reason);

    private ActionVerdict VerdictOn(in SystemContext context, in Command command)
    {
        var type = Array.BinarySearch(_typeIds, command.Type);
        return type < 0
            ? ActionVerdict.RejectedBecause(_noSuchCommandType)
            : _types[type].Apply(in context, command.Payload);
    }

    // The line an agent reads, the event the sim's own packs read, and the list the host reads once the tick
    // closes. Each names the command type and the reason by what the ID already holds - its text for the
    // line and the list, its key for the event, whose payload is a value a tick copies - so a refusal on the
    // tick path builds nothing.
    private void Report(in SystemContext context, in Command command, NamespacedId reason)
    {
        CommandRejected(_logger, command.Type.ToString(), command.PlayerSlot, command.Sequence, reason.ToString());
        _rejections.Publish(
            in context,
            new CommandRejected(
                command.Type.Key, command.PlayerSlot, command.TargetTick, command.Sequence, reason.Key));
        _refused.Add(new RejectedCommand(
            command.TargetTick, command.PlayerSlot, command.Sequence, command.Type, reason));
    }
}
