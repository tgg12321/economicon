// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// The publishing half of the text library: turning what a read found into the one value every thread reads
/// the wordings out of, and the two ways that value is put in use - with the read, as a loading stage does,
/// or in a frame of its own, which is how a reload's wording arrives beside the look it was saved with.
/// </summary>
public sealed partial class TextLibrary
{
    /// <summary>
    /// Reads the same defs <see cref="Load"/> does and checks them the same way, but publishes nothing: the
    /// set it read waits for <see cref="PutWhatWasPreparedInUse"/>. This is how a reload of a running game's
    /// wording is read off the frame thread and still arrives on screen in one frame, together with the look
    /// it was saved beside (<see cref="PresentationReload"/>). A read that reported anything prepares nothing,
    /// so the texts already in use stay in use and stay the ones a later swap puts in use.
    /// </summary>
    /// <param name="defs">Every def of the pack set, bound, in load order.</param>
    /// <param name="faults">Where the read reports what it finds.</param>
    public void Prepare(ImmutableArray<BoundDef> defs, ICollection<ContentError> faults)
    {
        if (Read(defs, faults) is { } read)
        {
            Volatile.Write(ref _prepared, read);
        }
    }

    /// <summary>
    /// Puts what <see cref="Prepare"/> read in use with one write, and answers whether there was one to put
    /// in use. A frame thread calls this between two frames, so a frame reads the whole old set or the whole
    /// new one.
    /// </summary>
    public bool PutWhatWasPreparedInUse()
    {
        if (Interlocked.Exchange(ref _prepared, null) is not { } prepared)
        {
            return false;
        }

        PutInUse(prepared);
        return true;
    }

    // The whole set as one value, with no language chosen yet: which language is in use is settled where the
    // set is put in use, because a host may choose one between a read and the frame that takes it.
    private Loaded Built(List<PackLanguage> languages, List<ReadText> texts, string? fallback)
    {
        // One entry per code, the later declaration in load order winning, so a pack that declares a language
        // another pack already has replaces its def rather than adding a second column nothing words.
        var byCode = new Dictionary<string, PackLanguage>(StringComparer.Ordinal);
        foreach (var language in languages)
        {
            byCode[language.Code] = language;
        }

        var declared = byCode.Values.OrderBy(static each => each.Code, StringComparer.Ordinal).ToImmutableArray();
        var numbers = new Dictionary<NamespacedId, int>();
        var ids = ImmutableArray.CreateBuilder<string>();
        foreach (var id in texts.Select(static read => read.Text.Text).Distinct().Order())
        {
            numbers.Add(id, ids.Count);
            ids.Add(id.ToString());
        }

        var byLanguage = new ImmutableArray<TextPart>[ids.Count * declared.Length];
        foreach (var read in texts)
        {
            var language = NumberOfLanguage(declared, read.Text.Language);
            byLanguage[(numbers[read.Text.Text] * declared.Length) + language] = read.Parts;
        }

        return new Loaded(
            declared,
            [.. texts.Select(static read => read.Text)],
            numbers,
            ids.ToImmutable(),
            byLanguage,
            NumberTextsOf(declared),
            new bool[ids.Count],
            fallback is null ? NoLanguage : NumberOfLanguage(declared, fallback),
            NoLanguage);
    }

    private void PutInUse(Loaded read)
    {
        lock (_changing)
        {
            // The language a host chose before this load stays chosen when the new set has it, and gives way
            // to the default when it has not: a load never leaves the library reading a language it lacks.
            var chosen = _chosen is null ? NoLanguage : NumberOfLanguage(read.Languages, _chosen);
            Volatile.Write(
                ref _loaded,
                read with { Chosen = chosen == NoLanguage ? read.Default : chosen });
        }
    }
}
