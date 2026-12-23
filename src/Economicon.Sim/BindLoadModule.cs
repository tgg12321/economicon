// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The engine module that runs the <c>bind-load</c> world: 10,000 entities, each carrying the seven whole
/// numbers a bound table shows beside its entity, with 1,000 of the rows changed every tick, published as
/// one view a table binds to (work/m5-data-binding/goal.md, <c>Performance</c>). A host builds a world from
/// it at the scenario's size or at any other; the publication is registered through the same
/// <see cref="ModuleBuilder"/> call a mod's would be.
/// </summary>
public sealed class BindLoadModule : IModule
{
    /// <summary>The rows the scenario's view model holds, one an entity.</summary>
    public const int ScenarioRows = 10_000;

    /// <summary>How many of those rows one of its ticks changes.</summary>
    public const int ScenarioChangedPerTick = 1_000;

    /// <summary>
    /// The values an entity carries beside its own ID, which with the ID are the columns of a bound row.
    /// </summary>
    public const int ValuesPerEntity = 7;

    // The pack the scenario, this module, its system, components and the publication are all named in: the
    // engine's own reserved pack, which is what econ bench names its scenarios in too.
    private const string Pack = PackManifest.ReservedId;

    /// <summary>The scenario's own size.</summary>
    public BindLoadModule()
        : this(ScenarioRows, ScenarioChangedPerTick)
    {
    }

    /// <summary>
    /// A load of <paramref name="rows"/> entities that changes <paramref name="changedPerTick"/> of their
    /// rows a tick, for a caller that wants the scenario's shape without its size: a tick changes, publishes
    /// and is bound the same way at any size.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Fewer than two rows, or a tick that changes none of them or more than all of them.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// The rows a tick changes do not spread evenly over the rows it holds.
    /// </exception>
    public BindLoadModule(int rows, int changedPerTick)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(rows, 2);
        ArgumentOutOfRangeException.ThrowIfLessThan(changedPerTick, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(changedPerTick, rows);
        if (rows % changedPerTick != 0)
        {
            throw new ArgumentException(
                FormattableString.Invariant(
                    $"A load of {rows} rows changing {changedPerTick} of them a tick does not spread: the rows a tick changes must divide the rows it holds, so that it can change every n-th one."),
                nameof(changedPerTick));
        }

        Rows = rows;
        ChangedPerTick = changedPerTick;
    }

    // Made where they are asked for and never held in a static field: this is a simulation assembly, where
    // all state belongs to a World (the determinism rule, pinned by SimStaticStateTests).
    /// <summary>
    /// The ID a view subscribes to: the publication of every entity's values, a row an entity, in the column
    /// order <see cref="ValueId"/> numbers them in.
    /// </summary>
    public static NamespacedId RowsId => new($"{Pack}:bind-load-rows");

    /// <summary>The ID of the system that changes a tick's share of the rows.</summary>
    public static NamespacedId ChangeId => new($"{Pack}:bind-load-change");

    /// <summary>The module's ID: what a mod names to depend on it.</summary>
    public NamespacedId Id { get; } = new($"{Pack}:bind-load");

    public ModuleVersion Version => new(1, 0, 0);

    /// <summary>Nothing: the load is the engine's own and reads no other module's parts.</summary>
    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>The entities the load's world holds, which are the rows a bound table shows.</summary>
    public int Rows { get; }

    /// <summary>How many of those rows one tick changes.</summary>
    public int ChangedPerTick { get; }

    /// <summary>
    /// The rows between one row a tick changes and the next: a tick changes every n-th row, so a window of
    /// any height over the rows holds its share of the changes rather than all of them or none.
    /// </summary>
    public int ChangedRowStride => Rows / ChangedPerTick;

    /// <summary>
    /// The ID of one of the values an entity carries, counted from 0, which is also the column a reader's
    /// row holds it in after the entity's own.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// No entity of the load carries a value with that number.
    /// </exception>
    public static NamespacedId ValueId(int value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(value);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(value, ValuesPerEntity);
        return new NamespacedId(FormattableString.Invariant($"{Pack}:bind-load-value-{value}"));
    }

    /// <summary>
    /// Makes the load for the world being built - its components and table are that world's - adds the
    /// change, and registers the publication of every entity's values.
    /// </summary>
    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var values = new BindLoadValues(builder, Rows, ChangedRowStride);

        // A spawn writes every value of its entity, so the change declares them all although a later tick
        // writes only the first of them.
        var ids = ValueIds();
        builder.AddSystem(
            new SystemDeclaration(ChangeId, SystemPhase.Update, new ChangeSystem(values))
            {
                Writes = ids,
            });

        // Beside the components it copies, by the module that owns them: the module that owns the state is
        // the one that says what may be watched (work/m4-publication/progress.md, T6).
        builder.AddPublication(new PublicationDeclaration(RowsId)
        {
            Components = ids,
            Reads = ids,
        });
    }

    private static NamespacedId[] ValueIds()
    {
        var ids = new NamespacedId[ValuesPerEntity];
        for (var value = 0; value < ids.Length; value++)
        {
            ids[value] = ValueId(value);
        }

        return ids;
    }

    // The system that changes a tick's share of the rows.
    private sealed class ChangeSystem(BindLoadValues values) : ISystem
    {
        public void Run(in SystemContext context) => values.Change(in context);
    }
}
