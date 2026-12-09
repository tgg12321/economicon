// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// Builds a <see cref="World"/> from its modules and the things the host gives that one world: its seed, the
/// clock to time its work by, the log, metric sampler and profiler its systems write into, and how many
/// entity IDs it may hold. The modules may be handed in any order: the builder calls each one's
/// <see cref="IModule.Register"/> after the modules it depends on, and breaks a tie by module ID, so the same
/// modules always register in the same order. Anything wrong with them is a <see cref="WorldLoadException"/>
/// and no world is returned.
/// </summary>
public sealed class WorldBuilder
{
    private readonly IReadOnlyList<IModule> _modules;

    /// <summary>Declares a world's modules; nothing registers until <see cref="Build"/> is called.</summary>
    public WorldBuilder(IReadOnlyList<IModule> modules)
    {
        ArgumentNullException.ThrowIfNull(modules);
        _modules = modules;
    }

    /// <summary>The world's random root: every draw any of its systems takes is keyed by it.</summary>
    public required WorldSeed Seed { get; init; }

    /// <summary>
    /// The clock the world times its work by. The host hands it in, so no simulation assembly reads a clock
    /// itself and a test can hand in one that stands still.
    /// </summary>
    public required TimeProvider Time { get; init; }

    /// <summary>The log the world's lines go to, with the tick and system of each line set by the world.</summary>
    public required JsonLinesLog Log { get; init; }

    /// <summary>The sampler the world's metrics are recorded on and sampled from, one sample a tick.</summary>
    public required MetricSampler Metrics { get; init; }

    /// <summary>The profiler the world's zones are recorded in.</summary>
    public required Profiler Profiler { get; init; }

    /// <summary>
    /// The most entity IDs the world may hold at once: the bound its <see cref="World.Entities"/> is built
    /// with.
    /// </summary>
    public required int MaximumLiveEntityIds { get; init; }

    /// <summary>
    /// How many of the latest ticks the world keeps every system's time for, read back through
    /// <see cref="World.GetSystemTime"/>. The world takes the memory for all of them once, so a long run
    /// times its systems without ever allocating.
    /// </summary>
    public required int TimedTickCapacity { get; init; }

    /// <summary>
    /// How many ticks apart the world checks its invariants: every tick at 1, every seventh at 7, and never
    /// at 0, which is what a world built without one does. Whoever builds the world passes it in, so a game
    /// or a scenario chooses how often its rules are checked without the engine holding a constant.
    /// </summary>
    public int CheckInterval { get; init; }

    /// <summary>
    /// Registers every module in dependency order and returns the world they built.
    /// </summary>
    /// <exception cref="WorldLoadException">
    /// Two modules or two systems share an ID, a module depends on one that was not handed in, the
    /// dependencies or a phase's before/after constraints form a cycle, a constraint names a system no module
    /// registered or the phase order contradicts it, a module's system takes the engine's own phase, two
    /// invariants share an ID, or a module threw while it registered, or the world cannot keep
    /// <see cref="TimedTickCapacity"/> ticks of its systems' times or was given a negative
    /// <see cref="CheckInterval"/>. Nothing is built: the world does not exist to be half-loaded.
    /// </exception>
    public World Build()
    {
        // Before any module runs: what the host itself got wrong is not worth running a mod's code for.
        if (TimedTickCapacity < 1)
        {
            throw new WorldLoadException(FormattableString.Invariant(
                $"A world must keep at least one tick of its systems' times, not {TimedTickCapacity}."));
        }

        if (CheckInterval < 0)
        {
            throw new WorldLoadException(FormattableString.Invariant(
                $"A world's check interval is a number of ticks, 0 for one that never checks, not {CheckInterval}."));
        }

        var ordered = ModuleOrder.Of(_modules);
        var systems = new List<SystemRegistration>();
        var parts = new List<PartRegistration>();
        var invariants = new List<InvariantRegistration>();
        foreach (var module in ordered)
        {
            var builder = new ModuleBuilder(module.Id, systems, parts, invariants, Log, Metrics, Profiler);

            // The load boundary for a mod's code: whatever a module throws, the host is told which module it
            // was (the moddability rule: a bad mod fails loudly at load, naming its pack).
            try
            {
                module.Register(builder);
            }
            catch (Exception cause)
            {
                throw new WorldLoadException(
                    $"Module '{module.Id}' failed while it registered: {cause.Message}", cause);
            }
        }

        BuildEveryPart(parts, systems);
        var schedule = Schedule.Of(systems);
        RefuseATimeRingTheWorldCannotHold(schedule.Count);
        return new World(schedule, Invariants.Of(invariants), this);
    }

    // Every part after every module, so a part sees every system of the world it is building for, and in the
    // order the parts were added, which the modules' dependency order already fixes.
    private static void BuildEveryPart(List<PartRegistration> parts, List<SystemRegistration> systems)
    {
        foreach (var registration in parts)
        {
            var builder = new WorldPartBuilder(SeenBy(systems), systems, registration.Module);

            // The same load boundary a module's own code gets: whatever a part throws, the host is told which
            // part it was and which module brought it.
            try
            {
                registration.Part.Build(builder);
            }
            catch (Exception cause)
            {
                throw new WorldLoadException(
                    $"Part '{registration.Part.Id}' of module '{registration.Module}' failed while it built: "
                    + cause.Message,
                    cause);
            }
        }
    }

    // A part's own copy, because a part may add steps while it reads them and a span over a growing list is
    // not safe to hold.
    private static RegisteredSystem[] SeenBy(List<SystemRegistration> systems)
    {
        var seen = new RegisteredSystem[systems.Count];
        for (var i = 0; i < systems.Count; i++)
        {
            var declaration = systems[i].Declaration;
            seen[i] = new RegisteredSystem(declaration.Id, declaration.Phase, systems[i].Module);
        }

        return seen;
    }

    // How many systems registered is not something a host can know before the modules have run, so a capacity
    // it chose being too large for them is a load error like the rest, not a bad argument.
    private void RefuseATimeRingTheWorldCannotHold(int systemCount)
    {
        var times = (long)systemCount * TimedTickCapacity;
        if (times > Array.MaxLength)
        {
            throw new WorldLoadException(string.Create(
                CultureInfo.InvariantCulture,
                $"A world of {systemCount} systems cannot keep {TimedTickCapacity} ticks of their times: "
                + $"that is {times} times, over the {Array.MaxLength} one array holds."));
        }
    }
}
