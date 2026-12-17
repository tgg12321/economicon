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
    /// refused, and a run whose modules brought no def types at all.
    /// </summary>
    private static DefPrinted? Printed(
        ContentOptions asked, ContentLoad? load, DefTypeRegistry defTypes, NamespacedId id)
    {
        if (load?.Database is not { } database || !database.TryGetSlot(id, out var slot))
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

    /// <summary>
    /// A page of the defs of the def types the engine itself brings. Each is printed in full, because these
    /// are the numbers a world built from the set runs on and a pack set holds a handful of them, not a
    /// store's worth; the page keeps the output bounded all the same (.claude/rules/visibility.md).
    /// </summary>
    private static DefListing EngineDefsOf(
        ContentOptions asked, ContentLoad? load, DefTypeRegistry defTypes)
    {
        var ids = TheEnginesOwnDefIds(load);
        var shown = ImmutableArray.CreateBuilder<DefPrinted>();
        for (var at = asked.Skipped; at < ids.Length && shown.Count < asked.Limit; at++)
        {
            // Printed finds the def the slot holds for itself, so a def of one of these types is read here
            // exactly as econ content def reads it, patches of every later pack and all.
            if (Printed(asked, load, defTypes, ids[at]) is { } def)
            {
                shown.Add(def);
            }
        }

        return new DefListing(ids.Length, asked.Skipped, asked.Limit, shown.DrainToImmutable());
    }

    /// <summary>
    /// The ID of every def whose type the engine itself brings, once each and in the order the packs declare
    /// them. A def declared or patched again by a later pack is in the load twice and listed where it was
    /// first declared, which keeps the order of the list the order of the base pack's own files.
    /// </summary>
    private static ImmutableArray<NamespacedId> TheEnginesOwnDefIds(ContentLoad? load)
    {
        var ids = ImmutableArray.CreateBuilder<NamespacedId>();
        if (load is null)
        {
            return ids.DrainToImmutable();
        }

        foreach (var def in load.Defs)
        {
            if (string.Equals(def.TypeId.Pack, PackManifest.ReservedId, StringComparison.Ordinal)
                && !ids.Contains(def.Id))
            {
                ids.Add(def.Id);
            }
        }

        return ids.DrainToImmutable();
    }

    /// <summary>
    /// The engine's own defs as text: each in full under a count, so the line a reader looks for - what this
    /// set makes a world's chunk size, or where a tunable starts - is beside the pack it came from.
    /// </summary>
    private static void WriteEngineDefs(DefListing defs, bool defsChecked, TextWriter output)
    {
        if (!defsChecked)
        {
            output.WriteLine("engine defs: not read, no def types reached this run");
            return;
        }

        output.WriteLine(Counted.Line(defs.Total, "engine def", defs.Skipped, defs.Shown.Length));
        foreach (var def in defs.Shown)
        {
            WriteDef(def, output);
        }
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
