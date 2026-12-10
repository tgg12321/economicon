// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace TestMod;

/// <summary>
/// The stand-in mod's own world state: a stockroom of a few shelves, kept in a table store the mod registers
/// under its own pack, and a system that takes a delivery into it every few ticks. Both go through the
/// public API of Economicon.Core and Economicon.Sim, which is all a mod has: the world hashes the store into
/// its trail and holds the system to the stores it declared, as it does the engine's own.
/// </summary>
/// <param name="declaresItsWrite">
/// Whether the delivery system declares that it writes the stockroom. A mod that forgets to is the mistake
/// the world's access check exists to catch, so the stand-in can be built with it.
/// </param>
public sealed class StockroomModule(bool declaresItsWrite = true) : IModule
{
    /// <summary>The store's one column: how many crates each shelf holds.</summary>
    public const int CratesColumn = 0;

    private const int Shelves = 4;

    // Most ticks bring nothing, so the store's hash stands still between two deliveries.
    private const int TicksBetweenDeliveries = 3;

    /// <summary>The ID of the mod's table store, which is what the world's hash trail lists it under.</summary>
    public static NamespacedId Stock { get; } = new("testmod:stock");

    /// <summary>The ID of the system that takes deliveries into the stockroom.</summary>
    public static NamespacedId System { get; } = new("testmod:delivery");

    public NamespacedId Id { get; } = new("testmod:stockroom");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>
    /// Registers the stockroom for the world being built, which makes and owns it, and adds the delivery
    /// system over it as a system of <c>Update</c>.
    /// </summary>
    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var stock = builder.AddTableStore(Stock, Shelves, typeof(long));
        builder.AddSystem(new SystemDeclaration(System, SystemPhase.Update, new Delivery(stock))
        {
            Writes = declaresItsWrite ? [Stock] : [],
        });
    }

    // Every delivery puts one crate more on a shelf than on the shelf before it, so no two shelves and no
    // two deliveries leave the store the same.
    private sealed class Delivery(TableStore stock) : ISystem
    {
        public void Run(in SystemContext context)
        {
            if (context.Tick % TicksBetweenDeliveries != 0)
            {
                return;
            }

            var crates = stock.Write<long>(CratesColumn);
            for (var shelf = 0; shelf < crates.Length; shelf++)
            {
                crates[shelf] = checked(crates[shelf] + shelf + 1);
            }
        }
    }
}
