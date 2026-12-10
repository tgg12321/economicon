// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// A pack outside the stand-in mod that reacts to it: it names the mod's sim event type by its ID alone,
/// knowing nothing else about the mod, and its one system notes every dispatch the tick published with the
/// tick it read it in. This is what a mod reading another mod's events looks like. It names the engine's
/// rejection type the same way, so a test reads a refused dispatch as a host does.
/// </summary>
/// <param name="seen">What the system notes: the tick it ran in and the dispatch it read.</param>
internal sealed class CrateWatchModule(List<(long Tick, Dispatched Dispatch)> seen) : IModule
{
    public NamespacedId Id { get; } = new("watcher:crates");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>The mod's event type as the world built last holds it, for a test reading it as a host.</summary>
    internal WorldEvent<Dispatched>? Dispatches { get; private set; }

    /// <summary>The engine's rejection type as the world built last holds it.</summary>
    internal WorldEvent<CommandRejected>? Rejections { get; private set; }

    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var dispatched = builder.GetEventType<Dispatched>(DispatchModule.Dispatched);
        Dispatches = dispatched;
        Rejections = builder.GetEventType<CommandRejected>(new NamespacedId(CommandRejections.EventType));
        builder.AddSystem(new SystemDeclaration(
            new NamespacedId("watcher:watching"),
            SystemPhase.Update,
            new WatchingSystem(dispatched, seen)));
    }

    private sealed class WatchingSystem(
        WorldEvent<Dispatched> dispatched, List<(long Tick, Dispatched Dispatch)> seen) : ISystem
    {
        public void Run(in SystemContext context)
        {
            foreach (var dispatch in dispatched.PublishedThisTick)
            {
                seen.Add((context.Tick, dispatch));
            }
        }
    }
}
