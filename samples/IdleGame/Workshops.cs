// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace IdleGame;

/// <summary>
/// The workshops of a world: one entity each, holding the kind it is and how far through its recipe it has
/// got. Each kind's recipe is read from the defs once, while the world is built, into flat arrays a tick
/// walks, so no tick asks the content database anything and no tick allocates.
/// </summary>
internal sealed class Workshops
{
    /// <summary>A workshop that is not part way through its recipe, and so may start one this tick.</summary>
    private const long Idle = 0;

    private readonly Component<long> _kind;
    private readonly Component<long> _progress;
    private readonly Archetype _archetype;
    private readonly EntityQuery _standing;
    private readonly TableStore _stock;

    // One entry per workshop kind, in the order the content numbers the kinds.
    private readonly long[] _startingCount;
    private readonly long[] _ticks;
    private readonly int[] _outputRow;
    private readonly long[] _outputCount;

    // The inputs of every kind's recipe, laid end to end: a kind's own run from _inputFirst to _inputLast.
    private readonly int[] _inputFirst;
    private readonly int[] _inputLast;
    private readonly int[] _inputRow;
    private readonly long[] _inputCount;

    /// <summary>
    /// Registers the workshop entities with the world being built and reads every kind the content holds.
    /// </summary>
    /// <param name="builder">The world being built, whose defs the kinds are read from.</param>
    /// <param name="stock">The store holding how much of each good the game has, one row per good.</param>
    /// <param name="stockRowOfGood">Which row of that store each def slot holds, and -1 for a def that is no good.</param>
    /// <exception cref="ArgumentException">
    /// A kind's recipe takes fewer than one tick, a kind starts with more workshops than may ever stand, or a
    /// recipe names a good no loaded pack holds a stock row for. The message names the def at fault.
    /// </exception>
    internal Workshops(ModuleBuilder builder, TableStore stock, int[] stockRowOfGood)
    {
        _kind = builder.AddComponent<long>(IdleModule.WorkshopKind);
        _progress = builder.AddComponent<long>(IdleModule.WorkshopProgress);
        _archetype = builder.AddArchetype(_kind, _progress);
        _standing = builder.AddQuery(_kind, _progress);
        _stock = stock;

        var kinds = builder.Defs.AllOf<WorkshopKindDef>();
        _startingCount = new long[kinds.Length];
        _ticks = new long[kinds.Length];
        _outputRow = new int[kinds.Length];
        _outputCount = new long[kinds.Length];
        _inputFirst = new int[kinds.Length];
        _inputLast = new int[kinds.Length];
        var inputRows = new List<int>();
        var inputCounts = new List<long>();
        for (var kind = 0; kind < kinds.Length; kind++)
        {
            Read(builder.Defs, kinds[kind], kind, stockRowOfGood, inputRows, inputCounts);
        }

        _inputRow = [.. inputRows];
        _inputCount = [.. inputCounts];
    }

    /// <summary>
    /// Records the workshops a new game starts with, as many of each kind as its def asks for. Only the
    /// first tick founds anything: from then on workshops are bought.
    /// </summary>
    internal void Found(in SystemContext context)
    {
        if (context.Tick != 0)
        {
            return;
        }

        for (var kind = 0; kind < _startingCount.Length; kind++)
        {
            for (var founded = 0L; founded < _startingCount[kind]; founded++)
            {
                var workshop = context.Spawn(_archetype);
                workshop.Set(_kind, kind);
                workshop.Set(_progress, Idle);
            }
        }
    }

    /// <summary>
    /// Works every standing workshop for one tick: an idle one takes its recipe's inputs from the stock and
    /// starts, one part way through moves on, and one that finishes adds its output to the stock. A workshop
    /// whose inputs are not in stock waits, and changes nothing.
    /// </summary>
    internal void Work()
    {
        var stock = _stock.Write<long>(IdleModule.StockCount);
        foreach (var rows in _standing)
        {
            var kinds = _kind.Read(rows);
            var progress = _progress.Write(rows);
            for (var row = 0; row < progress.Length; row++)
            {
                WorkOne(stock, (int)kinds[row], ref progress[row]);
            }
        }
    }

    // One workshop's tick. Inputs are taken only when a run starts, so a run under way cannot be starved by
    // the workshops that ran before it this tick.
    private void WorkOne(Span<long> stock, int kind, ref long progress)
    {
        if (progress == Idle && !TakeTheInputs(stock, kind))
        {
            return;
        }

        progress++;
        if (progress < _ticks[kind])
        {
            return;
        }

        progress = Idle;
        stock[_outputRow[kind]] += _outputCount[kind];
    }

    // Takes every input of the kind's recipe from the stock, or takes none and says so where one is short.
    private bool TakeTheInputs(Span<long> stock, int kind)
    {
        for (var input = _inputFirst[kind]; input < _inputLast[kind]; input++)
        {
            if (stock[_inputRow[input]] < _inputCount[input])
            {
                return false;
            }
        }

        for (var input = _inputFirst[kind]; input < _inputLast[kind]; input++)
        {
            stock[_inputRow[input]] -= _inputCount[input];
        }

        return true;
    }

    private void Read(
        DefDatabase defs,
        (NamespacedId Id, WorkshopKindDef Def) kind,
        int row,
        int[] stockRowOfGood,
        List<int> inputRows,
        List<long> inputCounts)
    {
        if (kind.Def.StartingCount > kind.Def.MostOwned)
        {
            throw TooManyToStandWith(kind.Id, kind.Def.StartingCount, kind.Def.MostOwned);
        }

        var recipe = defs.Get<RecipeDef>(kind.Def.Recipe);
        if (recipe.Ticks < 1)
        {
            throw TooQuick(kind.Id, recipe.Ticks);
        }

        _startingCount[row] = kind.Def.StartingCount;
        _ticks[row] = recipe.Ticks;
        _outputRow[row] = StockRowOf(recipe.Output, kind.Id, stockRowOfGood);
        _outputCount[row] = recipe.OutputCount;
        _inputFirst[row] = inputRows.Count;
        foreach (var input in recipe.Inputs ?? [])
        {
            inputRows.Add(StockRowOf(input.Good, kind.Id, stockRowOfGood));
            inputCounts.Add(input.Count);
        }

        _inputLast[row] = inputRows.Count;
    }

    private static ArgumentException TooManyToStandWith(NamespacedId kind, long starting, long cap) =>
        new(
            FormattableString.Invariant(
                $"The workshop kind '{kind}' starts with {starting} of itself, more than the {cap} allowed."),
            nameof(kind));

    private static ArgumentException TooQuick(NamespacedId kind, long ticks) =>
        new(
            FormattableString.Invariant(
                $"The recipe of the kind '{kind}' takes {ticks} ticks, and a recipe takes at least one."),
            nameof(kind));

    private static int StockRowOf(ContentRef good, NamespacedId kind, int[] stockRowOfGood)
    {
        var row = good.DenseId >= 0 && good.DenseId < stockRowOfGood.Length
            ? stockRowOfGood[good.DenseId]
            : IdleModule.NoStockRow;
        return row == IdleModule.NoStockRow
            ? throw new ArgumentException(
                $"The recipe of the workshop kind '{kind}' names a good that no loaded pack holds.",
                nameof(good))
            : row;
    }
}
