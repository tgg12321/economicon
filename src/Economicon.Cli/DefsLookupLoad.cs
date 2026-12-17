// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Sim;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The <c>defs-lookup</c> scenario: a tick that does nothing but read one field of a def by its slot,
/// <see cref="ReadsPerTick"/> times, out of the database <c>content-read</c>'s 20,000 defs leave behind. The
/// reads are of one def type and in a fixed scattered order - the order a store column of content references
/// reaches the defs in - which is the shape the read path was measured on
/// (work/m3-defs-database/progress.md, T1). Reading the pack and building the database happen in the
/// scenario's start, which is not timed, as <see cref="ContentReadLoad"/> writes its pack there. Public so
/// the tests and the suite can run it, as <see cref="RulesLoad"/> is.
/// </summary>
public sealed class DefsLookupLoad
{
    /// <summary>The reads of a def field one tick does (work/m3-defs-database/goal.md, <c>Performance</c>).</summary>
    public const int ReadsPerTick = 1_000_000;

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
    /// What a measured tick may cost. The goal's provisional budget is a median of 2 ms for the million
    /// reads, about 2 ns a read, and zero bytes (work/m3-defs-database/goal.md, <c>Performance</c>). The
    /// median stays where the goal set it: five Release runs on the owner's PC, with his own game and a
    /// virtual machine running beside them, measured medians of 1.272 to 1.666 ms, and 1.9x the slowest of
    /// those - the multiplier the suite's other budgets were tightened by - is past the owner's own number,
    /// so there is nothing to tighten it to (work/m3-defs-database/progress.md, T4).
    ///
    /// The 99th percentile and the slowest tick, which the provisional did not name: the 99th percentile at
    /// 2.5x the worst of those runs (1.967 ms), the multiplier the suite's other budgets use, which leaves
    /// room for the owner's game beside the run; and the slowest tick at the whole frame at 144 fps, as the
    /// suite's other millisecond ticks have - a million reads of a def field may not cost a frame, however
    /// loaded the machine. A provisional budget may be tightened and never loosened.
    /// </summary>
    public static readonly TickBudget Budget = new(
        Median: TimeSpan.FromMilliseconds(2),
        Percentile99: TimeSpan.FromMilliseconds(4.9),
        Maximum: TimeSpan.FromMilliseconds(6.9));

    // Which of content-read's four def types the tick reads: the first, whose record holds a whole number to
    // read. One type, because a slot is read as the record type its def type was registered with.
    private const int TheTypeRead = 0;

    // The state the scattered order is drawn from, a seed of its own, so every machine and every process
    // reads the same slots in the same order (.claude/rules/determinism.md).
    private const ulong Seed = 0x4445_4653_4C4B_5021;

    private readonly DefDatabase _database;

    // The slots a tick reads, drawn once in the start. An array, where the suite's arithmetic loads generate
    // their arguments as they go: the scatter must not be part of what a tick is measured on, and this is the
    // shape T1 measured the layouts and the budget on (progress.md, T1).
    private readonly int[] _slots;

    /// <summary>The scenario's own tick: <see cref="ReadsPerTick"/> reads of the machine's bench pack.</summary>
    public DefsLookupLoad()
        : this(new ContentReadLoad(), ReadsPerTick)
    {
    }

    /// <summary>
    /// The same tick over <paramref name="content"/>'s pack and at <paramref name="readsPerTick"/> reads, for
    /// a test that wants the loop without the scenario's size or without the fixture a measurement on this
    /// machine reads: the slots it draws and the field it reads are the same at any size.
    /// </summary>
    /// <param name="content">The load whose pack holds the defs to read.</param>
    /// <param name="readsPerTick">The reads one tick does.</param>
    /// <exception cref="ArgumentOutOfRangeException">A tick of no reads measures nothing.</exception>
    /// <exception cref="InvalidOperationException">
    /// The pack did not load, or loaded without a database, so there is nothing to read by slot.
    /// </exception>
    public DefsLookupLoad(ContentReadLoad content, int readsPerTick)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(readsPerTick);

        _database = DatabaseOf(content);
        _slots = ScatteredSlots(_database, readsPerTick);
    }

    /// <summary>
    /// How many def fields the ticks so far read; none until one has run. A tick reads every slot it was
    /// given or throws, so the count says which ticks really ran: nothing in the loop can be dropped while it
    /// is read after the pass.
    /// </summary>
    public long Reads { get; private set; }

    /// <summary>
    /// The fold of every field the ticks so far read, each tick's own number folded in with it; zero until
    /// the first tick. Read after a pass to prove the pass ran: no read can be dropped, and no tick skipped,
    /// while the fold leaves the method.
    /// </summary>
    public ulong Accumulated { get; private set; }

    /// <summary>How many defs the database the tick reads holds: all of the pack's.</summary>
    public int Defs => _database.Count;

    /// <summary>
    /// What the pass produced, as its report line says it: the fields its ticks read, and what they folded to.
    /// </summary>
    public string Produced =>
        FormattableString.Invariant($"{Reads} fields read, fold 0x{Accumulated:X16}");

    /// <summary>
    /// Reads the tick's field of every slot it was given, in the order they were drawn, and folds the values
    /// and <paramref name="tick"/> onto <see cref="Accumulated"/>.
    /// </summary>
    /// <param name="tick">The tick's own number, folded in so a skipped tick shows.</param>
    public void RunTick(long tick)
    {
        // The database and the slots are read into locals once a tick: a million reads then measure the
        // lookup and not a field load of this object.
        var database = _database;
        var slots = _slots;
        var fold = 0UL;
        foreach (var slot in slots)
        {
            fold = unchecked(fold + (ulong)database.Get<ContentReadThing>(slot).Count);
        }

        Accumulated = unchecked(Accumulated + fold + (ulong)tick);
        Reads += slots.Length;
    }

    // The database of content-read's pack, read and bound through the calls a game makes. A faulted load
    // builds none, so a tick measuring one would measure nothing of the read path.
    private static DefDatabase DatabaseOf(ContentReadLoad content)
    {
        using var packs = PackSet.Open(content.Sources);
        var load = ContentLoad.Of(packs, ModuleDefTypes.Of(new ContentReadModule()), new RuleValueCatalogue([]));
        if (!load.Ok)
        {
            throw new InvalidOperationException(
                $"The benchmark's own pack under '{content.Folder}' did not load: {load.Errors[0]}");
        }

        // A load that reported no fault has a database (ContentLoad.Database).
        return load.Database!;
    }

    // The slots to read: every def of the one type, each found by its own pack:name once here - resolving a
    // name happens at load and never on the read path (goal.md, *Lookup with no allocation*) - and then drawn
    // from in a fixed scattered order.
    private static int[] ScatteredSlots(DefDatabase database, int readsPerTick)
    {
        var ofTheType = new int[ContentReadLoad.DefsPerType];
        for (var def = 0; def < ofTheType.Length; def++)
        {
            var id = new NamespacedId(ContentReadPack.DefId(TheTypeRead, def));
            if (!database.TryGetSlot(id, out ofTheType[def]))
            {
                throw new InvalidOperationException(
                    $"The benchmark's own pack has no def '{id}' for the lookup to read.");
            }
        }

        var slots = new int[readsPerTick];
        var state = Seed;
        for (var read = 0; read < slots.Length; read++)
        {
            // The high bits of each step, which are the ones worth drawing from (LoadGenerator), as a
            // non-negative number: a scattered order, the same on every machine.
            state = LoadGenerator.Next(state);
            slots[read] = ofTheType[(int)(state >> 33) % ofTheType.Length];
        }

        return slots;
    }
}
