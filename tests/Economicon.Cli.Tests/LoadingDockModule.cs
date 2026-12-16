// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli.Tests;

/// <summary>
/// A second pack loaded beside the mod, bringing a table store of its bays, a component for the pallets
/// standing on it and one system that fills both with what the pack was loaded with. A snapshot taken with
/// the pack holds a store a snapshot taken without it has not; two taken with it loaded different crates
/// part at every bay, which is more differences than one page lists; and two taken with it loaded different
/// pallets part at an entity rather than at a row.
/// </summary>
internal sealed class LoadingDockModule(long cratesABay = 0, int pallets = 0) : IModule
{
    /// <summary>How many bays the dock has: more than one page of a diff lists.</summary>
    public const int Bays = 25;

    /// <summary>The store's one column: how many crates each bay holds.</summary>
    public const int CratesColumn = 0;

    /// <summary>The ID of the pack's store, which is what a diff lists it under.</summary>
    public static NamespacedId Dock { get; } = new("dock:bays");

    /// <summary>The ID of the pack's component, which is the store a pallet's difference is listed in.</summary>
    public static NamespacedId Pallet { get; } = new("dock:pallet");

    /// <summary>The ID of the pack's system, which is what fills its bays.</summary>
    public static NamespacedId Stacking { get; } = new("dock:stacking");

    public NamespacedId Id { get; } = new("dock:pack");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var dock = builder.AddTableStore(Dock, Bays, typeof(long));
        var pallet = builder.AddComponent<long>(Pallet);
        var stacker = new Stacker(dock, cratesABay, pallet, builder.AddArchetype(pallet), pallets);
        builder.AddSystem(
            new SystemDeclaration(Stacking, SystemPhase.Update, stacker)
            {
                // A spawn writes every component of its entity's archetype, so the pallet is declared
                // beside the store the bays are filled in.
                Writes = [Dock, Pallet],
            });
    }

    // Every bay holds what the pack was loaded with, written each tick because a store's state is a system's
    // to write and registration leaves it at zero. The pallets go up in the first tick, each holding its own
    // number so that what a pallet holds does not depend on how the dock was loaded.
    private sealed class Stacker(
        TableStore dock, long cratesABay, Component<long> pallet, Archetype standing, int pallets) : ISystem
    {
        public void Run(in SystemContext context)
        {
            var crates = dock.Write<long>(CratesColumn);
            for (var bay = 0; bay < crates.Length; bay++)
            {
                crates[bay] = cratesABay;
            }

            if (context.Tick != 0)
            {
                return;
            }

            for (var number = 0; number < pallets; number++)
            {
                context.Spawn(standing).Set(pallet, number);
            }
        }
    }
}
