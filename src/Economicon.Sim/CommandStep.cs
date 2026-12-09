// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The engine's step that applies a tick's commands: the front of the queue, in apply order, each through
/// the command type a module registered under its type ID. Every world has it, and it runs before any
/// module's system of the ApplyCommands phase, so those systems see the tick's commands already applied.
/// </summary>
internal sealed class CommandStep : ISystem
{
    private const string StepId = "engine:apply-commands";
    private const string EngineModule = "engine:commands";

    private readonly CommandQueue _queue;

    // The registered command types and their IDs side by side, in ID order: a command's type is found by a
    // binary search and no dictionary is asked.
    private readonly NamespacedId[] _typeIds;
    private readonly CommandType[] _types;

    private CommandStep(CommandQueue queue, NamespacedId[] typeIds, CommandType[] types)
    {
        _queue = queue;
        _typeIds = typeIds;
        _types = types;
    }

    /// <summary>
    /// The step as the schedule takes it, for a world whose modules registered <paramref name="registered"/>
    /// and <paramref name="moduleSystems"/>. It is ordered before every one of those systems that is in its
    /// phase by the schedule's own before constraints, so nothing about the run order is special to it, and
    /// it is timed, profiled and named in log lines as any step is. It declares the stores the actions
    /// declared, because the actions run inside it.
    /// </summary>
    internal static SystemRegistration For(
        CommandQueue queue, RegisteredCommands registered, List<SystemRegistration> moduleSystems)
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

        var step = new SystemDeclaration(
            new NamespacedId(StepId), SystemPhase.ApplyCommands, new CommandStep(queue, typeIds, types))
        {
            Before = before,
            Reads = registered.ActionReads,
            Writes = registered.ActionWrites,
        };
        return new SystemRegistration(step, new NamespacedId(EngineModule), isEngineStep: true);
    }

    public void Run(in SystemContext context)
    {
        var applied = 0;
        while (applied < _queue.Count)
        {
            var command = _queue[applied];
            if (command.TargetTick != context.Tick)
            {
                break;
            }

            // A command of a type no module registered applies nothing.
            var type = Array.BinarySearch(_typeIds, command.Type);
            if (type >= 0)
            {
                _types[type].Apply(in context, command.Payload);
            }

            applied++;
        }

        _queue.RemoveFirst(applied);
    }
}
