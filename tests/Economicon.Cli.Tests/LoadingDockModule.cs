// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli.Tests;

/// <summary>
/// A second pack loaded beside the mod, bringing one table store of its own and a system that keeps every
/// bay of it holding the crates the pack was loaded with. A snapshot taken with the pack holds a store a
/// snapshot taken without it has not, and two snapshots taken with it loaded differently part at every bay,
/// which is more differences than one page of a diff holds.
/// </summary>
internal sealed class LoadingDockModule(long cratesABay = 0) : IModule
{
    /// <summary>How many bays the dock has: more than one page of a diff lists.</summary>
    public const int Bays = 25;

    /// <summary>The store's one column: how many crates each bay holds.</summary>
    public const int CratesColumn = 0;

    /// <summary>The ID of the pack's store, which is what a diff lists it under.</summary>
    public static NamespacedId Dock { get; } = new("dock:bays");

    /// <summary>The ID of the pack's system, which is what fills its bays.</summary>
    public static NamespacedId Stacking { get; } = new("dock:stacking");

    public NamespacedId Id { get; } = new("dock:pack");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var dock = builder.AddTableStore(Dock, Bays, typeof(long));
        builder.AddSystem(
            new SystemDeclaration(Stacking, SystemPhase.Update, new Stacker(dock, cratesABay))
            {
                Writes = [Dock],
            });
    }

    // Every bay holds what the pack was loaded with, written each tick because a store's state is a system's
    // to write and registration leaves it at zero.
    private sealed class Stacker(TableStore dock, long cratesABay) : ISystem
    {
        public void Run(in SystemContext context)
        {
            var crates = dock.Write<long>(CratesColumn);
            for (var bay = 0; bay < crates.Length; bay++)
            {
                crates[bay] = cratesABay;
            }
        }
    }
}
