// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace TestMod;

/// <summary>
/// How the stand-in mod joins the engine's whole-system load: a module of its own pack that depends by ID on
/// the engine module running <c>core-load</c> and adds the workshop's night shift to that world - a table
/// store of its stations, an entity component for the crates it stacks, the archetype those crates live in,
/// and one system placed after one of the load's visit systems and before another. It names the engine's
/// module and systems by their IDs alone, through the public API of Economicon.Core and Economicon.Sim,
/// which is all a mod has: the world runs the mod's system where it asked, hashes the mod's store and
/// component into its trail, and holds the mod's system to the stores it declared, as it does the engine's.
/// </summary>
public sealed class NightShiftModule : IModule
{
    // The pack every name the mod brings is in: its module, its store, its component and its system.
    private const string Pack = "testmod";

    /// <summary>The store's one column: what each station of the shift has tallied.</summary>
    public const int TalliedColumn = 0;

    /// <summary>The stations of the shift, which are the rows of its store.</summary>
    public const int Stations = 6;

    /// <summary>
    /// The crates the shift stacks in the world's first tick, each an entity of the mod's own archetype.
    /// Not a multiple of the stations, so the crates of a station are not all the same number.
    /// </summary>
    public const int Crates = 14;

    // What the first crate holds, far above anything a station tallies in the ticks a test or a pass runs,
    // so no two values of the world are the same number by accident.
    private const long FirstCrate = 1_000;

    // The engine module whose load the shift runs in, and the two of its systems the shift goes between. A
    // mod knows them by ID and not by code: nothing of the engine's is referenced here.
    private static readonly NamespacedId EngineLoad = new("engine:core-load");

    // The last two of the load's ten visit systems: the schedule takes the lowest system ID wherever the
    // constraints leave a choice, so a pack whose ID starts with "testmod" would otherwise run after every
    // one of them. Running before the last is a placement only the constraint gives (WorkshopModule).
    private static readonly NamespacedId RunsAfter = new("engine:core-load-visit-8");
    private static readonly NamespacedId RunsBefore = new("engine:core-load-visit-9");

    /// <summary>The ID of the mod's table store, which is what the world's hash trail lists it under.</summary>
    public static NamespacedId Tally { get; } = new($"{Pack}:station-tally");

    /// <summary>The ID of the mod's entity component, which the trail lists its store under.</summary>
    public static NamespacedId Crate { get; } = new($"{Pack}:crate");

    /// <summary>The ID of the system the shift runs as, which is what the world's reported order holds.</summary>
    public static NamespacedId System { get; } = new($"{Pack}:night-shift");

    /// <summary>The mod's module ID: the pack a load error names when the engine's module is not there.</summary>
    public NamespacedId Id { get; } = new($"{Pack}:nights");

    /// <summary>The mod's own version, which is not the engine's: a pack versions itself.</summary>
    public ModuleVersion Version => new(4, 2, 0);

    /// <summary>The engine module the shift runs inside: without it the world fails to load.</summary>
    public IReadOnlyList<NamespacedId> DependsOn { get; } = [EngineLoad];

    /// <summary>
    /// Registers the shift's store, component and archetype for the world being built - they are that
    /// world's - and adds the shift as a system of <c>Update</c>, between the two engine systems it named.
    /// </summary>
    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var tally = builder.AddTableStore(Tally, Stations, typeof(long));
        var crate = builder.AddComponent<long>(Crate);
        var shift = new NightShift(tally, crate, builder.AddArchetype(crate), builder.AddQuery(crate));
        builder.AddSystem(new SystemDeclaration(System, SystemPhase.Update, shift)
        {
            After = [RunsAfter],
            Before = [RunsBefore],

            // A spawn writes every component of its entity's archetype, so the one component a crate has is
            // declared beside the store the stations are tallied in.
            Writes = [Tally, Crate],
        });
    }

    // The shift: the first tick stacks the crates, and every tick tallies the stations and adds what each
    // station tallied to the crates standing at it.
    private sealed class NightShift(
        TableStore tally, Component<long> crate, Archetype crates, EntityQuery stacked) : ISystem
    {
        public void Run(in SystemContext context)
        {
            if (context.Tick == 0)
            {
                Stack(in context);
            }

            // The tick's own number is in what every station tallies, so no two ticks leave the store the
            // same and a tick that was skipped or run twice shows in the world's hash.
            var tallied = tally.Write<long>(TalliedColumn);
            for (var station = 0; station < tallied.Length; station++)
            {
                tallied[station] = checked(tallied[station] + station + 1 + context.Tick);
            }

            foreach (var rows in stacked)
            {
                var counts = crate.Write(rows);
                for (var row = 0; row < counts.Length; row++)
                {
                    counts[row] = checked(counts[row] + tallied[row % tallied.Length]);
                }
            }
        }

        // The crates go on the floor through the world's own command buffer, as any entity a system spawns
        // does: the world applies them at the end of the tick that stacked them, so the shift adds to what
        // they hold from the tick after it.
        private void Stack(in SystemContext context)
        {
            for (var number = 0; number < Crates; number++)
            {
                context.Spawn(crates).Set(crate, FirstCrate + number);
            }
        }
    }
}
