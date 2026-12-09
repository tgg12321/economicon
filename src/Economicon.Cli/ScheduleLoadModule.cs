// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The engine module that runs the <c>schedule-load</c> scenario: two hundred systems that do nothing, spread
/// evenly over the five phases a module may use and chained in pairs. A tick of its world is therefore the
/// world's own per-system work and nothing else - the log context, a zone, a clock reading and the tick's
/// metric sample - which is what the scenario measures. Working the order out is load-time work with no
/// budget; a tick never sorts anything. Public so a host can build a world from it - the benchmark suite
/// and a test do - as <see cref="DiagModule"/> is.
/// </summary>
public sealed class ScheduleLoadModule : IModule
{
    /// <summary>
    /// The systems the module registers: the two hundred the scenario is defined at (goal.md,
    /// *Performance*).
    /// </summary>
    public const int Systems = 200;

    /// <summary>The pack the scenario, this module and its systems are all named in.</summary>
    private const string Pack = EngineSuite.Name;

    // The phases a module may register a system in, in the order a tick runs them: every one but
    // ApplyStructuralChanges, which is the engine's own and which a module's system may not take.
    private static readonly SystemPhase[] Phases =
    [
        SystemPhase.ApplyCommands,
        SystemPhase.PreUpdate,
        SystemPhase.Update,
        SystemPhase.PostUpdate,
        SystemPhase.Publish,
    ];

    public NamespacedId Id { get; } = new($"{Pack}:schedule-load");

    public ModuleVersion Version => new(1, 0, 0);

    /// <summary>Nothing: the load is the engine's own and reads no other module's parts.</summary>
    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>
    /// Adds the load's systems. They share one instance, because a system that does nothing holds nothing:
    /// what the scenario measures is the world's work around them, not theirs.
    /// </summary>
    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var nothing = new NothingSystem();
        for (var system = 0; system < Systems; system++)
        {
            builder.AddSystem(
                new SystemDeclaration(SystemId(system), Phases[system % Phases.Length], nothing)
                {
                    After = After(system),
                });
        }
    }

    // The ID text is zero-padded to the width of the count, so a system's place in ordinal ID order is its
    // number: the schedule's tie-break then runs them in the order a reader of the report expects.
    private static NamespacedId SystemId(int system) =>
        new(FormattableString.Invariant($"{Pack}:system{system:D3}"));

    // Half the systems carry a constraint, so the sort has real work to do and a dropped constraint shows: a
    // system at an even place in its phase runs after the one at the place above it, which turns each pair
    // around. Nothing orders one pair against another, so the pairs themselves fall in ID order. The other
    // shapes considered are in progress.md (T8).
    private static IReadOnlyList<NamespacedId> After(int system) =>
        (system / Phases.Length) % 2 == 0 ? [SystemId(system + Phases.Length)] : [];

    // A system that does nothing: the scenario is about what the world costs per system, not what a system
    // costs.
    private sealed class NothingSystem : ISystem
    {
        public void Run(in SystemContext context)
        {
        }
    }
}
