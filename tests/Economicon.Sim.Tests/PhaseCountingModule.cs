// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.Metrics;
using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module with one system in each of the five phases a module may use, all adding 1 to one counter of the
/// world's sampler: what a test needs to show that a tick's sample holds what every phase of that tick
/// recorded, the last phase included.
/// </summary>
internal sealed class PhaseCountingModule : IModule
{
    /// <summary>The series the five systems count on.</summary>
    internal const string Counter = "a:phaseruns";

    /// <summary>The phases the module puts a system in, in the order a tick runs them.</summary>
    internal static readonly SystemPhase[] Phases =
    [
        SystemPhase.ApplyCommands,
        SystemPhase.PreUpdate,
        SystemPhase.Update,
        SystemPhase.PostUpdate,
        SystemPhase.Publish,
    ];

    public NamespacedId Id { get; } = new("a:phasecounting");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        var runs = builder.Metrics.CreateMeter("a:phasecounting").CreateCounter<long>(Counter);
        var system = new AddingSystem(runs);
        foreach (var phase in Phases)
        {
            var id = new NamespacedId("a:" + phase.ToString().ToLowerInvariant());
            builder.AddSystem(new SystemDeclaration(id, phase, system));
        }
    }

    private sealed class AddingSystem(Counter<long> runs) : ISystem
    {
        public void Run(in SystemContext context) => runs.Add(1);
    }
}
