// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The <c>rules-load</c> scenario: a tick that evaluates a compiled formula and a compiled condition for each
/// of 100,000 rows. The rules are compiled from their text by the parser, the checker and the compiler a
/// content pack's rules go through, and read their values through <see cref="IRuleValues"/>, as a system will.
/// Synthetic, with no game meaning. Public so the tests and the suite can run it, as <see cref="FixedMathLoad"/> is.
/// </summary>
public sealed class RulesLoad
{
    /// <summary>The evaluations of each rule one tick does (work/m3-rules-compile/goal.md, <c>Performance</c>).</summary>
    public const int EvaluationsPerTick = 100_000;

    /// <summary>
    /// The ticks of a pass before the measured ones. The counts are fixed-math's and for its reasons
    /// (<see cref="EngineSuite"/>): a tick is milliseconds rather than microseconds, an odd count of measured
    /// ticks puts the median on the middle tick, and 101 is the first odd count whose 99th percentile is not
    /// the slowest tick.
    /// </summary>
    public const int WarmUpTicks = 5;

    /// <summary>The measured ticks of a pass.</summary>
    public const int MeasuredTicks = 101;

    /// <summary>
    /// The formula, 16 nodes. Its three constants are values that hold the same number on every row: a rule
    /// cannot hold a number with a fraction until the engine converts one exactly
    /// (work/m3-rules-compile/questions.md, A3 and A16).
    /// </summary>
    public const string Formula = "clamp(a * (one + b) - c * d, zero, e) + max(f, half)";

    /// <summary>The condition, 4 terms. Neither rule can fail on the table's values.</summary>
    public const string Condition = "n > 0 and a < e and (not closed or m >= n)";

    // The rows one call evaluates: the evaluator's own batch, so the results a call leaves stay in the cache
    // for the fold that reads them (work/m3-rules-compile/progress.md, T2: 256 rows a batch).
    private const int RowsACall = 256;

    // Where a tick starts in the table moves on by a prime, so no two ticks of a pass walk it from the same row.
    private const ulong StartStride = 7919;

    private const long FixedOne = 1L << 32;

    /// <summary>
    /// What a measured tick may cost. The goal's provisional budget was a median of 3 ms
    /// (work/m3-rules-compile/goal.md, <c>Performance</c>). Five Release runs on the owner's PC measured
    /// medians of 1.530 to 1.540 ms, 99th percentiles to 1.635 ms and a slowest tick of 2.237 ms
    /// (work/m3-rules-compile/progress.md, T7), so the median is tightened to 1.9x the slowest median measured
    /// and the 99th percentile set at 2.5x the worst, the multipliers the suite's other budgets use, which
    /// leave room for the owner's own game beside the run. The slowest tick keeps the frame at 144 fps:
    /// 100,000 rule results may not cost a whole frame, however loaded the machine. A provisional budget may
    /// be tightened and never loosened.
    /// </summary>
    public static readonly TickBudget Budget = new(
        Median: TimeSpan.FromMilliseconds(2.9),
        Percentile99: TimeSpan.FromMilliseconds(4.1),
        Maximum: TimeSpan.FromMilliseconds(6.9));

    private static readonly RuleValueCatalogue Catalogue = new(
    [
        Readable("a", RuleValueType.Fixed64), Readable("b", RuleValueType.Fixed64), Readable("c", RuleValueType.Fixed64),
        Readable("d", RuleValueType.Fixed64), Readable("e", RuleValueType.Fixed64), Readable("f", RuleValueType.Fixed64),
        Readable("one", RuleValueType.Fixed64), Readable("zero", RuleValueType.Fixed64), Readable("half", RuleValueType.Fixed64),
        Readable("m", RuleValueType.Whole), Readable("n", RuleValueType.Whole), Readable("closed", RuleValueType.Bool),
    ]);

    private readonly int _rows;
    private readonly CompiledRule _formula;
    private readonly CompiledRule _condition;
    private readonly long[] _scratch;
    private readonly long[] _formulaResults = new long[RowsACall];
    private readonly long[] _conditionResults = new long[RowsACall];
    private readonly int[] _formulaFailures = new int[RowsACall];
    private readonly int[] _conditionFailures = new int[RowsACall];
    private Table _table;

    /// <summary>The scenario's own tick: <see cref="EvaluationsPerTick"/> rows.</summary>
    public RulesLoad()
        : this(EvaluationsPerTick)
    {
    }

    /// <summary>
    /// A tick of <paramref name="evaluationsPerTick"/> rows, for a caller that wants the tick without the
    /// scenario's size: the table's first rows and what each rule gives for them are the same at any size.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A tick of no evaluations measures nothing.</exception>
    public RulesLoad(int evaluationsPerTick)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(evaluationsPerTick);

        _rows = evaluationsPerTick;
        _table = Table.Drawn(evaluationsPerTick);
        _formula = Compiled(Formula, RuleValueType.Fixed64, line: 1);
        _condition = Compiled(Condition, RuleValueType.Bool, line: 2);
        _scratch = new long[int.Max(_formula.ScratchLength, _condition.ScratchLength)];
    }

    /// <summary>
    /// The fold of everything the ticks so far evaluated: the raw bits of each formula result, 1 for each
    /// condition that held, and the failure number of any row that failed. Zero until the first tick. Read
    /// after a pass to prove the pass ran: no evaluation can be dropped while its result is folded here.
    /// </summary>
    public ulong Accumulated { get; private set; }

    /// <summary>
    /// Evaluates the condition and the formula for every row of the table, once each, starting at a row that
    /// <paramref name="tick"/> chooses and walking round, and folds what they give onto <see cref="Accumulated"/>.
    /// </summary>
    public void RunTick(long tick)
    {
        var row = (int)(unchecked((ulong)tick * StartStride) % (ulong)_rows);
        var fold = Accumulated;
        var remaining = _rows;
        while (remaining > 0)
        {
            var count = int.Min(int.Min(RowsACall, remaining), _rows - row);
            _condition.Evaluate(ref _table, row, count, _scratch, _conditionResults, _conditionFailures);
            _formula.Evaluate(ref _table, row, count, _scratch, _formulaResults, _formulaFailures);
            fold = Folded(fold, count);

            row += count;
            if (row == _rows)
            {
                row = 0;
            }

            remaining -= count;
        }

        Accumulated = fold;
    }

    // A failed row's result means nothing, so it is folded as 0 and the row's failure number says it failed.
    private ulong Folded(ulong fold, int count)
    {
        for (var index = 0; index < count; index++)
        {
            var conditionFailure = _conditionFailures[index];
            var formulaFailure = _formulaFailures[index];
            var holds = conditionFailure == 0 ? _conditionResults[index] : 0;
            var raw = formulaFailure == 0 ? _formulaResults[index] : 0;
            fold = unchecked(fold + (ulong)raw + (ulong)holds + (uint)conditionFailure + (uint)formulaFailure);
        }

        return fold;
    }

    private static RuleValue Readable(string name, RuleValueType type) => new(name, type) { Readable = true };

    // The scenario's rules are its own, so one that does not compile is the scenario breaking.
    private static CompiledRule Compiled(string text, RuleValueType type, int line)
    {
        var start = new RulePosition(EngineSuite.Name, "rules-load", line, 1);
        if (!RuleParser.TryParse(text, start, out var tree, out var error))
        {
            throw new InvalidOperationException($"The rules-load rule '{text}' does not parse: {error.Message}");
        }

        if (!RuleChecker.TryCheckFormula(tree, type, Catalogue, out var rule, out var errors))
        {
            throw new InvalidOperationException($"The rules-load rule '{text}' is not a {type}: {errors[0].Message}");
        }

        return RuleCompiler.Compile(rule);
    }

    /// <summary>
    /// The scenario's values, a column each in the catalogue's order: a <c>Fixed64</c> as its raw steps and a
    /// <c>bool</c> as 0 or 1. The stand-in for the stores a system will hand a rule.
    /// </summary>
    private readonly struct Table(long[][] columns) : IRuleValues
    {
        public ReadOnlySpan<long> Column(int value, int firstRow, int count) => columns[value].AsSpan(firstRow, count);

        // Every value of a row is drawn before the next row's, from one SplitMix64 stream seeded with 1: a
        // price-like a and c in [0, 128), rates b and d in [0, 1), a limit e in [0, 256), an f in [-1, 1),
        // counts m in [0, 1000) and n in [-250, 750), and closed for half the rows.
        public static Table Drawn(int rows)
        {
            var columns = new long[Catalogue.Values.Length][];
            for (var value = 0; value < columns.Length; value++)
            {
                columns[value] = new long[rows];
            }

            ulong state = 1;
            for (var row = 0; row < rows; row++)
            {
                columns[0][row] = (long)(Next(ref state) >> 25);
                columns[1][row] = (long)(Next(ref state) >> 32);
                columns[2][row] = (long)(Next(ref state) >> 25);
                columns[3][row] = (long)(Next(ref state) >> 32);
                columns[4][row] = (long)(Next(ref state) >> 24);
                columns[5][row] = (long)Next(ref state) >> 31;
                columns[6][row] = FixedOne;
                columns[7][row] = 0;
                columns[8][row] = FixedOne / 2;
                columns[9][row] = (long)(Next(ref state) % 1000);
                columns[10][row] = (long)(Next(ref state) % 1000) - 250;
                columns[11][row] = (long)(Next(ref state) & 1);
            }

            return new Table(columns);
        }

        // SplitMix64 (Steele, Lea and Flood): the stream the spike drew its table from, written out so every
        // machine draws the same (work/m3-rules-compile/progress.md, T2).
        private static ulong Next(ref ulong state)
        {
            unchecked
            {
                state += 0x9E37_79B9_7F4A_7C15;
                var mixed = state;
                mixed = (mixed ^ (mixed >> 30)) * 0xBF58_476D_1CE4_E5B9;
                mixed = (mixed ^ (mixed >> 27)) * 0x94D0_49BB_1331_11EB;
                return mixed ^ (mixed >> 31);
            }
        }
    }
}
