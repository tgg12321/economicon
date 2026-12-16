// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.Metrics;
using System.Globalization;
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
    /// <summary>The store's first column: how many crates each shelf holds.</summary>
    public const int CratesColumn = 0;

    /// <summary>
    /// The store's second column at version 2: how many crates the shelf has taken in all told, which
    /// version 1 of the stockroom did not keep.
    /// </summary>
    public const int TakenInColumn = 1;

    /// <summary>The version of the stockroom that keeps <see cref="TakenInColumn"/>.</summary>
    public const int SecondVersion = 2;

    /// <summary>The version of the stockroom that keeps the crates on each shelf and nothing else.</summary>
    public const int FirstVersion = 1;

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

    /// <summary>
    /// Which version of its stockroom the mod registers: version 2 keeps what each shelf has taken in all
    /// told beside the crates on it, and brings a stockroom saved at version 1 up to it through a migration
    /// of the mod's own. A host builds the mod at the version the run is of, as a later build of the mod
    /// would ship it.
    /// </summary>
    public int StoreVersion { get; init; } = FirstVersion;

    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>
    /// Registers the stockroom for the world being built, which makes and owns it, and adds the delivery
    /// system over it as a system of <c>Update</c>.
    /// </summary>
    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        if (StoreVersion is not (FirstVersion or SecondVersion))
        {
            throw new InvalidOperationException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The stockroom is at version {FirstVersion} or {SecondVersion}, and this module was "
                    + $"built at version {StoreVersion}."));
        }

        var stock = StoreVersion == SecondVersion
            ? builder.AddTableStore(Stock, Shelves, typeof(long), typeof(long))
            : builder.AddTableStore(Stock, Shelves, typeof(long));
        builder.VersionStore(stock, StoreVersion);
        if (StoreVersion == SecondVersion)
        {
            builder.MigrateStore(stock, fromVersion: FirstVersion, BroughtUpToTheSecondVersion);
        }

        var crates = builder.Metrics.CreateMeter(Pack).CreateCounter<long>(CratesDelivered);
        var delivery = new Delivery(stock, crates, keepsWhatEachShelfTookIn: StoreVersion == SecondVersion);
        builder.AddSystem(new SystemDeclaration(System, SystemPhase.Update, delivery)
        {
            Writes = declaresItsWrite ? [Stock] : [],
        });
    }

    // A stockroom saved at version 1 holds no record of what a shelf took in, so the step works the column
    // out from what the save does hold: the crates on the shelf are all it is known to have taken in.
    private static TableStore BroughtUpToTheSecondVersion(TableStore from)
    {
        ArgumentNullException.ThrowIfNull(from);

        var brought = new TableStore(from.Id, from.RowCount, typeof(long), typeof(long));
        var crates = from.Read<long>(CratesColumn);
        var carried = brought.Write<long>(CratesColumn);
        var takenIn = brought.Write<long>(TakenInColumn);
        for (var shelf = 0; shelf < crates.Length; shelf++)
        {
            carried[shelf] = crates[shelf];
            takenIn[shelf] = crates[shelf];
        }

        return brought;
    }

    // Every delivery puts one crate more on a shelf than on the shelf before it, so no two shelves and no
    // two deliveries leave the store the same.
    private sealed class Delivery(TableStore stock, Counter<long> delivered, bool keepsWhatEachShelfTookIn)
        : ISystem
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

            if (keepsWhatEachShelfTookIn)
            {
                var takenIn = stock.Write<long>(TakenInColumn);
                for (var shelf = 0; shelf < takenIn.Length; shelf++)
                {
                    takenIn[shelf] = checked(takenIn[shelf] + shelf + 1);
                }
            }

            delivered.Add(CratesADelivery);
        }
    }
}
