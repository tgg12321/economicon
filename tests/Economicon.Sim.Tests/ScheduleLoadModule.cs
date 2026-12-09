// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A small world in the shape of the `schedule-load` benchmark: systems that do nothing, spread evenly over
/// the five phases a module may use, each chained after the system before it in its phase. What a tick of it
/// does is all the world's own work - the log context, the zone, the timing and the metric sample - so an
/// allocation test over it measures the tick and nothing else.
/// </summary>
internal sealed class ScheduleLoadModule : IModule
{
    private readonly int _systems;

    internal ScheduleLoadModule(int systems) => _systems = systems;

    public NamespacedId Id { get; } = new("engine:scheduleload");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        var nothing = new NothingSystem();
        for (var at = 0; at < _systems; at++)
        {
            var phase = PhaseCountingModule.Phases[at % PhaseCountingModule.Phases.Length];
            var id = new NamespacedId(FormattableString.Invariant($"engine:load{at:D4}"));
            var earlier = at < PhaseCountingModule.Phases.Length
                ? []
                : new[] { new NamespacedId(FormattableString.Invariant($"engine:load{at - PhaseCountingModule.Phases.Length:D4}")) };
            builder.AddSystem(new SystemDeclaration(id, phase, nothing) { After = earlier });
        }
    }
}
