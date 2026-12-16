// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.Cli;

// The half of econ content that prints one def by pack:name, which is how an agent or a modder sees what a
// pack set really loaded: the def's slot and every field's value beside the pack, file and line it came from
// (.claude/rules/visibility.md). Apart from ContentCommand.cs, which runs the command and prints the pack
// set, so neither file outgrows the length the guard scan allows.
internal static partial class ContentCommand
{
    /// <summary>
    /// The def called <paramref name="id"/> as this run loaded it, or null when no def of that name is
    /// loaded - which includes a load that found a fault, because nothing loads from content a stage
    /// refused, and a run that was handed no def types at all.
    /// </summary>
    private static DefPrinted? Printed(
        ContentOptions asked, ContentLoad? load, DefTypeRegistry? defTypes, NamespacedId id)
    {
        if (load?.Database is not { } database || defTypes is null || !database.TryGetSlot(id, out var slot))
        {
            return null;
        }

        // The last def of that ID in load order, which is the one that took the slot: a def declared again
        // by a later pack replaces the earlier one (work/m3-defs-database/questions.md, A8).
        var def = load.Defs.Last(bound => bound.Id.Equals(id));
        return new DefPrinted(
            def.TypeId.ToString(),
            def.Id.ToString(),
            slot,
            def.Where.Pack,
            def.Where.Path,
            def.Where.Line,
            Listed(DefPrinter.FieldsOf(def, defTypes), asked));
    }

    private static FieldListing Listed(ImmutableArray<PrintedDefField> fields, ContentOptions asked)
    {
        var shown = ImmutableArray.CreateBuilder<FieldListed>();
        for (var at = asked.Skipped; at < fields.Length && shown.Count < asked.Limit; at++)
        {
            var field = fields[at];
            shown.Add(new FieldListed(
                field.Path,
                field.Kind,
                field.Value,
                field.Where.Pack,
                field.Where.Path,
                field.Where.Line,
                field.Reference.HasContent ? field.Reference.DenseId : null));
        }

        return new FieldListing(fields.Length, asked.Skipped, asked.Limit, shown.DrainToImmutable());
    }

    private static void WriteDef(DefPrinted def, TextWriter output)
    {
        output.WriteLine(FormattableString.Invariant(
            $"{def.Id} {def.Type} slot {def.Slot} at {def.Pack} {def.File}:{def.Line}"));
        output.WriteLine(Counted.Line(def.Fields.Total, "field", def.Fields.Skipped, def.Fields.Shown.Length));
        foreach (var field in def.Fields.Shown)
        {
            // A list and a nested record hold their parts and no value of their own, so the line says what
            // the field is and where it was written and leaves no gap where a value would be.
            var value = field.Value.Length == 0 ? string.Empty : $" {field.Value}";

            // A reference says which def it names and the dense ID that def has, because the dense ID is
            // what a world's state holds and what every other view of the load is keyed by.
            var denseId = field.DenseId is { } at ? FormattableString.Invariant($" slot {at}") : string.Empty;
            output.WriteLine(FormattableString.Invariant(
                $"  {field.Path} {field.Kind}{value}{denseId} at {field.Pack} {field.File}:{field.Line}"));
        }
    }

    /// <summary>
    /// Nothing of that name is loaded: the pack set may be sound and the name still name no def of it, so it
    /// is neither a fault of a pack nor a mistake in the command line and has a code of its own.
    /// </summary>
    private static int NoDefOfThatName(TextWriter error, NamespacedId id, bool defsChecked)
    {
        error.WriteLine(defsChecked
            ? $"No def '{id}' is loaded: no pack of this set declares one."
            : $"No def '{id}' is loaded: the defs of this set were not checked, so no def of it is known.");
        return ExitCode.NothingOfThatName;
    }
}
