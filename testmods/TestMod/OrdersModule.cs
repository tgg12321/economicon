// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace TestMod;

/// <summary>
/// How the stand-in mod's entities join a world: a module of its own pack that registers the mod's
/// <see cref="Order"/> component and one system over the bench of orders, which places new ones and takes
/// finished ones off through the world's command buffer. Both go through the public API of Economicon.Core
/// and Economicon.Sim, which is all a mod has: the world hands out and takes back the entity IDs, applies the
/// mod's commands in its own sorted order, hashes the mod's component into its trail, and holds the mod's
/// system to the stores it declared, as it does the engine's own.
/// </summary>
public sealed class OrdersModule : IModule
{
    /// <summary>How many orders the mod's system places a tick, and how many finished ones it takes off.</summary>
    public const int OrdersPerTick = 3;

    /// <summary>How many ticks an order stays on the bench before the system takes it off.</summary>
    public const int TicksAnOrderTakes = 2;

    /// <summary>The ID of the mod's component, which is what the world's hash trail lists it under.</summary>
    public static NamespacedId OrderId { get; } = new("testmod:order");

    /// <summary>The ID of the system that places and takes off the orders.</summary>
    public static NamespacedId System { get; } = new("testmod:orders");

    public NamespacedId Id { get; } = new("testmod:workbench");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>
    /// Registers the bench for the world being built, which makes and owns its component and its table, and
    /// adds the system over it as a system of <c>Update</c>.
    /// </summary>
    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var workbench = new Workbench(builder);

        // A spawn and a removal write every component of their entity's archetype, so the one component an
        // order has is what the system declares to write; reading the orders it walks goes with that write.
        builder.AddSystem(new SystemDeclaration(System, SystemPhase.Update, new Orders(workbench))
        {
            Writes = [OrderId],
        });
    }

    // The bench as a system: the world hands it the tick it is running.
    private sealed class Orders(Workbench workbench) : ISystem
    {
        public void Run(in SystemContext context) => workbench.RunTick(in context);
    }
}
