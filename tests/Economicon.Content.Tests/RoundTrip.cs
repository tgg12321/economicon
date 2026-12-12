// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using static System.FormattableString;

namespace Economicon.Content.Tests;

/// <summary>
/// What a round trip is judged by: the content a load holds against the content the written files load back
/// as, def by def and field by field. The answer is the first difference in words, so a break names the def
/// and the field path in the test output alone, without anybody opening the two folders.
/// </summary>
internal static class RoundTrip
{
    /// <summary>
    /// Why <paramref name="written"/> is not the content <paramref name="content"/> held: the def count, the
    /// def at a slot, or a def's field, whichever differs first in slot order. Null when they match.
    /// </summary>
    public static string? ReasonTheWrittenContentDiffers(
        ContentLoad content, ContentLoad written, DefTypeRegistry defTypes)
    {
        var held = BySlot(content);
        var again = BySlot(written);
        if (held.Length != again.Length)
        {
            return Invariant($"the content holds {held.Length} defs and the written files {again.Length}.");
        }

        for (var slot = 0; slot < held.Length; slot++)
        {
            var reason = ReasonTheSlotDiffers(slot, held[slot], again[slot], defTypes);
            if (reason is not null)
            {
                return reason;
            }
        }

        return null;
    }

    // A load lists one def per slot - the one that survived every patch and replacement - so this fills
    // every slot. Comparing by slot and not by def ID is what catches a def written at another slot: the
    // fingerprint is taken over the slots, so two loads holding the same defs in another order differ.
    private static BoundDef[] BySlot(ContentLoad load)
    {
        var database = load.Database ?? throw new InvalidOperationException(
            "A load that holds no database holds no defs to compare; its faults are the answer.");
        var bySlot = new BoundDef[database.Count];
        foreach (var def in load.Defs)
        {
            if (database.TryGetSlot(def.Id, out var slot))
            {
                bySlot[slot] = def;
            }
        }

        return bySlot;
    }

    private static string? ReasonTheSlotDiffers(
        int slot, BoundDef held, BoundDef again, DefTypeRegistry defTypes) =>
        held.Id == again.Id
            ? ReasonTheDefsDiffer(held, again, defTypes)
            : Invariant($"slot {slot} holds '{held.Id}' in the content and '{again.Id}' in the written files.");

    // The fields are read through the printer, which does not go through the canonical writer, so a value
    // the writer wrote in a form the loader reads back as something else shows up here.
    private static string? ReasonTheDefsDiffer(BoundDef content, BoundDef written, DefTypeRegistry defTypes)
    {
        var fields = new SortedDictionary<string, PrintedDefField>(StringComparer.Ordinal);
        foreach (var field in DefPrinter.FieldsOf(written, defTypes))
        {
            fields.Add(field.Path, field);
        }

        foreach (var field in DefPrinter.FieldsOf(content, defTypes))
        {
            var reason = ReasonTheFieldDiffers(content.Id, field, fields);
            if (reason is not null)
            {
                return reason;
            }

            fields.Remove(field.Path);
        }

        return fields.Count == 0 ? null : OnlyTheWrittenFilesHold(content.Id, fields.Keys.First());
    }

    private static string? ReasonTheFieldDiffers(
        NamespacedId id, PrintedDefField field, SortedDictionary<string, PrintedDefField> written)
    {
        if (!written.TryGetValue(field.Path, out var same))
        {
            return Invariant($"def '{id}' holds field '{field.Path}' and the written files do not.");
        }

        if (string.Equals(same.Kind, field.Kind, StringComparison.Ordinal)
            && string.Equals(same.Value, field.Value, StringComparison.Ordinal))
        {
            return null;
        }

        var was = $"{field.Kind} '{field.Value}'";
        var now = $"{same.Kind} '{same.Value}'";
        return Invariant($"def '{id}' field '{field.Path}' is {was} in the content and {now} in the written files.");
    }

    private static string OnlyTheWrittenFilesHold(NamespacedId id, string path) =>
        Invariant($"the written files hold field '{path}' of def '{id}' and the content does not.");
}
