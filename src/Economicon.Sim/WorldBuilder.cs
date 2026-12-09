// SPDX-License-Identifier: AGPL-3.0-only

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
    /// Registers every module in dependency order and returns the world they built.
    /// </summary>
    /// <exception cref="WorldLoadException">
    /// Two modules or two systems share an ID, a module depends on one that was not handed in, the
    /// dependencies or a phase's before/after constraints form a cycle, a constraint names a system no module
    /// registered or the phase order contradicts it, a module's system takes the engine's own phase, or a
    /// module threw while it registered. Nothing is built: the world does not exist to be half-loaded.
    /// </exception>
    public World Build()
    {
        var ordered = ModuleOrder.Of(_modules);
        var systems = new List<SystemRegistration>();
        foreach (var module in ordered)
        {
            var builder = new ModuleBuilder(module.Id, systems, Log, Metrics, Profiler);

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

        return new World(Schedule.Of(systems), this);
    }
}
