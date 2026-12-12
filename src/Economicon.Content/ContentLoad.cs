// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Content;

/// <summary>
/// One load of a game's content, run in stages: the packs read and ordered (<see cref="PackSet"/>), their defs
/// read and bound (<see cref="DefSet"/>), and then whatever checks the caller attaches - resolving the
/// references a def holds, and the checks across defs after that. Every fault of a stage is reported, and a
/// stage runs only when every stage before it found nothing, so no fault is ever a follow-on of another
/// (design section 7).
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
        params ReadOnlySpan<ContentCheck> later)
    {
        ArgumentNullException.ThrowIfNull(packs);
        ArgumentNullException.ThrowIfNull(defTypes);
        ArgumentNullException.ThrowIfNull(values);

        if (!packs.Ok)
        {
            return new ContentLoad([], CompiledRules.None(), null, 0, packs.Errors, defsChecked: false);
        }

        var defs = DefSet.Of(packs.Lookup, defTypes);
        if (!defs.Ok)
        {
            return new ContentLoad([], CompiledRules.None(), null, 0, defs.Errors, defsChecked: true);
        }

        var faults = ImmutableArray.CreateBuilder<ContentError>();
        var rules = DefRules.Of(defs.Defs, defTypes, values, faults);
        if (faults.Count > 0)
        {
            // In the order the rules were met: the defs in load order, and one def's own faults by their
            // line, as the binding stage reports a def's fields.
            return new ContentLoad([], CompiledRules.None(), null, 0, faults.DrainToImmutable(), defsChecked: true);
        }

        // The database is built before the references are checked and handed to that stage: its pack:name
        // index is the one index of the load, so a reference is looked up in what the worlds will read
        // rather than in a second index built beside it.
        var database = DefDatabase.Of(defs.Defs, defs.Slots);
        var resolved = DefReferences.Of(defs.Defs, database, defs.Removed, faults);
        if (faults.Count > 0)
        {
            return new ContentLoad([], CompiledRules.None(), null, 0, faults.DrainToImmutable(), defsChecked: true);
        }

        foreach (var check in later)
        {
            check(defs.Defs, faults);
            if (faults.Count > 0)
            {
                return new ContentLoad([], CompiledRules.None(), null, 0, faults.DrainToImmutable(), defsChecked: true);
            }
        }

        // Every stage found nothing, so the defs are content a world can be built from.
        return new ContentLoad(defs.Defs, rules, database, resolved, [], defsChecked: true);
    }
}
