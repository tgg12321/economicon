// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli.Tests;

/// <summary>
/// A pack whose map-like state is a grid store with a column of every kind a table store holds: crates as
/// whole numbers, a price as <see cref="Fixed64"/>, the good a cell stocks as a content reference and the
/// warmth of the cell as a decimal number. It is the world a picture of a column of prices or of warmths is
/// drawn on, and the world the picture verb's two refusals
/// about columns are reached on: a column nothing can be drawn from, and a column past the store's last.
/// Everything goes through the public module API, as a mod's does.
/// </summary>
internal sealed class PriceMapModule : IModule
{
    /// <summary>The cells across the map, which is the width of any picture of it.</summary>
    internal const int Width = 3;

    /// <summary>The cells down the map, which is the height of any picture of it.</summary>
    internal const int Height = 2;

    /// <summary>The column of whole numbers: how many crates a cell stocks.</summary>
    internal const int CratesColumn = 0;

    /// <summary>The column of <see cref="Fixed64"/> values: what a crate costs in that cell.</summary>
    internal const int PriceColumn = 1;

    /// <summary>The column of content references, which is the one no picture can be drawn from.</summary>
    internal const int GoodColumn = 2;

    /// <summary>The column of decimal numbers: how warm the cell is, in degrees of a half each.</summary>
    internal const int WarmthColumn = 3;

    /// <summary>The ID of the grid store, which is the <c>pack:name</c> a picture of it is asked for by.</summary>
    internal static NamespacedId Cells { get; } = new("pricemap:cells");

    public NamespacedId Id { get; } = new("pricemap:prices");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>The price of the cell at <paramref name="cell"/>, counting from 1 of a whole unit each.</summary>
    internal static Fixed64 PriceOf(int cell) => Fixed64.FromRaw(Fixed64.One.Raw * (cell + 1));

    /// <summary>
    /// The warmth of the cell at <paramref name="cell"/>: half a degree a cell, so the warmths run from half
    /// a degree to three and no cell of them is a whole number a <c>long</c> column could have held.
    /// </summary>
    internal static double WarmthOf(int cell) => (cell + 1) / 2.0;

    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var cells = builder.AddTableStore(
            Cells,
            Width * Height,
            new GridShape(Width, Height),
            typeof(long),
            typeof(Fixed64),
            typeof(ContentRef),
            typeof(double));

        // Filled at registration, as the engine's own grid load is: the values are part of the state a
        // snapshot of this world carries, so a picture drawn from the snapshot has something to show.
        var crates = cells.Write<long>(CratesColumn);
        var prices = cells.Write<Fixed64>(PriceColumn);
        var warmths = cells.Write<double>(WarmthColumn);
        for (var cell = 0; cell < crates.Length; cell++)
        {
            crates[cell] = cell + 1;
            prices[cell] = PriceOf(cell);
            warmths[cell] = WarmthOf(cell);
        }
    }
}
