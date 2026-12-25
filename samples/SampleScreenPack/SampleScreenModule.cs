// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace SampleScreenPack;

/// <summary>
/// The sample screen's simulation side: a bounded set of lines that publish their number and a reading that
/// moves every tick, which is the synthetic data the screen is drawn from. It registers through the same
/// calls a mod uses, so what the screen shows reaches it the way a game's own data would.
/// </summary>
public sealed class SampleScreenModule : IModule
{
    /// <summary>How many lines the set holds when nothing says otherwise.</summary>
    public const int DefaultLines = 16;

    /// <summary>
    /// How many rows the table's set holds when nothing says otherwise, which is the ten thousand the sample
    /// screen is built to show (work/m5-sample-screen goal.md, <i>a 10,000-row table over published sim data</i>).
    /// </summary>
    public const int DefaultEntries = 10_000;

    /// <summary>
    /// The publication's one column, which holds a line's reading. The line's own number is what the reading
    /// is built from and never moves, so it stays a component of the entity and is not published: a list on
    /// the screen shows one column, and the one worth showing is the one that moves.
    /// </summary>
    public const int ReadingColumn = 0;

    /// <summary>
    /// The entries' column holding a row's own number. The four entry columns are the store's columns and
    /// the publication's alike: the publication declares them in this order, so a reader told column 1 is
    /// told about the group whichever side it reads from.
    /// </summary>
    public const int EntryNumberColumn = 0;

    /// <summary>The entries' column holding which group a row is in.</summary>
    public const int EntryGroupColumn = 1;

    /// <summary>The entries' column holding the reading that moves every tick.</summary>
    public const int EntryReadingColumn = 2;

    /// <summary>The entries' column holding that reading as a share of the whole range.</summary>
    public const int EntryShareColumn = 3;

    /// <summary>
    /// How many groups the entries are spread over. Many rows to a group, which is what makes sorting the
    /// table by its group column a sort full of ties.
    /// </summary>
    public const int EntryGroups = 8;

    /// <summary>
    /// The range store's column holding the highest reading the lines hold on a tick, which is the first
    /// series of the screen's chart. The publication declares the two columns in this order.
    /// </summary>
    public const int RangeHighestColumn = 0;

    /// <summary>The range store's column holding the lowest, which is the chart's second series.</summary>
    public const int RangeLowestColumn = 1;

    /// <summary>
    /// The one column of the steps store, which holds how far the lines have been stepped on. A table store
    /// of one row and one column: the sample's whole changeable state, so a state query over that one field
    /// says what every command of this run has done.
    /// </summary>
    public const int StepsColumn = 0;

    /// <summary>
    /// The most steps one command may order at once, which is the whole cycle a reading runs through. The
    /// action refuses more: the number comes off a wire or a save and is the player's, not the engine's.
    /// </summary>
    public const long MostStepsAtOnce = SampleReading.CycleTicks;

    private readonly int _lines;
    private readonly int _entries;

    /// <summary>The sets at their built-in sizes.</summary>
    public SampleScreenModule()
        : this(DefaultLines, DefaultEntries)
    {
    }

    /// <summary>
    /// The sets at sizes a host chooses. The numbers come from outside the mechanism so a pack can set them
    /// later without this being rewritten.
    /// </summary>
    /// <param name="lines">How many lines the list's set holds.</param>
    /// <param name="entries">How many rows the table's set holds.</param>
    /// <exception cref="ArgumentOutOfRangeException">Fewer than one line, or fewer than one row.</exception>
    public SampleScreenModule(int lines, int entries)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(lines, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(entries, 1);
        _lines = lines;
        _entries = entries;
    }

    /// <summary>A line's own number, which is what the screen shows it by.</summary>
    public static NamespacedId NumberId => new("samplescreen:line-number");

    /// <summary>A line's reading, as a fixed-point value a view turns into the float it draws.</summary>
    public static NamespacedId ReadingId => new("samplescreen:line-reading");

    /// <summary>The publication a view subscribes to for everything the screen shows.</summary>
    public static NamespacedId Lines => new("samplescreen:lines");

    /// <summary>How far the lines have been stepped on, as a store a state query names a field of.</summary>
    public static NamespacedId StepsId => new("samplescreen:steps");

    /// <summary>The table's rows, as a store a state query names a field of.</summary>
    public static NamespacedId EntriesId => new("samplescreen:entries");

    /// <summary>The publication the screen's table reads: every entry's four columns, every tick.</summary>
    public static NamespacedId Entries => new("samplescreen:entries");

    /// <summary>
    /// The spread of the lines' readings, as a store a state query names a field of: one row of a highest
    /// and a lowest.
    /// </summary>
    public static NamespacedId RangeId => new("samplescreen:range");

    /// <summary>The publication the screen's chart reads: that one row's two columns, every tick.</summary>
    public static NamespacedId Range => new("samplescreen:range");

    /// <summary>
    /// The command type a click on the screen's own button gives: it carries how many steps to order, and
    /// the action it runs steps the lines on by that many.
    /// </summary>
    public static NamespacedId StepCommand => new("samplescreen:step");

    /// <summary>
    /// The ID this module registers itself under, which a registry of view models names as the registrant of
    /// the sample's own.
    /// </summary>
    public static NamespacedId ModuleId => new("samplescreen:base");

    /// <inheritdoc />
    public NamespacedId Id => ModuleId;

    /// <inheritdoc />
    public ModuleVersion Version { get; } = new(1, 0, 0);

    /// <inheritdoc />
    public IReadOnlyList<NamespacedId> DependsOn { get; } = [];

    /// <inheritdoc />
    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var lines = new SampleLines(builder, _lines);
        var entries = new SampleEntries(builder, _entries);
        var range = new SampleRange(builder);
        builder.AddSystem(
            new SystemDeclaration(new NamespacedId("samplescreen:fill"), SystemPhase.PreUpdate, new FillSystem(lines))
            {
                Writes = [NumberId, ReadingId],
            });
        builder.AddSystem(
            new SystemDeclaration(new NamespacedId("samplescreen:move"), SystemPhase.Update, new MoveSystem(lines))
            {
                Reads = [NumberId, StepsId],
                Writes = [ReadingId],
            });
        var step = builder.AddAction(
            new ActionDeclaration<long>(new NamespacedId("samplescreen:step-the-lines"), new StepTheLines(lines))
            {
                Writes = [StepsId],
            });
        builder.AddCommandType(StepCommand, step, ReadSteps);
        builder.AddSystem(
            new SystemDeclaration(
                new NamespacedId("samplescreen:number-the-entries"), SystemPhase.PreUpdate, new NumberSystem(entries))
            {
                Writes = [EntriesId],
            });
        builder.AddSystem(
            new SystemDeclaration(
                new NamespacedId("samplescreen:move-the-entries"), SystemPhase.Update, new MoveEntriesSystem(lines, entries))
            {
                Reads = [StepsId],
                Writes = [EntriesId],
            });
        builder.AddSystem(
            new SystemDeclaration(
                new NamespacedId("samplescreen:range-the-lines"), SystemPhase.Update, new RangeSystem(lines, range))
            {
                Reads = [StepsId],
                Writes = [RangeId],
            });
        Publish(builder);
    }

    // The three publications the screen reads, one per widget group it feeds: the lines its list shows, the
    // spread its chart follows, and the entries its table holds.
    private static void Publish(ModuleBuilder builder)
    {
        builder.AddPublication(
            new PublicationDeclaration(Lines)
            {
                Components = [ReadingId],
                Reads = [ReadingId],
            });
        builder.AddPublication(
            new PublicationDeclaration(
                Range,
                new PublishedColumn(RangeId, RangeHighestColumn),
                new PublishedColumn(RangeId, RangeLowestColumn))
            {
                Reads = [RangeId],
            });
        builder.AddPublication(
            new PublicationDeclaration(
                Entries,
                new PublishedColumn(EntriesId, EntryNumberColumn),
                new PublishedColumn(EntriesId, EntryGroupColumn),
                new PublishedColumn(EntriesId, EntryReadingColumn),
                new PublishedColumn(EntriesId, EntryShareColumn))
            {
                Reads = [EntriesId],
            });
    }

    // The payload reader of the module's command type, an instance method for the reason
    // Economicon.Sim.CommandLoadModule.ReadOrder gives: Roslyn keeps the delegate it makes of a static
    // method in a static field, and a simulation assembly holds no static state a world could reach
    // (.claude/rules/determinism.md).
    private long ReadSteps(ref ByteReader reader) => reader.ReadInt64("steps");

    // Steps the lines on by what one command ordered. The number was written by a player, a peer or a save,
    // so it is checked here rather than taken as given: the whole cycle at once is the most that means
    // anything, and nothing at all or a step backwards is no order.
    private sealed class StepTheLines(SampleLines lines) : IAction<long>
    {
        // Read once, as a module reads every ID it names: a rejection on the tick path builds no text.
        private readonly ActionVerdict _outOfRange =
            ActionVerdict.RejectedBecause(new NamespacedId("samplescreen:steps-out-of-range"));

        public ActionVerdict Validate(in SystemContext context, in long input) =>
            input is > 0 and <= MostStepsAtOnce ? ActionVerdict.Accepted : _outOfRange;

        public void Apply(in SystemContext context, in long input) => lines.Step(input);
    }

    private sealed class FillSystem(SampleLines lines) : ISystem
    {
        public void Run(in SystemContext context) => lines.Fill(in context);
    }

    private sealed class MoveSystem(SampleLines lines) : ISystem
    {
        public void Run(in SystemContext context) => lines.Move(context.Tick);
    }

    private sealed class NumberSystem(SampleEntries entries) : ISystem
    {
        public void Run(in SystemContext context) => entries.Number(context.Tick);
    }

    // The entries move with the steps the lines do, so one click on the screen's button moves the list and
    // the table together rather than only the list.
    private sealed class MoveEntriesSystem(SampleLines lines, SampleEntries entries) : ISystem
    {
        public void Run(in SystemContext context) => entries.Move(context.Tick, lines.Steps);
    }

    // Records the spread of this tick's readings for the screen's chart. It works the spread out from the
    // steps ordered so far and the tick, as the readings themselves are worked out, so the world's first
    // tick already has one (SampleLines.RangeOfReadings).
    private sealed class RangeSystem(SampleLines lines, SampleRange range) : ISystem
    {
        public void Run(in SystemContext context) => range.Record(lines.RangeOfReadings(context.Tick));
    }
}
