// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module whose one system reads the engine's rejection event type by its ID alone, as a pack that reacts
/// to refused orders does, and notes every rejection it can read with the tick it read it in.
/// </summary>
/// <param name="seen">What the system notes: the tick it ran in and the rejection it read.</param>
/// <param name="phase">The phase the reading system runs in.</param>
internal sealed class RejectionsModule(
    List<(long Tick, CommandRejected Rejection)> seen, SystemPhase phase = SystemPhase.Update) : IModule
{
    /// <summary>The ID of the system that reads the rejections.</summary>
    internal const string Reader = "c:rejection-reader";

    public NamespacedId Id => new("c:rejections");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>The engine's rejection type as the world built last holds it, for a test reading it as a host.</summary>
    internal WorldEvent<CommandRejected>? Made { get; private set; }

    public void Register(ModuleBuilder builder)
    {
        var rejected = builder.GetEventType<CommandRejected>(new NamespacedId(CommandRejections.EventType));
        Made = rejected;
        builder.AddSystem(new SystemDeclaration(
            new NamespacedId(Reader),
            phase,
            new ContextSystem((in SystemContext context) =>
            {
                foreach (var rejection in rejected.PublishedThisTick)
                {
                    seen.Add((context.Tick, rejection));
                }
            })));
    }
}
