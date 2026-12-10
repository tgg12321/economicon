// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module whose systems take a known amount of a test's clock when they run, so a test can read back the
/// time the world recorded for each of them. A system's work grows with the tick (its units times the tick
/// number plus one), so one tick's times can be told from another's.
/// </summary>
internal sealed class ClockWorkModule : IModule
{
    private readonly FakeTime _time;
    private readonly (string Id, SystemPhase Phase, long Units)[] _work;

    internal ClockWorkModule(FakeTime time, params (string Id, SystemPhase Phase, long Units)[] work)
    {
        _time = time;
        _work = work;
    }

    public NamespacedId Id { get; } = new("a:clockwork");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>What the system <paramref name="order"/>th in the module's own list takes on tick 0.</summary>
    internal long UnitsOf(int order) => _work[order].Units;

    public void Register(ModuleBuilder builder)
    {
        foreach (var (id, phase, units) in _work)
        {
            builder.AddSystem(new SystemDeclaration(new NamespacedId(id), phase, new ClockWorkSystem(_time, units)));
        }
    }

    private sealed class ClockWorkSystem(FakeTime time, long units) : ISystem
    {
        public void Run(in SystemContext context) => time.Timestamp += units * (context.Tick + 1);
    }
}
