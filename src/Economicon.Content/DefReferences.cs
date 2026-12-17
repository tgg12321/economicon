// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// The stage that reports what no def answers: every <c>pack:name</c> a def wrote in a reference field looked
/// up among the defs the load really has. It runs once over the whole load, so a reference reaches a def of
/// any pack whichever of the two loads first (work/m3-defs-database/questions.md, A7), and beside the lane
/// that resolves what the packs did: the two are the halves of one stage, so a load reports every kind of
/// stage-(c) fault in one run (design section 7). No fault here is a follow-on of another, which is per def:
/// a def that did not resolve is reported once, by the lane that refused it, and never again here.
/// </summary>
/// <remarks>
/// The names come from the check that read each def file, which saw every reference with the field path it
/// was written at, so this stage walks no records and knows nothing about where in a def type a reference may
/// sit. The record itself holds the dense ID the load resolved the name to, or no content at all where the
/// load has no def of that name - which is exactly what this stage reports, and a load that reports anything
/// publishes neither defs nor database (<see cref="ContentLoad"/>).
/// </remarks>
internal static class DefReferences
{
    /// <summary>
    /// Checks every reference of every def, in the order the defs were read, and reports every one that
    /// names no def of the load.
    /// </summary>
    /// <param name="defs">Every def the load bound, in load order.</param>
    /// <param name="database">
    /// The defs under their slots, whose <c>pack:name</c> index is what a reference is looked up in: one
    /// index for the whole load, built once and read by the worlds afterwards.
    /// </param>
    /// <param name="removed">
    /// Where the pack that removed each def that is gone removed it, so a reference to a def a mod took away
    /// is told what that remove did rather than only that the name answers nothing (<see cref="DefSet"/>).
    /// </param>
    /// <param name="unresolved">
    /// The IDs of the defs that were declared and did not resolve. The load holds no def of these, so a
    /// reference to one is left alone: the name answers nothing only because of the fault the other lane
    /// already reported against that def (<see cref="DefSet.Unresolved"/>).
    /// </param>
    /// <param name="faults">Where the stage reports what it finds.</param>
    /// <returns>How many references the stage looked up and found.</returns>
    public static int Of(
        ImmutableArray<BoundDef> defs,
        DefDatabase database,
        IReadOnlyDictionary<NamespacedId, ContentLocation> removed,
        IReadOnlySet<NamespacedId> unresolved,
        ICollection<ContentError> faults)
    {
        var resolved = 0;

        // What is wrong with the references of one def, before they go to the whole load's faults, so a def's
        // own are reported by the line each is written on, as its bound fields and its rules are.
        var found = new List<ContentError>();
        foreach (var def in defs)
        {
            found.Clear();
            foreach (var (path, target) in def.References)
            {
                if (database.TryGetSlot(target, out _))
                {
                    resolved++;
                    continue;
                }

                if (unresolved.Contains(target))
                {
                    continue;
                }

                found.Add(NamesNothing(def, path, target, removed));
            }

            Report(found, faults);
        }

        return resolved;
    }

    // A def a pack took away is a different story from one nobody ever wrote: a modder whose remove broke
    // another def's reference is told which pack his remove was in and where, as he is when it broke a
    // parent (goal.md, "Broken references").
    private static ContentError NamesNothing(
        BoundDef def,
        string field,
        NamespacedId target,
        IReadOnlyDictionary<NamespacedId, ContentLocation> removed)
    {
        var took = removed.TryGetValue(target, out var gone) ? gone : (ContentLocation?)null;
        var told = new ContentError(
            ContentErrorKind.MissingReference,
            ContentStage.References,
            def.WhereOf(field) ?? def.Where,
            took is { } where
                ? $"'{def.Id}' refers to '{target}' in its field '{field}', and the pack '{where.Pack}' removed it."
                : $"'{def.Id}' refers to '{target}' in its field '{field}', and no pack of this load declares a def of that name.")
        {
            Ids = [def.TypeId.ToString(), def.Id.ToString(), field, target.ToString()],
        };
        return told with { Also = took };
    }

    /// <summary>
    /// What was wrong with one def's references, by the line and then the column each is written on, so a def
    /// with two broken references always reports them the same way round whatever order its fields were
    /// written in. The defs themselves stay in load order.
    /// </summary>
    private static void Report(List<ContentError> found, ICollection<ContentError> faults)
    {
        found.Sort(static (left, right) =>
        {
            var line = left.Where.Line.CompareTo(right.Where.Line);
            return line != 0 ? line : left.Where.Column.CompareTo(right.Where.Column);
        });

        foreach (var fault in found)
        {
            faults.Add(fault);
        }
    }
}
