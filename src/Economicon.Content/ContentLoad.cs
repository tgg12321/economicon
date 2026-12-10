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
    private ContentLoad(ImmutableArray<BoundDef> defs, ImmutableArray<ContentError> errors, bool defsChecked)
    {
        Defs = defs;
        Errors = errors;
        DefsChecked = defsChecked;
    }

    /// <summary>
    /// Every def of the pack set, bound, in load order. Empty when a stage found a fault: nothing loads from
    /// content a stage refused.
    /// </summary>
    public ImmutableArray<BoundDef> Defs { get; }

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
    /// <param name="later">
    /// The stages after binding, in the order they run. Each runs only when every stage before it found
    /// nothing.
    /// </param>
    public static ContentLoad Of(
        PackSet packs, DefTypeRegistry defTypes, params ReadOnlySpan<ContentCheck> later)
    {
        ArgumentNullException.ThrowIfNull(packs);
        ArgumentNullException.ThrowIfNull(defTypes);

        if (!packs.Ok)
        {
            return new ContentLoad([], packs.Errors, defsChecked: false);
        }

        var defs = DefSet.Of(packs.Lookup, defTypes);
        if (!defs.Ok)
        {
            return new ContentLoad([], defs.Errors, defsChecked: true);
        }

        var faults = ImmutableArray.CreateBuilder<ContentError>();
        foreach (var check in later)
        {
            check(defs.Defs, faults);
            if (faults.Count > 0)
            {
                return new ContentLoad([], faults.DrainToImmutable(), defsChecked: true);
            }
        }

        return new ContentLoad(defs.Defs, [], defsChecked: true);
    }
}
