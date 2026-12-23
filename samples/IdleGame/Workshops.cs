// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.Metrics;
using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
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

    /// <summary>
    /// The most a workshop of a kind may ever cost. A cost curve is a pack's own numbers, so one is free to
    /// climb faster than coins ever could: past this the curve stops growing rather than run off the end of
    /// what a purse can hold, and a workshop that dear is one no run will ever buy. The ceiling leaves room
    /// for the steepest climb a def may carry without the scale that applies it overflowing.
    /// </summary>
    private const long MostCostly = long.MaxValue / 1024;

    /// <summary>
    /// The steepest a kind's cost curve may climb, which is what makes the ceiling above safe: a cost under
    /// it, scaled by no more than this, is still a whole number of coins.
    /// </summary>
    private static readonly Fixed64 MostGrowth = (Fixed64)1024;

    /// <summary>How many workshops a tick worked, and how many chunks it cut them into.</summary>
    private const string WorkedSeries = "idle:workshops.worked";
    private const string ChunksSeries = "idle:workshops.chunks";

    private readonly Component<long> _kind;
    private readonly Component<long> _progress;
    private readonly Archetype _archetype;
    private readonly EntityQuery _standing;
    private readonly TableStore _stock;
    private readonly TableStore _kinds;

    // The goods in stock row order, so a recipe a pack wrote wrong can be refused by the good's own name.
    private readonly NamespacedId[] _goods;
    private readonly Counter<long> _worked;
    private readonly Counter<long> _chunks;
    private readonly ChunkRuns _runs;
    private readonly ChunkStarts _starts;

    // One entry per workshop kind, in the order the content numbers the kinds.
    private readonly long[] _startingCount;
    private readonly long[] _mostOwned;
    private readonly long[] _costBase;
    private readonly Fixed64[] _costGrowth;
    private readonly long[] _recipeTicks;
    private readonly int[] _outputRow;
    private readonly long[] _recipeOutput;

    // What a run of each kind takes and makes once its upgrades have been laid over the recipe: the numbers
    // the tick works from, copied here from the store the upgrades write so that a chunk running on another
    // thread reads an array and no store.
    private readonly long[] _ticks;
    private readonly long[] _outputCount;

    // The inputs of every kind's recipe, laid end to end: a kind's own run from _inputFirst to _inputLast.
    private readonly int[] _inputFirst;
    private readonly int[] _inputLast;
    private readonly int[] _inputRow;
    private readonly long[] _inputCount;

    // One slice per chunk of a tick's work, so no two threads write the same memory: how many idle workshops
    // of each kind want to start, and how much of each good the chunk made. They are made again only when a
    // tick brings more chunks than any tick before it, so not after the first ticks of a run.
    private long[] _wanted = [];
    private long[] _made = [];

    /// <summary>
    /// Registers the workshop entities with the world being built and reads every kind the content holds.
    /// </summary>
    /// <param name="builder">The world being built, whose defs the kinds are read from.</param>
    /// <param name="stock">The store holding how much of each good the game has, one row per good.</param>
    /// <param name="kinds">The store holding how many of each kind stand and what the next one costs.</param>
    /// <param name="stockRowOfGood">Which row of that store each def slot holds, and -1 for a def that is no good.</param>
    /// <param name="goods">The goods in stock row order, which is what names one in a message about a recipe.</param>
    /// <exception cref="ArgumentException">
    /// A kind's recipe takes fewer than one tick or asks for fewer than one of an input, a kind starts with
    /// more workshops than may ever stand, a kind's cost curve starts below a coin or climbs by a factor
    /// outside one to the steepest allowed, or a recipe names a good no loaded pack holds a stock row for or
    /// names one good twice among its inputs. The message names the def at fault.
    /// </exception>
    internal Workshops(
        ModuleBuilder builder,
        TableStore stock,
        TableStore kinds,
        int[] stockRowOfGood,
        NamespacedId[] goods)
    {
        _kind = builder.AddComponent<long>(IdleModule.WorkshopKind);
        _progress = builder.AddComponent<long>(IdleModule.WorkshopProgress);
        _archetype = builder.AddArchetype(_kind, _progress);
        _standing = builder.AddQuery(_kind, _progress);
        _stock = stock;
        _kinds = kinds;
        _goods = goods;

        var meter = builder.Metrics.CreateMeter("idle");
        _worked = meter.CreateCounter<long>(WorkedSeries);
        _chunks = meter.CreateCounter<long>(ChunksSeries);
        _runs = new ChunkRuns(this);
        _starts = new ChunkStarts(this);

        var defs = builder.Defs.AllOf<WorkshopKindDef>();
        _startingCount = new long[defs.Length];
        _mostOwned = new long[defs.Length];
        _costBase = new long[defs.Length];
        _costGrowth = new Fixed64[defs.Length];
        _recipeTicks = new long[defs.Length];
        _outputRow = new int[defs.Length];
        _recipeOutput = new long[defs.Length];
        _ticks = new long[defs.Length];
        _outputCount = new long[defs.Length];
        _inputFirst = new int[defs.Length];
        _inputLast = new int[defs.Length];
        var inputRows = new List<int>();
        var inputCounts = new List<long>();
        for (var kind = 0; kind < defs.Length; kind++)
        {
            Read(builder.Defs, defs[kind], kind, stockRowOfGood, inputRows, inputCounts);
        }

        _inputRow = [.. inputRows];
        _inputCount = [.. inputCounts];
        Open();
    }

    /// <summary>How many kinds of workshop the loaded content holds.</summary>
    internal int KindCount => _startingCount.Length;

    /// <summary>
    /// Stands every workshop the game owes the world and owes no more: the ones a new game or a restart
    /// starts with, and the ones bought since this ran last.
    /// </summary>
    /// <remarks>
    /// Every workshop the game ever stands is stood here and nowhere else, which is what keeps what stands
    /// equal to what the kinds say they own. A purchase and a restart on the one tick would otherwise part
    /// them: a workshop recorded in the command phase is only in the world at the end of the tick, so the
    /// restart that follows it cannot take it out again (work/m7-idle-rules/progress.md, T11).
    /// </remarks>
    internal void StandWhatIsOwed(in SystemContext context)
    {
        var owed = _kinds.Write<long>(IdleModule.WorkshopsOwed);
        for (var kind = 0; kind < owed.Length; kind++)
        {
            for (var stood = 0L; stood < owed[kind]; stood++)
            {
                Stand(in context, kind);
            }

            owed[kind] = 0;
        }
    }

    /// <summary>
    /// Clears the run away: every workshop standing goes, and every kind is back at the count and the cost
    /// its def starts a game at, owing the workshops the game starts with and nothing a cleared run bought.
    /// </summary>
    internal void Restart(in SystemContext context)
    {
        foreach (var rows in _standing)
        {
            foreach (var standing in rows.Ids)
            {
                context.Remove(standing);
            }
        }

        Open();
    }

    /// <summary>How many workshops of <paramref name="kind"/> the game has standing or about to stand.</summary>
    internal long Owned(int kind) => _kinds.Read<long>(IdleModule.WorkshopsOwned)[kind];

    /// <summary>The most workshops of <paramref name="kind"/> that may ever stand, as its def says.</summary>
    internal long MostOwned(int kind) => _mostOwned[kind];

    /// <summary>What the next workshop of <paramref name="kind"/> costs, where its cost curve has reached.</summary>
    internal long NextCost(int kind) => _kinds.Read<long>(IdleModule.NextCost)[kind];

    /// <summary>
    /// Writes what every kind's recipe says a run takes and makes, before any upgrade is laid over it: the
    /// numbers the upgrades of the tick start from, so an upgrade sold or a condition that stops holding
    /// leaves the game back where the content put it.
    /// </summary>
    internal void WriteBaseWork()
    {
        var ticks = _kinds.Write<long>(IdleModule.WorkTicks);
        var output = _kinds.Write<long>(IdleModule.RunOutput);
        for (var kind = 0; kind < ticks.Length; kind++)
        {
            ticks[kind] = _recipeTicks[kind];
            output[kind] = _recipeOutput[kind];
        }
    }

    /// <summary>
    /// Takes the numbers the upgrades left as the ones a tick works from, held to what a run can mean: a run
    /// takes at least a tick however much an upgrade quickens it, and makes no less than nothing.
    /// </summary>
    internal void SettleWork()
    {
        var ticks = _kinds.Write<long>(IdleModule.WorkTicks);
        var output = _kinds.Write<long>(IdleModule.RunOutput);
        for (var kind = 0; kind < ticks.Length; kind++)
        {
            ticks[kind] = DMath.Max(ticks[kind], 1);
            output[kind] = DMath.Max(output[kind], 0);
            _ticks[kind] = ticks[kind];
            _outputCount[kind] = output[kind];
        }
    }

    /// <summary>
    /// Owes the world another workshop of <paramref name="kind"/>, which the next founding stands, and moves
    /// its cost curve on a step, so the one after it costs more. The coins are taken by the action that
    /// asked for it.
    /// </summary>
    internal void Buy(int kind)
    {
        var owed = _kinds.Write<long>(IdleModule.WorkshopsOwed);
        owed[kind] = DMath.Add(owed[kind], 1);
        var owned = _kinds.Write<long>(IdleModule.WorkshopsOwned);
        owned[kind] = DMath.Add(owned[kind], 1);
        var cost = _kinds.Write<long>(IdleModule.NextCost);
        cost[kind] = Grown(cost[kind], _costGrowth[kind]);
    }

    /// <summary>
    /// Works every standing workshop for one tick: an idle one takes its recipe's inputs from the stock and
    /// starts, one part way through moves on, and one that finishes adds its output to the stock. A workshop
    /// whose inputs are not in stock waits, and changes nothing.
    /// </summary>
    /// <remarks>
    /// The work is cut into chunks of the world's chunk size and runs on the scheduler's threads. A chunk
    /// never reads the stock: it works out what its own workshops made and how many of them want to start,
    /// and those partials are folded into the stock in chunk order on the calling thread. Where the chunks
    /// fall follows from how many workshops stand, so the result is the one a single thread would reach,
    /// whatever the thread count.
    /// </remarks>
    internal void Work(in SystemContext context)
    {
        var standing = StandingCount();
        var chunks = standing == 0 ? 0 : ((standing - 1) / context.ChunkSize) + 1;
        _worked.Add(standing);
        _chunks.Add(chunks);
        if (standing == 0)
        {
            return;
        }

        if (_wanted.Length < chunks * _ticks.Length)
        {
            _wanted = new long[chunks * _ticks.Length];
            _made = new long[chunks * _stock.RowCount];
        }

        context.Jobs.Reduce(_runs, standing, context.ChunkSize, initial: 0);
        context.Jobs.Run(_starts, standing, context.ChunkSize);
    }

    // What every kind of the loaded content stands at before a tick of the game has run: as many workshops
    // as its def starts the game with, and a cost curve already walked that far, so the first one bought
    // costs what the def says the one after the starting ones costs. Done here and not on the first tick,
    // for the same reason the market opens here: commands are applied before any system runs, so a purchase
    // on the very first tick would otherwise be paid at a cost of nothing.
    private void Open()
    {
        var owned = _kinds.Write<long>(IdleModule.WorkshopsOwned);
        var owed = _kinds.Write<long>(IdleModule.WorkshopsOwed);
        var cost = _kinds.Write<long>(IdleModule.NextCost);
        WriteBaseWork();
        SettleWork();
        for (var kind = 0; kind < owned.Length; kind++)
        {
            owned[kind] = _startingCount[kind];
            owed[kind] = _startingCount[kind];
            cost[kind] = _costBase[kind];
            for (var standing = 0L; standing < _startingCount[kind]; standing++)
            {
                cost[kind] = Grown(cost[kind], _costGrowth[kind]);
            }
        }
    }

    // One more workshop of a kind, standing idle, which the next tick to work finds ready to start a run.
    private void Stand(in SystemContext context, int kind)
    {
        var workshop = context.Spawn(_archetype);
        workshop.Set(_kind, kind);
        workshop.Set(_progress, Idle);
    }

    // The next step of a cost curve. The step is at least a coin, so every workshop of a kind costs more
    // than the one before it however gently its def's curve climbs, and it stops at the ceiling a purse can
    // hold rather than overflow (see MostCostly).
    private static long Grown(long cost, Fixed64 growth) =>
        cost >= MostCostly ? MostCostly : DMath.Min(DMath.Max(DMath.Scale(cost, growth), cost + 1), MostCostly);

    /// <summary>How many workshops are standing right now.</summary>
    internal int StandingCount()
    {
        var standing = 0;
        foreach (var rows in _standing)
        {
            standing += rows.Ids.Length;
        }

        return standing;
    }

    // Where a chunk's share of one table of the query starts and ends, given how many rows came before that
    // table. From is not below Until when none of the table's rows belong to the chunk.
    private static (int From, int Until) Slice(in Chunk chunk, int reached, int rows)
    {
        var from = chunk.Start > reached ? chunk.Start - reached : 0;
        var until = chunk.End - reached < rows ? chunk.End - reached : rows;
        return (from, until);
    }

    // One chunk's share of one table: every workshop part way through its recipe moves on, and one that
    // reaches the recipe's last tick is left standing on it, which is what tells the second pass it has just
    // finished. Nothing here reads the stock, so the chunks are free of one another.
    private int MakeAndWant(EntityRows rows, in Chunk chunk, int reached)
    {
        var count = rows.Ids.Length;
        var (from, until) = Slice(in chunk, reached, count);
        if (from >= until)
        {
            return count;
        }

        // Taken inside the chunk: a span cannot wait in a field for the threads that run the chunks.
        var kinds = _kind.Read(rows);
        var progress = _progress.Write(rows);
        var wanted = _wanted.AsSpan(chunk.Index * _ticks.Length, _ticks.Length);
        var made = _made.AsSpan(chunk.Index * _stock.RowCount, _stock.RowCount);
        for (var row = from; row < until; row++)
        {
            var kind = (int)kinds[row];
            if (progress[row] == Idle)
            {
                wanted[kind]++;
                continue;
            }

            progress[row]++;
            if (progress[row] >= _ticks[kind])
            {
                made[_outputRow[kind]] = DMath.Add(made[_outputRow[kind]], _outputCount[kind]);
            }
        }

        return count;
    }

    // The stock as one chunk leaves it: everything the chunk made lands, and then as many of its idle
    // workshops start as the stock can pay for, kind by kind. Every chunk before it has landed and none after
    // it has, so a workshop can be fed by one worked earlier in the same tick, as on a single thread.
    private void ApplyChunk(int chunk)
    {
        var stock = new Ledger(_stock);
        var made = _made.AsSpan(chunk * stock.Rows, stock.Rows);
        for (var row = 0; row < made.Length; row++)
        {
            stock.Make(row, made[row]);
        }

        var wanted = _wanted.AsSpan(chunk * _ticks.Length, _ticks.Length);
        for (var kind = 0; kind < wanted.Length; kind++)
        {
            wanted[kind] = Start(stock, kind, wanted[kind]);
        }
    }

    // How many of a kind's idle workshops the stock can pay to start, their inputs taken from it. The rest
    // over that wait, having taken nothing.
    private long Start(Ledger stock, int kind, long wanted)
    {
        var allowed = wanted;
        for (var input = _inputFirst[kind]; input < _inputLast[kind] && allowed > 0; input++)
        {
            var afford = stock.Count(_inputRow[input]) / _inputCount[input];
            allowed = afford < allowed ? afford : allowed;
        }

        for (var input = _inputFirst[kind]; input < _inputLast[kind]; input++)
        {
            stock.Use(_inputRow[input], DMath.Multiply(allowed, _inputCount[input]));
        }

        // A recipe of one tick is finished in the tick it starts, so its output lands here, in chunk order,
        // and none of its workshops is left part way through a run for the second pass to move on.
        if (_ticks[kind] == 1)
        {
            stock.Make(_outputRow[kind], DMath.Multiply(allowed, _outputCount[kind]));
            return 0;
        }

        return allowed;
    }

    // One chunk's share of one table, once the stock has been settled: a workshop left standing on its
    // recipe's last tick goes idle, and an idle one starts while its kind's allowance lasts.
    private int FinishAndStart(EntityRows rows, in Chunk chunk, int reached)
    {
        var count = rows.Ids.Length;
        var (from, until) = Slice(in chunk, reached, count);
        if (from >= until)
        {
            return count;
        }

        var kinds = _kind.Read(rows);
        var progress = _progress.Write(rows);
        var allowed = _wanted.AsSpan(chunk.Index * _ticks.Length, _ticks.Length);
        for (var row = from; row < until; row++)
        {
            var kind = (int)kinds[row];
            if (progress[row] >= _ticks[kind])
            {
                progress[row] = Idle;
            }
            else if (progress[row] == Idle && allowed[kind] > 0)
            {
                allowed[kind]--;
                progress[row] = 1;
            }
        }

        return count;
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

        if (kind.Def.CostBase < 1 || kind.Def.CostGrowth < Fixed64.One || kind.Def.CostGrowth > MostGrowth)
        {
            throw CostsWrong(kind.Id, kind.Def.CostBase, kind.Def.CostGrowth);
        }

        var recipe = defs.Get<RecipeDef>(kind.Def.Recipe);
        if (recipe.Ticks < 1)
        {
            throw TooQuick(kind.Id, recipe.Ticks);
        }

        _startingCount[row] = kind.Def.StartingCount;
        _mostOwned[row] = kind.Def.MostOwned;
        _costBase[row] = kind.Def.CostBase;
        _costGrowth[row] = kind.Def.CostGrowth;
        _recipeTicks[row] = recipe.Ticks;
        _outputRow[row] = StockRowOf(recipe.Output, kind.Id, stockRowOfGood);
        _recipeOutput[row] = recipe.OutputCount;
        _inputFirst[row] = inputRows.Count;
        foreach (var input in recipe.Inputs ?? [])
        {
            if (input.Count < 1)
            {
                throw TakesNothing(kind.Id, input.Count);
            }

            var stockRow = StockRowOf(input.Good, kind.Id, stockRowOfGood);
            if (inputRows.IndexOf(stockRow, _inputFirst[row]) >= 0)
            {
                throw TakesTheSameGoodTwice(RecipeNamed(defs, kind.Def.Recipe), _goods[stockRow]);
            }

            inputRows.Add(stockRow);
            inputCounts.Add(input.Count);
        }

        _inputLast[row] = inputRows.Count;
    }

    private static ArgumentException TooManyToStandWith(NamespacedId kind, long starting, long cap) =>
        new(
            FormattableString.Invariant(
                $"The workshop kind '{kind}' starts with {starting} of itself, more than the {cap} allowed."),
            nameof(kind));

    private static ArgumentException CostsWrong(NamespacedId kind, long costBase, Fixed64 growth) =>
        new(
            FormattableString.Invariant(
                $"The workshop kind '{kind}' costs {costBase} and climbs by {growth}, and a kind costs at least one coin and climbs by one to {MostGrowth}."),
            nameof(kind));

    private static ArgumentException TooQuick(NamespacedId kind, long ticks) =>
        new(
            FormattableString.Invariant(
                $"The recipe of the kind '{kind}' takes {ticks} ticks, and a recipe takes at least one."),
            nameof(kind));

    private static ArgumentException TakesNothing(NamespacedId kind, long count) =>
        new(
            FormattableString.Invariant(
                $"The recipe of the kind '{kind}' asks for {count} of an input, and an input asks for at least one."),
            nameof(kind));

    private static ArgumentException TakesTheSameGoodTwice(NamespacedId recipe, NamespacedId good) =>
        new(
            FormattableString.Invariant(
                $"The recipe '{recipe}' names the good '{good}' twice among its inputs, and a recipe names each input once: how much of a good a run may take is worked out against the whole stock, so a good named twice would be spent twice over."),
            nameof(recipe));

    // The name of the recipe a reference points at. A reference carries a def's slot and not its name, and
    // the database gives names only with the defs of a type, so the recipes are walked to find it. Only a
    // message about a recipe a pack wrote wrong asks for this, never a load that holds.
    private static NamespacedId RecipeNamed(DefDatabase defs, ContentRef reference)
    {
        foreach (var (id, _) in defs.AllOf<RecipeDef>())
        {
            if (defs.TryGetSlot(id, out var slot) && slot == reference.DenseId)
            {
                return id;
            }
        }

        throw new ArgumentException(
            FormattableString.Invariant($"The loaded content holds no recipe at {reference}."),
            nameof(reference));
    }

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

    // The first pass over a tick's workshops, and the fold that settles the stock from what it found.
    private sealed class ChunkRuns(Workshops workshops) : ChunkReduction<int>
    {
        protected override int ReduceChunk(in Chunk chunk)
        {
            workshops._wanted.AsSpan(chunk.Index * workshops._ticks.Length, workshops._ticks.Length).Clear();
            workshops._made.AsSpan(chunk.Index * workshops._stock.RowCount, workshops._stock.RowCount).Clear();
            var reached = 0;
            foreach (var rows in workshops._standing)
            {
                reached += workshops.MakeAndWant(rows, in chunk, reached);
                if (reached >= chunk.End)
                {
                    break;
                }
            }

            return chunk.Index;
        }

        // The partial is the chunk's own number: what it worked out waits in the slices it alone wrote.
        protected override int Combine(int combined, int chunkPartial)
        {
            workshops.ApplyChunk(chunkPartial);
            return chunkPartial;
        }
    }

    // The second pass, which needs no fold: each chunk writes only the workshops of its own rows.
    private sealed class ChunkStarts(Workshops workshops) : ChunkJob
    {
        public override void RunChunk(in Chunk chunk)
        {
            var reached = 0;
            foreach (var rows in workshops._standing)
            {
                reached += workshops.FinishAndStart(rows, in chunk, reached);
                if (reached >= chunk.End)
                {
                    break;
                }
            }
        }
    }
}
