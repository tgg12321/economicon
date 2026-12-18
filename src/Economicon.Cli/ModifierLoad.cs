// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The <c>modifier-load</c> scenario: a tick that combines the eight modifiers of one registered value onto
/// the base of each of 100,000 rows, four adds and then four multiplies, each amount a rule evaluated over
/// the row (<see cref="ValueModifiers.Combine"/>). The modifiers come from a pack on the disk, read and
/// checked and compiled through the one path a game's and a mod's content takes, so the tick measures the
/// combining of content a modder could have written. Synthetic, with no game meaning. Public so the tests
/// and the suite can run it, as <see cref="RulesLoad"/> is.
/// </summary>
public sealed class ModifierLoad
{
    /// <summary>The values one tick combines the modifiers of (goal.md, <c>Performance</c>).</summary>
    public const int ValuesPerTick = 100_000;

    /// <summary>The modifiers the pack carries for that value: four adds and four multiplies.</summary>
    public const int ModifiersPerValue = 8;

    /// <summary>
    /// The ticks of a pass before the measured ones, and the measured ticks: rules-load's counts and for its
    /// reasons (<see cref="RulesLoad.WarmUpTicks"/>), this tick being of the same order and kind.
    /// </summary>
    public const int WarmUpTicks = 5;

    /// <summary>The measured ticks of a pass.</summary>
    public const int MeasuredTicks = 101;

    // The rows one call combines: the evaluator's own batch, the rows a modifier's amount is evaluated for at
    // a time (ValueModifiers.Combine), so the amounts a call leaves stay in the cache for the fold after it.
    private const int RowsACall = 256;

    // Where a tick starts in the table moves on by a prime, so no two ticks of a pass walk it from the same row.
    private const ulong StartStride = 7919;

    private const long FixedOne = 1L << 32;

    // Named after what writes it, so a folder found on a machine says where it came from, and the same name
    // on every run (PatchedContentLoad). A test's folder carries the same prefix, which is what the load will
    // delete under (CLAUDE.md, on deleting files).
    private const string FolderPrefix = "economicon-bench-modifier-load";

    /// <summary>
    /// What a measured tick may cost. The goal's provisional budget is a median of 3 ms (goal.md,
    /// <c>Performance</c>); the 99th percentile is rules-load's in proportion to its median, that tick being
    /// the nearest in kind (<see cref="RulesLoad.Budget"/>), and the slowest tick keeps a frame at 144 fps:
    /// 100,000 combined values may not cost a whole frame, however loaded the machine. A budget may be
    /// tightened and never loosened.
    /// </summary>
    public static readonly TickBudget Budget = new(
        Median: TimeSpan.FromMilliseconds(3.0),
        Percentile99: TimeSpan.FromMilliseconds(4.3),
        Maximum: TimeSpan.FromMilliseconds(6.9));

    private readonly int _rows;
    private readonly long[] _bases;
    private readonly ModifierScratch _scratch;
    private readonly long[] _results = new long[RowsACall];
    private readonly ModifierFailure[] _failures = new ModifierFailure[RowsACall];
    private Table _table;

    /// <summary>The scenario's own tick: <see cref="ValuesPerTick"/> values, the machine's one fixture.</summary>
    public ModifierLoad()
        : this(ValuesPerTick, Path.Combine(Path.GetTempPath(), FolderPrefix))
    {
    }

    /// <summary>
    /// A tick of <paramref name="valuesPerTick"/> values over a pack in <paramref name="folder"/>, for a test
    /// that wants the tick without the scenario's size and must not write over the fixture a measurement on
    /// this machine reads: the table's first rows and what the modifiers give for them are the same at any size.
    /// </summary>
    /// <param name="valuesPerTick">How many values a tick combines the pack's modifiers onto.</param>
    /// <param name="folder">
    /// Where the pack is. Writing it removes whatever is there, so it must be a folder of this load's own:
    /// under the machine's temporary folder, named with the fixture's prefix.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">A tick of no values measures nothing.</exception>
    /// <exception cref="InvalidOperationException">The load's own pack did not load.</exception>
    public ModifierLoad(int valuesPerTick, string folder)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(valuesPerTick);

        (Folder, WrotePack) = BenchPackFixture.Written(folder, FolderPrefix, ModifierLoadPack.Files());

        // Registered once, here in the start, as the suite's other loads register theirs: a tick measures the
        // combining and not the registration a host does at launch.
        var module = new ModifierLoadModule();
        using var packs = PackSet.Open([Folder]);
        var load = ContentLoad.Of(packs, ModuleDefTypes.Of(module), ModuleRuleValues.Of(module));
        if (!load.Ok)
        {
            throw new InvalidOperationException(
                $"The benchmark's own pack under '{Folder}' did not load: {load.Errors[0]}");
        }

        Modifiers = load.Rules.ModifiersOf(ModifierLoadPack.Rate);
        _scratch = new ModifierScratch(Modifiers);
        _rows = valuesPerTick;
        var columns = Drawn(valuesPerTick);
        _bases = columns[0];
        _table = new Table(columns);
    }

    /// <summary>The folder the pack is read from, its manifest at the top of it.</summary>
    public string Folder { get; }

    /// <summary>
    /// Whether this load had to write the pack rather than read the one already there. It is written once per
    /// machine and read by every pass after that, as the suite's other generated packs are
    /// (<see cref="PatchedContentLoad.WroteMod"/>).
    /// </summary>
    public bool WrotePack { get; }

    /// <summary>
    /// The modifiers a tick combines, as the load compiled them: the adds first and then the multiplies,
    /// whatever order the pack's file wrote them in (docs/formats/modifiers.md).
    /// </summary>
    public ValueModifiers Modifiers { get; }

    /// <summary>
    /// The fold of everything the ticks so far combined: the raw bits of each result and the place of any
    /// modifier that failed. Zero until the first tick. Read after a pass to prove the pass ran: no value can
    /// be dropped while its result is folded here.
    /// </summary>
    public ulong Accumulated { get; private set; }

    /// <summary>
    /// Combines the value's modifiers onto the base of every row of the table, once each, starting at a row
    /// that <paramref name="tick"/> chooses and walking round, and folds what they give onto
    /// <see cref="Accumulated"/>.
    /// </summary>
    public void RunTick(long tick)
    {
        var row = (int)(unchecked((ulong)tick * StartStride) % (ulong)_rows);
        var fold = Accumulated;
        var remaining = _rows;
        while (remaining > 0)
        {
            var count = int.Min(int.Min(RowsACall, remaining), _rows - row);
            Modifiers.Combine(ref _table, row, count, _bases.AsSpan(row, count), _scratch, _results, _failures);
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

    // A failed row's result is the base the modifier failed on, which means nothing, so it is folded as 0 and
    // the row's failed modifier says which one failed. The table's values keep every row inside Fixed64, so a
    // pass whose fold differs from the one the tests pin is a pass that combined something else.
    private ulong Folded(ulong fold, int count)
    {
        for (var index = 0; index < count; index++)
        {
            var failure = _failures[index];
            var raw = failure.Modifier == 0 ? _results[index] : 0;
            fold = unchecked(fold + (ulong)raw + (uint)failure.Modifier);
        }

        return fold;
    }

    // Every value of a row is drawn before the next row's, from one SplitMix64 stream seeded with 1, into a
    // range that keeps the combined result inside Fixed64 and off the rounding of very small steps: a base
    // rate in [0, 64), four amounts in [0, 1), three scales in [0.75, 1.25) and a boost in [0, 0.25). The
    // last two columns hold the same number on every row: a rule cannot hold a number with a fraction
    // (work/m3-rules-compile/questions.md, A3).
    private static long[][] Drawn(int rows)
    {
        var columns = new long[ModifierLoadModule.Values][];
        for (var value = 0; value < columns.Length; value++)
        {
            columns[value] = new long[rows];
        }

        ulong state = 1;
        for (var row = 0; row < rows; row++)
        {
            columns[0][row] = (long)(Next(ref state) >> 26);
            columns[1][row] = (long)(Next(ref state) >> 32);
            columns[2][row] = (long)(Next(ref state) >> 32);
            columns[3][row] = (long)(Next(ref state) >> 32);
            columns[4][row] = (long)(Next(ref state) >> 32);
            columns[5][row] = (3L << 30) + (long)(Next(ref state) >> 33);
            columns[6][row] = (3L << 30) + (long)(Next(ref state) >> 33);
            columns[7][row] = (3L << 30) + (long)(Next(ref state) >> 33);
            columns[8][row] = (long)(Next(ref state) >> 34);
            columns[9][row] = FixedOne / 2;
            columns[10][row] = FixedOne;
        }

        return columns;
    }

    // SplitMix64 (Steele, Lea and Flood), written out so every machine draws the same table (RulesLoad).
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

    /// <summary>
    /// The scenario's values, a column each in the order the module registered them, as their raw
    /// <c>Fixed64</c> steps: the stand-in for the stores a system will hand a value's modifiers.
    /// </summary>
    private readonly struct Table(long[][] columns) : IRuleValues
    {
        public ReadOnlySpan<long> Column(int value, int firstRow, int count) => columns[value].AsSpan(firstRow, count);
    }
}
