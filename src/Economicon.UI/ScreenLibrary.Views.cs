// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// The view-model half of the screen library's loading stage: what the packs of a load say their screens read
/// (<see cref="ViewDef"/>), turned into the same lookup a game's own registration gives, and the faults a
/// declaration of a value the engine has no reader for leaves behind. Nothing here runs on a frame.
/// </summary>
public sealed partial class ScreenLibrary
{
    private const string ShowsField = "shows";

    private const string HoldsField = "holds";

    private const string ColumnsField = "columns";

    private const string CountField = "count";

    // The kinds of value a declaration may say one holds, in a message about one that named none of them.
    private const string TheKindsAValueHolds = "text, whole, fixedPoint, truth or rows";

    // The view models the packs declared, for a message about one a screen named that is not among them.
    // Sorted, because a dictionary is not read in a fixed order and a message is output (determinism rule).
    private static string TheDeclaredIds(Dictionary<NamespacedId, ViewModelType> declaredViews) =>
        declaredViews.Count == 0
            ? "none"
            : string.Join(
                ", ",
                declaredViews.Keys.Select(id => id.ToString()).Order(StringComparer.Ordinal));

    // A pack says in data what its screens read, so the screens of a pack can be checked with no game behind
    // them. Read before the screens themselves, because a view def may be written after the screen that names
    // it and a screen is resolved as it is read. Every value of every declaration is read, so one with two
    // mistakes in it reports both; a declaration that reported anything brings no view model, and the screens
    // naming it are reported as naming one nothing has - what an empty declaration would say, said once.
    private static Dictionary<NamespacedId, ViewModelType> TheViewsDeclared(
        ImmutableArray<BoundDef> defs, List<ContentError> faults)
    {
        var declared = new Dictionary<NamespacedId, ViewModelType>();
        foreach (var def in defs.IsDefault ? ImmutableArray<BoundDef>.Empty : defs)
        {
            if (def.Value is not ViewDef written)
            {
                continue;
            }

            var reported = faults.Count;
            var shows = written.Shows ?? [];
            var names = ImmutableArray.CreateBuilder<string>(shows.Count);
            var kinds = ImmutableArray.CreateBuilder<BoundKind>(shows.Count);
            var columns = ImmutableArray.CreateBuilder<int>(shows.Count);
            for (var at = 0; at < shows.Count; at++)
            {
                var shown = shows[at];
                names.Add(shown.Name);
                kinds.Add(TheBoundKind(def, at, shown.Holds, faults) ?? default);
                columns.Add(TheColumns(def, at, shown.Columns, faults));
            }

            if (faults.Count == reported)
            {
                // Two defs of one ID are the def loader's own fault to report, and the first of them is the
                // one every other index of this stage keeps (T14).
                declared.TryAdd(
                    def.Id,
                    ViewModelType.Declared(
                        def.Id,
                        names.DrainToImmutable(),
                        kinds.DrainToImmutable(),
                        columns.DrainToImmutable(),
                        [.. written.Gives ?? []]));
            }
        }

        return declared;
    }

    // The kind of value a declaration wrote, which is one of the kinds a widget has a reader for: anything
    // else would leave a binding resolved to a value nothing can show.
    private static BoundKind? TheBoundKind(BoundDef def, int at, string written, List<ContentError> faults)
    {
        var kind = written switch
        {
            "text" => BoundKind.Text,
            "whole" => BoundKind.Whole,
            "fixedPoint" => BoundKind.FixedPoint,
            "truth" => BoundKind.Truth,
            "rows" => BoundKind.Rows,
            _ => (BoundKind?)null,
        };

        if (kind is not null)
        {
            return kind;
        }

        faults.Add(Fault(
            def.WhereOf($"{ShowsField}[{at}].{HoldsField}") ?? def.Where,
            def.Id,
            ContentErrorKind.WrongFieldType,
            $"'{written}' is no '{HoldsField}': a view model's value holds {TheKindsAValueHolds}."));
        return null;
    }

    // A row of more columns than a list may hold is a row no table of any file could ever show. A value that
    // wrote none holds rows of none, which is every kind but rows and a row of rows no table reads.
    private static int TheColumns(BoundDef def, int at, ColumnCountDef? written, List<ContentError> faults)
    {
        if (written is not { Count: var columns })
        {
            return 0;
        }

        if (columns is >= 0 and <= DefSet.MaxListLength)
        {
            return (int)columns;
        }

        faults.Add(Fault(
            def.WhereOf($"{ShowsField}[{at}].{ColumnsField}.{CountField}") ?? def.Where,
            def.Id,
            ContentErrorKind.FieldOutOfRange,
            FormattableString.Invariant(
                $"{columns} is no number of columns. A value holds rows of 0 to {DefSet.MaxListLength}.")));
        return 0;
    }
}
