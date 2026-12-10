// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// What the modules of a world being built registered for its commands: the actions and the command types,
/// each under its own <c>pack:name</c>, and the stores their actions declared, which the engine's command
/// step declares in turn because it is the step that runs them.
/// </summary>
internal sealed class RegisteredCommands(EntityIdAllocator entities)
{
    /// <summary>
    /// The IDs of the world being built, which a command type that names an entity asks whether the entity
    /// its payload named is alive.
    /// </summary>
    internal EntityIdAllocator Entities { get; } = entities;

    /// <summary>
    /// The engine's own rejection reasons, read into IDs once for the world being built: a tick never builds
    /// the text of one, and the assembly holds no static state a world could reach (the determinism rule).
    /// </summary>
    internal NamespacedId NoSuchCommandType { get; } = new(CommandRejections.NoSuchCommandType);

    internal NamespacedId UnreadablePayload { get; } = new(CommandRejections.UnreadablePayload);

    internal NamespacedId NoSuchEntity { get; } = new(CommandRejections.NoSuchEntity);

    internal List<CommandType> Types { get; } = [];

    /// <summary>
    /// Each action in registration order, with the module that registered it and the stores it declared:
    /// what a shared-ID error names, and what the world's store check holds each action to.
    /// </summary>
    internal List<CommandRegistration> Actions { get; } = [];

    /// <summary>
    /// Adds every store the world's actions declared to <paramref name="reads"/> and
    /// <paramref name="writes"/>: what the engine's command step declares, because it is the step that runs
    /// them. A store two actions named is in there twice, which grants and marks it the same way once.
    /// </summary>
    internal void CollectActionStores(List<NamespacedId> reads, List<NamespacedId> writes)
    {
        foreach (var action in Actions)
        {
            reads.AddRange(action.Reads);
            writes.AddRange(action.Writes);
        }
    }

    /// <summary>
    /// Refuses an ID two actions or two command types were registered under. The two kinds are counted
    /// apart: a module names its action and the command type that runs it alike (<c>a:post</c> runs
    /// <c>a:post</c>), and nothing looks one up as the other.
    /// </summary>
    /// <exception cref="WorldLoadException">Two actions, or two command types, share an ID.</exception>
    internal void RefuseAnIdTwoRegistrationsHave()
    {
        RefuseASharedId("action", Actions);

        var types = new CommandRegistration[Types.Count];
        for (var i = 0; i < types.Length; i++)
        {
            types[i] = new CommandRegistration(Types[i].Id, Types[i].Module);
        }

        RefuseASharedId("command type", types);
    }

    private static void RefuseASharedId(string kind, IReadOnlyList<CommandRegistration> registered)
    {
        var ids = new NamespacedId[registered.Count];
        var modules = new NamespacedId[ids.Length];
        for (var i = 0; i < ids.Length; i++)
        {
            ids[i] = registered[i].Id;
            modules[i] = registered[i].Module;
        }

        // Sorted, so two registrations sharing an ID land next to each other.
        Array.Sort(ids, modules);
        for (var i = 1; i < ids.Length; i++)
        {
            if (ids[i] == ids[i - 1])
            {
                // The two modules in ID order: equal IDs sort in either order, and what a host prints may not
                // depend on which module happened to register first.
                var left = modules[i - 1];
                var right = modules[i];
                throw new WorldLoadException(
                    $"Two {kind}s have the {kind} ID '{ids[i]}': one from module "
                    + $"'{(left <= right ? left : right)}' and one from module "
                    + $"'{(left <= right ? right : left)}'.");
            }
        }
    }
}
