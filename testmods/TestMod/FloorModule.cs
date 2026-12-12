// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace TestMod;

/// <summary>
/// The stand-in mod's map-like state: the workshop floor as a grid of cells, kept in a table store the mod
/// registers under its own pack with a width and a height, and a system that warms every cell by how near it
/// stands to the stove. The store, its grid shape and the write all go through the public API of
/// Economicon.Core and Economicon.Sim, which is all a mod has, so a picture of the mod's grid is asked for by
/// its <c>pack:name</c> exactly as a picture of the engine's own is.
/// </summary>
public sealed class FloorModule : IModule
{
    /// <summary>The store's one column: how warm each cell of the floor has grown.</summary>
    public const int WarmthColumn = 0;

    /// <summary>The cells across the floor, which is the width of any picture of it.</summary>
    public const int Width = 8;

    /// <summary>The cells down the floor, which is the height of any picture of it.</summary>
    public const int Height = 5;

    /// <summary>
    /// How often the mod asks for its floor to be hashed between a world's checkpoints. Every cell is
    /// written at every tick and the floor is the mod's largest state, so hashing it at every tick costs
    /// more than it tells a run watching for a divergence; the checkpoints hold it whatever this says.
    /// </summary>
    public const int HashedEvery = 4;

    // The stove stands in one cell of the floor and warms the cells around it most, so a picture of the floor
    // is brightest there and darkest in the far corners.
    private const int StoveX = 5;
    private const int StoveY = 1;

    // What the stove's own cell gains in a tick. Every other cell gains that less its distance away, and the
    // farthest cell of this floor is 5 away, so even it warms a little and no two rings share a colour.
    private const long StoveWarmth = 13;

    /// <summary>
    /// The ID of the mod's grid store, which is the <c>pack:name</c> a picture of the floor is asked for by.
    /// </summary>
    public static NamespacedId Floor { get; } = new("testmod:floor");

    /// <summary>The ID of the system that warms the floor.</summary>
    public static NamespacedId System { get; } = new("testmod:heating");

    /// <summary>
    /// The ID of the publication of the floor's warmth, which is what a view of the mod's own subscribes to
    /// (testmods/TestMod.Presentation). It carries the tick before's warmth beside each tick's, so a frame
    /// between two ticks can blend between them.
    /// </summary>
    public static NamespacedId WarmthView { get; } = new("testmod:floor-warmth");

    /// <summary>The floor's rows read as a grid, which is what the mod registers its store with.</summary>
    public static GridShape Shape => new(Width, Height);

    /// <summary>The ID of the module that brings the floor into a world.</summary>
    public NamespacedId Id { get; } = new("testmod:workshop-floor");

    /// <summary>The mod's own version, which is not the engine's: a pack versions itself.</summary>
    public ModuleVersion Version => new(1, 0, 0);

    /// <summary>The floor needs nothing else of a world: it is the mod's own state alone.</summary>
    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>
    /// The floor's warmth after <paramref name="ticks"/> ticks of heating, row-major, in the order the store
    /// holds its rows: a plain array of the mod's own, which it can hand to a rasterizer with no world in
    /// sight.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="ticks"/> is negative.</exception>
    public static long[] WarmthAfter(long ticks)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(ticks);

        var warmth = new long[Width * Height];
        for (var cell = 0; cell < warmth.Length; cell++)
        {
            warmth[cell] = checked(WarmthPerTickAt(cell) * ticks);
        }

        return warmth;
    }

    /// <summary>
    /// Registers the floor for the world being built, with the shape that makes its rows a grid, and adds the
    /// heating over it as a system of <c>Update</c>.
    /// </summary>
    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var floor = builder.AddTableStore(Floor, Width * Height, Shape, typeof(long));
        builder.HashEvery(floor, HashedEvery);
        builder.AddSystem(new SystemDeclaration(System, SystemPhase.Update, new Heating(floor))
        {
            Writes = [Floor],
        });

        // The floor as a view of the mod's own reads it: the warmth column alone, declared as a read of the
        // mod's own store, with the tick before's values for a frame to blend from.
        builder.AddPublication(new PublicationDeclaration(WarmthView, new PublishedColumn(Floor, WarmthColumn))
        {
            Reads = [Floor],
            PreviousValues = true,
        });
    }

    // How much a cell gains in one tick: the stove's warmth less how far away the cell is, counted in cells
    // as the greater of the two distances. System.Math is banned in a simulation assembly, so the two
    // differences are made positive by hand.
    private static long WarmthPerTickAt(int cell)
    {
        var x = cell % Width;
        var y = cell / Width;
        var eastWest = x > StoveX ? x - StoveX : StoveX - x;
        var northSouth = y > StoveY ? y - StoveY : StoveY - y;
        return StoveWarmth - (eastWest > northSouth ? eastWest : northSouth);
    }

    // Every tick warms every cell, so the floor's picture keeps the shape of the stove's rings while the
    // numbers in it grow.
    private sealed class Heating(TableStore floor) : ISystem
    {
        public void Run(in SystemContext context)
        {
            var warmth = floor.Write<long>(WarmthColumn);
            for (var cell = 0; cell < warmth.Length; cell++)
            {
                warmth[cell] = checked(warmth[cell] + WarmthPerTickAt(cell));
            }
        }
    }
}
