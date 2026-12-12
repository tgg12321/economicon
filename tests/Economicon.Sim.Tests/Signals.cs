// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>What the sim event tests share: the systems that publish and read a signal, and the engine's series.</summary>
internal static class Signals
{
    /// <summary>The engine's series of how many sim events a tick published.</summary>
    internal const string PublishedSeries = "engine:events.published";

    /// <summary>
    /// A system that publishes <paramref name="signals"/> every tick, in that order, through the context it
    /// runs in.
    /// </summary>
    internal static SystemDeclaration Publisher(
        string id,
        WorldEvent<Signal> posted,
        Signal[] signals,
        SystemPhase phase = SystemPhase.Update,
        string? after = null) =>
        new(
            new NamespacedId(id),
            phase,
            new ContextSystem((in SystemContext context) =>
            {
                foreach (var signal in signals)
                {
                    posted.Publish(in context, signal);
                }
            }))
        {
            After = Ids(after),
        };

    /// <summary>A system that notes every signal it can read when it runs, tick after tick.</summary>
    internal static SystemDeclaration Reader(
        string id,
        WorldEvent<Signal> posted,
        List<Signal> seen,
        SystemPhase phase = SystemPhase.Update,
        string? after = null) =>
        new(
            new NamespacedId(id),
            phase,
            new ContextSystem((in SystemContext _) => seen.AddRange(posted.PublishedThisTick)))
        {
            After = Ids(after),
        };

    private static NamespacedId[] Ids(string? id) => id is null ? [] : [new NamespacedId(id)];
}
