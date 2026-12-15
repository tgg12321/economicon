// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.Metrics;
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

    /// <summary>The mod's module ID, which a scenario file of the mod's own names it by.</summary>
    public const string Named = $"{Pack}:stockroom";

    /// <summary>
    /// The mod's own metric series: how many crates a tick's delivery brought in, counted through the same
    /// instruments the engine's own modules count through.
    /// </summary>
    public const string CratesDelivered = $"{Pack}:crates";

    // The pack every name the mod brings is in: its module, its store, its system and its metric series.
    private const string Pack = "testmod";

    private const int Shelves = 4;

    /// <summary>
    /// What one delivery brings in all: one crate for the first shelf, two for the second, and so on, which
    /// is what the series is sampled at on a tick that has a delivery and nothing on a tick between two.
    /// </summary>
    public const int CratesADelivery = Shelves * (Shelves + 1) / 2;

    // Most ticks bring nothing, so the store's hash stands still between two deliveries.
    private const int TicksBetweenDeliveries = 3;

    /// <summary>The ID of the mod's table store, which is what the world's hash trail lists it under.</summary>
    public static NamespacedId Stock { get; } = new("testmod:stock");

    /// <summary>The ID of the system that takes deliveries into the stockroom.</summary>
    public static NamespacedId System { get; } = new("testmod:delivery");

    public NamespacedId Id { get; } = new(Named);

    /// <summary>
    /// The mod's own version, which a host may build the module at: a peered run hands each peer its own
    /// module, so a catalog that hands one peer another version is how a mod's version drifting between two
    /// players is played out.
    /// </summary>
    public ModuleVersion Version { get; init; } = new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>
    /// Registers the stockroom for the world being built, which makes and owns it, and adds the delivery
    /// system over it as a system of <c>Update</c>.
    /// </summary>
    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var stock = builder.AddTableStore(Stock, Shelves, typeof(long));
        var crates = builder.Metrics.CreateMeter(Pack).CreateCounter<long>(CratesDelivered);
        builder.AddSystem(new SystemDeclaration(System, SystemPhase.Update, new Delivery(stock, crates))
        {
            Writes = declaresItsWrite ? [Stock] : [],
        });
    }

    // Every delivery puts one crate more on a shelf than on the shelf before it, so no two shelves and no
    // two deliveries leave the store the same.
    private sealed class Delivery(TableStore stock, Counter<long> delivered) : ISystem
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

            delivered.Add(CratesADelivery);
        }
    }
}
