// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The engine module that gives the <c>autosave-load</c> world its one large slow-changing grid beside
/// <see cref="CoreLoadModule"/>: a table store of a million rows by four 8-byte columns, registered as a
/// 1,000 by 1,000 grid, filled once at setup and never written by a tick (the epic's <c>Performance</c> shape
/// for this child, design section 6's large slow-changing grids). It adds no system: the grid is there to be
/// copied by a snapshot, and M1's rule leaves a store nothing wrote since its last hash unhashed. Its one
/// tunable is what the fill walks its values by, and it gives the world a tunables store for a snapshot to
/// carry (a world whose modules register no tunable has none).
/// </summary>
/// <remarks>
/// The grid is filled where it is registered, as the world is built, and no system of the module declares a
/// write to it. That is what keeps it slow-changing: a system marks every store it declared a write to as
/// written when its run ends, whatever it really wrote (<c>SystemStoreAccess.Revoke</c>), so a store a system
/// declares is rehashed every tick, and rehashing 32 MB a tick is most of this scenario's budget. A store no
/// system declares is hashed once, after the fill, and answers with the hash it has for every tick after that
/// (M1's rule).
/// </remarks>
public sealed class AutosaveLoadModule : IModule
{
    /// <summary>The columns of the grid, each 8 bytes wide (goal.md, <c>autosave-load</c>).</summary>
    public const int Columns = 4;

    /// <summary>The width of the scenario's grid.</summary>
    public const int ScenarioGridWidth = 1_000;

    /// <summary>The height of the scenario's grid, whose product with the width is its rows.</summary>
    public const int ScenarioGridHeight = 1_000;

    // The engine's own reserved pack, which every part of the suite's loads is named in (CoreLoadModule).
    private const string Pack = PackManifest.ReservedId;

    private TableStore? _grid;

    /// <summary>The scenario's own size: a million rows as a 1,000 by 1,000 grid.</summary>
    public AutosaveLoadModule()
        : this(ScenarioGridWidth, ScenarioGridHeight)
    {
    }

    /// <summary>
    /// A grid of <paramref name="gridWidth"/> by <paramref name="gridHeight"/> rows, for a caller that wants
    /// the scenario's shape without its size: the store is registered, filled and copied the same way at any
    /// size.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A grid with no cell in it.</exception>
    public AutosaveLoadModule(int gridWidth, int gridHeight)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(gridWidth, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(gridHeight, 1);

        Shape = new GridShape(gridWidth, gridHeight);
    }

    // Made where they are asked for and never held in a static field: this is a simulation assembly, where
    // all state belongs to a World (the determinism rule, pinned by SimStaticStateTests).
    /// <summary>The ID of the large grid-shaped table store the snapshot copies.</summary>
    public static NamespacedId GridId => new($"{Pack}:autosave-grid");

    /// <summary>The ID of the tunable the setup fill walks the grid's values by.</summary>
    public static NamespacedId FillStepId => new($"{Pack}:autosave-fill-step");

    /// <summary>The module's ID: what a mod names to depend on it.</summary>
    public NamespacedId Id { get; } = new($"{Pack}:autosave-load");

    public ModuleVersion Version => new(1, 0, 0);

    /// <summary>Nothing: the load is the engine's own and reads no other module's parts.</summary>
    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>The grid's shape, which the store is registered with.</summary>
    public GridShape Shape { get; }

    /// <summary>The grid's rows: its cells, one row each.</summary>
    public int Rows => Shape.Width * Shape.Height;

    /// <summary>
    /// The store of the world built last from this module, for a host that fills or reads it between two
    /// ticks; nothing until a world has been built.
    /// </summary>
    public TableStore Grid =>
        _grid ?? throw new InvalidOperationException(NoWorldYet);

    /// <summary>
    /// What the setup fill walks the grid's values by, as the world built last from this module holds it;
    /// nothing until a world has been built.
    /// </summary>
    public Tunable<long> FillStep { get; private set; } = null!;

    /// <summary>Registers the grid, fills it, and registers the tunable the fill walked it by.</summary>
    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        _grid = builder.AddTableStore(
            GridId, Rows, Shape, typeof(long), typeof(long), typeof(long), typeof(long));

        // A step of its own rather than 1, so a world whose fill step was set holds values no other step
        // would have left: the tunable is part of the state a snapshot carries and a restore brings back.
        FillStep = builder.AddTunable<long>(FillStepId, minimum: 1, maximum: 1_000_000, @default: 7);
        Fill(_grid, FillStep.Default);
    }

    // Every row of every column from the fill step. The values differ by row and by column, so no column's
    // bytes are another's and a snapshot of the grid cannot read right while holding the wrong column.
    private static void Fill(TableStore grid, long step)
    {
        for (var column = 0; column < Columns; column++)
        {
            var values = grid.Write<long>(column);
            for (var row = 0; row < values.Length; row++)
            {
                values[row] = (row * step) + column;
            }
        }
    }

    private static string NoWorldYet =>
        $"No world has been built from this module yet, so there is no '{GridId}' to read. "
        + "Build a world from the module first.";
}
