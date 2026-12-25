// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Content;

/// <summary>
/// One load of a game's content, run in stages: the packs read and ordered (<see cref="PackSet"/>), their defs
/// read and bound (<see cref="DefSet"/>), and then whatever checks the caller attaches - resolving the
/// references a def holds, and the checks across defs after that. Every fault of a stage is reported, and a
/// stage runs only when every stage before it found nothing, so no fault is ever a follow-on of another
/// (design section 7). The stage that works out what each pack did and what each def inherits and the stage
/// that looks up the references are the two lanes of one stage: they run together, so one run lists every
/// kind of fault of that stage, and the reference lane says nothing about a def the other refused. The one
/// fault a later stage still runs after is a name one pack mentioned twice, where the repeat was never
/// applied: a check is told only that every def it is handed is whole and resolved and that every ID answers
/// one of them, and that stays true (work/engine-audio/questions.md, A4).
/// </summary>
public sealed class ContentLoad
{
    private ContentLoad(
        ImmutableArray<BoundDef> defs,
        CompiledRules rules,
        DefDatabase? database,
        int referencesResolved,
        ImmutableArray<ContentError> errors,
        bool defsChecked)
    {
        Defs = defs;
        Rules = rules;
        Database = database;
        ReferencesResolved = referencesResolved;
        Errors = errors;
        DefsChecked = defsChecked;
    }

    /// <summary>
    /// Every def of the pack set, bound, in load order. Empty when a stage found a fault: nothing loads from
    /// content a stage refused.
    /// </summary>
    public ImmutableArray<BoundDef> Defs { get; }

    /// <summary>
    /// Every rule those defs carry, compiled. Empty when a stage found a fault, as <see cref="Defs"/> is.
    /// </summary>
    public CompiledRules Rules { get; }

    /// <summary>
    /// The defs of every pack of this load under their slots, immutable and shared by every holder, or null
    /// when a stage found a fault: nothing loads from content a stage refused, so there is no database at
    /// all rather than an empty one.
    /// </summary>
    public DefDatabase? Database { get; }

    /// <summary>
    /// How many references of those defs were looked up and found: every reference of every def, wherever in
    /// the def it is written. None when a stage found a fault, as <see cref="Defs"/> is empty: nothing loads
    /// from content a stage refused.
    /// </summary>
    public int ReferencesResolved { get; }

    /// <summary>The faults of the first stage that found any, in that stage's own fixed order.</summary>
    public ImmutableArray<ContentError> Errors { get; }

    /// <summary>
    /// Whether the defs were read and bound at all, which needs a pack set that could be read and ordered:
    /// without one the check is not run rather than silently passed.
    /// </summary>
    public bool DefsChecked { get; }

    /// <summary>Whether every stage that ran found nothing.</summary>
    public bool Ok => Errors.IsEmpty;

    /// <summary>
    /// Loads <paramref name="packs"/>, which has already been read and ordered.
    /// </summary>
    /// <param name="packs">The packs of this load, read and ordered.</param>
    /// <param name="defTypes">The def types this load knows, as the engine, a sample pack and a mod registered them.</param>
    /// <param name="values">
    /// The values the rules of this content may name, as the modules of the game registered them. An empty
    /// catalogue loads content that carries no modifier and no effect, and no rule that reads a registered
    /// value: a tool that only validates def files hands one in.
    /// </param>
    /// <param name="later">
    /// The stages after binding, in the order they run. Each runs only when every stage before it found
    /// nothing.
    /// </param>
    public static ContentLoad Of(
        PackSet packs,
        DefTypeRegistry defTypes,
        RuleValueCatalogue values,
        params ReadOnlySpan<ContentCheck> later) =>
        Watched(packs, defTypes, values, watch: null, later);

    /// <summary>
    /// The same load watched stage by stage, which is what the loader's memory profile reads: each stage
    /// tells <paramref name="watch"/> as it finishes, and only a stage that found nothing does.
    /// </summary>
    /// <param name="packs">The packs of this load, read and ordered.</param>
    /// <param name="defTypes">The def types this load knows, as the engine, a sample pack and a mod registered them.</param>
    /// <param name="values">The values the rules of this content may name.</param>
    /// <param name="watch">
    /// Told as each stage from binding on finishes, or <see langword="null"/> to watch none of them. The two
    /// stages before binding belong to <see cref="PackSet.Open"/>, through its watched implementation.
    /// </param>
    /// <param name="later">
    /// The stages after binding, in the order they run. Each runs only when every stage before it found
    /// nothing.
    /// </param>
    internal static ContentLoad Watched(
        PackSet packs,
        DefTypeRegistry defTypes,
        RuleValueCatalogue values,
        ContentStageWatch? watch,
        params ReadOnlySpan<ContentCheck> later)
    {
        ArgumentNullException.ThrowIfNull(packs);
        ArgumentNullException.ThrowIfNull(defTypes);
        ArgumentNullException.ThrowIfNull(values);

        if (!packs.Ok)
        {
            return new ContentLoad([], CompiledRules.None(values), null, 0, packs.Errors, defsChecked: false);
        }

        var defs = DefSet.Of(packs.Lookup, defTypes, watch);

        // Reading and binding still gate the whole of the stage that follows: a def whose own fields could
        // not be read is in no state to be inherited from or referred to. Past that gate the stage's other
        // lane runs over the defs that did resolve, so one run lists every kind of fault it has.
        if (!defs.Ok && !defs.Resolved)
        {
            return Refused(defs.Errors, values);
        }

        return Complete(defs, defTypes, values, watch, later);
    }

    private static ContentLoad Complete(
        DefSet defs,
        DefTypeRegistry defTypes,
        RuleValueCatalogue values,
        ContentStageWatch? watch,
        ReadOnlySpan<ContentCheck> later)
    {
        var faults = ImmutableArray.CreateBuilder<ContentError>();
        var rules = Compiled(defs, defTypes, values, faults);
        if (faults.Count > 0)
        {
            // In the order the rules were met: the defs in load order, and one def's own faults by their
            // line, as the binding stage reports a def's fields.
            return Refused(faults.DrainToImmutable(), values);
        }

        if (defs.Ok)
        {
            // Only when the resolving lane found nothing either: the reference lane still runs over the defs
            // that did resolve, but the load is already refused, so no boundary after this one is a clean one.
            watch?.Invoke(ContentStage.Rules);
        }

        // What the resolving lane found joins what the reference lane is about to: one stage, two halves.
        faults.AddRange(defs.Errors);

        // The database is built before the references are checked and handed to that stage: its pack:name
        // index is the one index of the load, so a reference is looked up in what the worlds will read
        // rather than in a second index built beside it.
        var database = DefDatabase.Of(defs.Defs, defs.Slots, defTypes);
        var resolved = DefReferences.Of(defs.Defs, database, defs.Removed, defs.Unresolved, faults);
        if (!ContentError.NothingButANameTwice(faults))
        {
            // Both lanes reported into the one builder, so the two together are put into the order every
            // stage reports in: pack by pack in load order, file by file, and down each file.
            return Refused(defs.InReadOrder(faults), values);
        }

        return Checked(new TheDefsBound(defs.Defs, rules, database, resolved), values, watch, later, faults);
    }

    /// <summary>
    /// The checks the caller attached, run across the defs, and the load they leave behind. They run over a
    /// set every def of which is whole and resolved and every ID of which answers one of them, which is all a
    /// check is told it may assume: a name a pack mentioned twice leaves that true, so the checks still run
    /// and one validate run reports every kind of fault a pack has, while any other fault leaves an ID
    /// answering nothing and has already stopped the load (work/engine-audio/questions.md, A4). Each check
    /// runs only when every stage before it, that one's own included, found nothing beyond what the stages
    /// before them left in <paramref name="faults"/>.
    /// </summary>
    private static ContentLoad Checked(
        TheDefsBound bound,
        RuleValueCatalogue values,
        ContentStageWatch? watch,
        ReadOnlySpan<ContentCheck> later,
        ImmutableArray<ContentError>.Builder faults)
    {
        var told = faults.Count;
        if (told == 0)
        {
            watch?.Invoke(ContentStage.References);
        }

        foreach (var check in later)
        {
            check(bound.Defs, faults);
            if (faults.Count > told)
            {
                break;
            }
        }

        if (faults.Count == 0)
        {
            watch?.Invoke(ContentStage.Checks);
        }

        // The defs are content a world can be built from only when every stage found nothing.
        return faults.Count == 0
            ? new ContentLoad(bound.Defs, bound.Rules, bound.Database, bound.ReferencesResolved, [], defsChecked: true)
            : Refused(faults.DrainToImmutable(), values);
    }

    /// <summary>What the stages up to the references leave for the checks after them to run over.</summary>
    private readonly record struct TheDefsBound(
        ImmutableArray<BoundDef> Defs, CompiledRules Rules, DefDatabase Database, int ReferencesResolved);

    // Nothing loads from content a stage refused: no def, no rule and no database at all rather than an
    // empty one.
    private static ContentLoad Refused(ImmutableArray<ContentError> errors, RuleValueCatalogue values) =>
        new([], CompiledRules.None(values), null, 0, errors, defsChecked: true);

    // The rules are compiled only over a def set that resolved whole: the rules of a def that inherits from
    // a def the load has not got are not the rules the modder wrote, so they wait for the run where the
    // other lane of that stage has nothing to say.
    private static CompiledRules Compiled(
        DefSet defs,
        DefTypeRegistry defTypes,
        RuleValueCatalogue values,
        ImmutableArray<ContentError>.Builder faults) =>
        defs.Ok ? DefRules.Of(defs.Defs, defTypes, values, defs.ReadAt, faults) : CompiledRules.None(values);
}
