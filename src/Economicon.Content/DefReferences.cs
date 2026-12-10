// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections;
using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// The stage that checks what every def refers to: each reference of each bound def looked up among the defs
/// the load really has, wherever in the def it is written - at the top level, inside a list, inside a nested
/// record. It runs once over the whole load, so a reference reaches a def of any pack whichever of the two
/// loads first (work/m3-defs-database/questions.md, A7), and only when every stage before it found nothing,
/// so no fault here is ever a follow-on of another (design section 7).
/// </summary>
internal sealed class DefReferences
{
    // A trail step that is a field and not an item of a list.
    private const int NotAnItem = -1;

    private readonly DefDatabase _defs;
    private readonly ICollection<ContentError> _faults;

    // What is wrong with the references of the def being read, before they go to the whole load's faults: a
    // def's own are reported by the line each is written on, as its bound fields and its rules are.
    private readonly List<ContentError> _found = [];

    // Where in the def the walk is: a field name, or the index of a list item. The field path is built from
    // this only when a reference turns out to name nothing, so a load whose references all resolve builds no
    // path at all.
    private readonly List<(string? Field, int Item)> _trail = [];

    // The def whose references are being read: what a fault of one of them is about.
    private BoundDef _def = null!;

    // How many references the walk has looked up and found, which is what the load reports a pass resolved
    // (ContentLoad.ReferencesResolved).
    private int _resolved;

    private DefReferences(DefDatabase defs, ICollection<ContentError> faults)
    {
        _defs = defs;
        _faults = faults;
    }

    /// <summary>
    /// Checks every reference of every def, in the order the defs were read, and reports every one that
    /// names no def of the load.
    /// </summary>
    /// <param name="defs">Every def the load bound, in load order.</param>
    /// <param name="defTypes">The def types this load knows, which say where a def type's references are.</param>
    /// <param name="database">
    /// The defs under their slots, whose <c>pack:name</c> index is what a reference is looked up in: one
    /// index for the whole load, built once and read by the worlds afterwards.
    /// </param>
    /// <param name="faults">Where the stage reports what it finds.</param>
    /// <returns>How many references the stage looked up and found.</returns>
    public static int Of(
        ImmutableArray<BoundDef> defs,
        DefTypeRegistry defTypes,
        DefDatabase database,
        ICollection<ContentError> faults)
    {
        var options = defTypes.Reading();
        var places = new Dictionary<NamespacedId, ImmutableArray<DefReferencePlace>>();
        foreach (var (typeId, record) in defTypes.DefTypes)
        {
            places.Add(typeId, DefReferencePlace.Of(options.GetTypeInfo(record), options));
        }

        var stage = new DefReferences(database, faults);
        foreach (var def in defs)
        {
            if (places.TryGetValue(def.TypeId, out var held) && !held.IsEmpty)
            {
                stage.OfOneDef(def, held);
            }
        }

        return stage._resolved;
    }

    private void OfOneDef(BoundDef def, ImmutableArray<DefReferencePlace> places)
    {
        _def = def;
        _found.Clear();
        _trail.Clear();
        Walk(places, def.Value);
        ReportFound();
    }

    private void Walk(ImmutableArray<DefReferencePlace> places, object holder)
    {
        foreach (var place in places)
        {
            var written = place.Get(holder);
            if (written is null)
            {
                // A field the def file left out, which is what an optional one reads as.
                continue;
            }

            _trail.Add((place.Name, NotAnItem));
            if (place.IsList)
            {
                var item = 0;
                foreach (var held in (IEnumerable)written)
                {
                    _trail.Add((null, item));
                    OfOneValue(place, held);
                    _trail.RemoveAt(_trail.Count - 1);
                    item++;
                }
            }
            else
            {
                OfOneValue(place, written);
            }

            _trail.RemoveAt(_trail.Count - 1);
        }
    }

    private void OfOneValue(DefReferencePlace place, object? written)
    {
        if (written is null)
        {
            return;
        }

        if (place.IsReference)
        {
            OfOneReference((NamespacedId)written);
            return;
        }

        Walk(place.Inside, written);
    }

    private void OfOneReference(NamespacedId target)
    {
        if (_defs.TryGetSlot(target, out _))
        {
            _resolved++;
            return;
        }

        var field = FieldPath();
        _found.Add(new ContentError(
            ContentErrorKind.MissingReference,
            ContentStage.References,
            _def.WhereOf(field) ?? _def.Where,
            $"The field '{field}' refers to '{target}', and no pack of this load declares a def of that name.")
        {
            Ids = [_def.TypeId.ToString(), _def.Id.ToString(), field, target.ToString()],
        });
    }

    /// <summary>
    /// What was wrong with this def's references, by the line and then the column each is written on, so a
    /// def with two broken references always reports them the same way round whatever order its def type
    /// declares its fields in. The defs themselves stay in load order.
    /// </summary>
    private void ReportFound()
    {
        _found.Sort(static (left, right) =>
        {
            var line = left.Where.Line.CompareTo(right.Where.Line);
            return line != 0 ? line : left.Where.Column.CompareTo(right.Where.Column);
        });

        foreach (var fault in _found)
        {
            _faults.Add(fault);
        }
    }

    /// <summary>
    /// The field the walk is at, as a def file writes it and as the bound def records its position: a nested
    /// field as <c>source.from</c> and a list item as <c>uses[2]</c>.
    /// </summary>
    private string FieldPath()
    {
        var path = new StringBuilder();
        foreach (var (field, item) in _trail)
        {
            if (field is null)
            {
                path.Append(CultureInfo.InvariantCulture, $"[{item}]");
                continue;
            }

            if (path.Length > 0)
            {
                path.Append('.');
            }

            path.Append(field);
        }

        return path.ToString();
    }
}
