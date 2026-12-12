// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Sim;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The load <c>engine:content-load</c> measures: a whole content load of <c>content-read</c>'s pack - the
/// pack read, its 20,000 defs bound, every reference of theirs resolved and the defs database built - through
/// the one call a game makes to load its content (<see cref="ContentLoad.Of"/>). Named for the whole load and
/// not for the scenario, because <c>content-read</c>'s own load is the pack and the fixture this one reuses
/// (<see cref="ContentReadLoad"/>), which is checked and written in the scenario's start and not timed.
/// Public so the tests and the suite can run it, as that load is.
/// </summary>
public sealed class WholeContentLoad
{
    /// <summary>
    /// The ticks of a pass before the measured ones, and the measured ticks: content-read's counts, for
    /// content-read's reasons (<see cref="EngineSuite"/>) - this tick is that tick with two more stages in
    /// it, so it is the most expensive in the suite beside it, and an odd count of measured ticks puts the
    /// median on the middle tick.
    /// </summary>
    public const int WarmUpTicks = 5;

    /// <summary>The measured ticks of a pass.</summary>
    public const int MeasuredTicks = 11;

    /// <summary>
    /// What a measured tick may cost: the goal's provisional median of 400 ms for the whole load of 20,000
    /// defs and their 40,000 references (work/m3-defs-database/goal.md, <c>Performance</c>), which stands.
    /// Thirteen Release passes on the owner's PC measured medians of 275 to 620 ms, the quiet ones 275 to
    /// 308 ms, and every number past 400 ms came in a pass where scenarios this load does not touch missed
    /// their budgets too (progress.md, T5); 1.9x the quietest of them, the multiplier the suite's other
    /// budgets were tightened by, is past the owner's own number, so there is nothing to tighten it to.
    ///
    /// The 99th percentile and the slowest tick, which the provisional did not name, are content-read's: this
    /// is that tick with two more stages in it, so its tail is allowed no more than that tick's, and 900 ms
    /// is 2.25x this median where content-read's is 3x its own. The quiet passes measured tails of 332 to
    /// 434 ms. A provisional budget may be tightened and never loosened.
    /// </summary>
    public static readonly TickBudget Budget = new(
        Median: TimeSpan.FromMilliseconds(400),
        Percentile99: TimeSpan.FromMilliseconds(900),
        Maximum: TimeSpan.FromMilliseconds(900));

    // The content this load carries no rule of its own kind: the generated defs hold no modifier and no
    // effect, so an empty catalogue is what a load of them takes (ContentLoad.Of).
    private static readonly RuleValueCatalogue NoRuleValues = new([]);

    private readonly ContentReadLoad _content;
    private readonly DefTypeRegistry _defTypes;

    /// <summary>The whole load of the machine's bench pack, the one <c>content-read</c> reads.</summary>
    public WholeContentLoad()
        : this(new ContentReadLoad())
    {
    }

    /// <summary>
    /// The same load over <paramref name="content"/>'s pack, for a test that must not write over the fixture
    /// a measurement on this machine reads.
    /// </summary>
    /// <param name="content">The load whose pack is read, bound and resolved.</param>
    public WholeContentLoad(ContentReadLoad content)
    {
        ArgumentNullException.ThrowIfNull(content);

        _content = content;

        // Registered once, here in the start, as content-read registers them: a tick measures the load a
        // game runs and not the registration it does once at launch.
        _defTypes = ModuleDefTypes.Of(new ContentReadModule());
    }

    /// <summary>
    /// How many defs the ticks run so far bound; none until one has run. A tick binds all 20,000 or throws,
    /// so the count says which ticks really ran: nothing in the loop can be dropped while it is read after
    /// the pass.
    /// </summary>
    public long DefsBound { get; private set; }

    /// <summary>
    /// How many references those ticks resolved; none until one has run. Every def of the pack refers to two
    /// others, so a tick resolves 40,000 or throws: the count says the references of the load really resolve
    /// and that the pass did not measure a load that reported a fault.
    /// </summary>
    public long ReferencesResolved { get; private set; }

    /// <summary>
    /// What the pass produced, as its report line says it: the defs its ticks bound and the references those
    /// ticks resolved.
    /// </summary>
    public string Produced => FormattableString.Invariant(
        $"{DefsBound} defs bound, {ReferencesResolved} references resolved");

    /// <summary>
    /// Reads, binds and resolves the pack and builds its database, as a game's own load does.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The load reported a fault, so it bound no def, resolved no reference and built no database. A tick
    /// measuring one would measure the fault path instead of the work.
    /// </exception>
    public void RunTick()
    {
        using var packs = PackSet.Open(_content.Sources);
        var load = ContentLoad.Of(packs, _defTypes, NoRuleValues);
        if (!load.Ok || load.Database is null)
        {
            throw new InvalidOperationException(
                $"The benchmark's own pack under '{_content.Folder}' did not load into a database: "
                    + $"{(load.Ok ? "no database was built" : load.Errors[0].ToString())}");
        }

        DefsBound += load.Defs.Length;
        ReferencesResolved += load.ReferencesResolved;
    }
}
