// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The engine module that runs the <c>diag-load</c> scenario: ten systems in <c>Update</c>, each a hundredth
/// of the load. A host builds a world from it - <c>econ diag</c>, the benchmark suite, a test - and a mod that
/// wants to run beside it names this module's ID as a dependency and its systems' IDs in a constraint.
/// </summary>
public sealed class DiagModule : IModule
{
    /// <summary>The pack every name the load brings is in: its module, its systems and its metric series.</summary>
    internal const string Pack = "diag";

    /// <summary>
    /// The zones one tick of a world of this module closes: the load's own, the one the world opens around
    /// each of the load's systems, and the one around the engine's command step, which every world has.
    /// </summary>
    internal const int ZonesPerTick = DiagLoad.ZonesPerTick + DiagLoad.SystemCount + 1;

    /// <summary>
    /// The log lines one tick of a world of this module writes: what the limit of that world's log must
    /// allow for the load to write them all. A host that runs the load below its log's limit, as the
    /// benchmark does, hands the log a limit above this.
    /// </summary>
    public const int LinesPerTick = DiagLoad.LinesPerTick;

    /// <summary>The module's ID: what a mod names to depend on it.</summary>
    public NamespacedId Id { get; } = new($"{Pack}:load");

    public ModuleVersion Version => new(1, 0, 0);

    /// <summary>Nothing: the load is the engine's own and reads no other module's parts.</summary>
    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>
    /// Makes the load for the world being built - its instruments are that world's - and adds its systems.
    /// Their IDs end in the system's number, so the one order the schedule has for them is 0 to 9 and the
    /// load needs no constraint of its own.
    /// </summary>
    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var load = new DiagLoad(builder.Profiler, builder.Metrics, builder.Log);
        for (var system = 0; system < DiagLoad.SystemCount; system++)
        {
            builder.AddSystem(
                new SystemDeclaration(load.SystemId(system), SystemPhase.Update, new DiagSystem(load, system)));
        }
    }

    // One of the load's ten systems: which of them it is, and the load they share.
    private sealed class DiagSystem(DiagLoad load, int system) : ISystem
    {
        public void Run(in SystemContext context) => load.RunSystem(system);
    }
}
