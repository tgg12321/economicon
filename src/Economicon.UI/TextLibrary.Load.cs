// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// The loading half of the text library: reading a load's language and wording defs, parsing every wording
/// into the parts filling copies, and the faults a def that names nothing the engine has leaves behind.
/// Nothing here runs on a frame.
/// </summary>
public sealed partial class TextLibrary
{
    /// <summary>The most characters a language code may hold: past every code anyone writes.</summary>
    internal const int LongestLanguageCode = 16;

    // The fields a fault is about, as a def file writes them: the loader keeps a field's place under the
    // name the file used, so an error points at the value and not only at the def.
    private const string TextField = "text";

    private const string LanguageField = "language";

    private const string ValueField = "value";

    private const string CodeField = "code";

    /// <summary>
    /// Reads the language and wording defs of a load into this library, as a loading stage: a wording naming
    /// a language no pack declares, a text worded twice in one language, a placeholder that is never closed,
    /// and a wording using a placeholder the language it falls back to has not are each reported with the
    /// pack, file and line of that value. A load that reported anything publishes nothing, so the texts and
    /// the language already in use stay in use.
    /// </summary>
    /// <param name="defs">Every def of the pack set, bound, in load order.</param>
    /// <param name="faults">Where the stage reports what it finds.</param>
    public void Load(ImmutableArray<BoundDef> defs, ICollection<ContentError> faults)
    {
        if (Read(defs, faults) is { } read)
        {
            PutInUse(read);
        }
    }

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

    private Loaded? Read(ImmutableArray<BoundDef> defs, ICollection<ContentError> faults)
    {
        ArgumentNullException.ThrowIfNull(faults);

        var reported = faults.Count;
        var languages = new List<PackLanguage>();
        var texts = new List<ReadText>();
        foreach (var def in defs.IsDefault ? ImmutableArray<BoundDef>.Empty : defs)
        {
            switch (def.Value)
            {
                case LanguageDef written when TheLanguage(def, written, faults) is { } language:
                    languages.Add(language);
                    break;

                case TextDef written when TheText(def, written, faults) is { } text:
                    texts.Add(text);
                    break;

                default:
                    break;
            }
        }

        var fallback = DefaultLanguageOf(languages);
        ReportLanguagesThatAreNotThere(languages, texts, faults);
        ReportATextWordedTwiceInOneLanguage(texts, faults);
        ReportAPlaceholderTheFallbackLacks(texts, fallback, faults);
        return faults.Count > reported ? null : Built(languages, texts, fallback);
    }

    private static PackLanguage? TheLanguage(BoundDef def, LanguageDef written, ICollection<ContentError> faults)
    {
        if (TheCode(def, CodeField, written.Code, faults) is not { } code)
        {
            return null;
        }

        return new PackLanguage
        {
            Id = def.Id,
            Where = def.Where,
            Code = code,
            IsDefault = written.IsDefault,
        };
    }

    private static ReadText? TheText(BoundDef def, TextDef written, ICollection<ContentError> faults)
    {
        var reported = faults.Count;
        var text = TheId(def, TextField, written.Text, faults);
        var language = TheCode(def, LanguageField, written.Language, faults);
        var parts = TheParts(def, written.Value, faults);
        if (faults.Count > reported)
        {
            return null;
        }

        return new ReadText(
            def,
            new PackText
            {
                Id = def.Id,
                Where = def.Where,
                Text = text,
                Language = language!,
                Value = written.Value,
            },
            parts);
    }

    // A language code is the identity of a language to every pack that words a text, so it is held to one
    // shape: lowercase letters, digits and hyphens, starting with a letter, as every language tag is written.
    private static string? TheCode(
        BoundDef def, string field, string written, ICollection<ContentError> faults)
    {
        if (ReasonItIsNoLanguageCode(written) is not { } reason)
        {
            return written;
        }

        faults.Add(Fault(
            def,
            field,
            ContentErrorKind.WrongFieldType,
            $"'{written}' is no language code: {reason}. A code is lowercase letters, digits and hyphens, "
                + "starting with a letter, such as 'en' or 'pt-br'."));
        return null;
    }

    private static string? ReasonItIsNoLanguageCode(string written)
    {
        if (written.Length == 0)
        {
            return "it is empty";
        }

        if (written.Length > LongestLanguageCode)
        {
            return FormattableString.Invariant(
                $"it is longer than the {LongestLanguageCode} characters a code may hold");
        }

        if (written[0] is < 'a' or > 'z')
        {
            return "it does not start with a letter";
        }

        foreach (var character in written)
        {
            if (character is not ((>= 'a' and <= 'z') or (>= '0' and <= '9') or '-'))
            {
                return $"'{character}' is no character a code holds";
            }
        }

        return null;
    }

    private static NamespacedId TheId(
        BoundDef def, string field, string written, ICollection<ContentError> faults)
    {
        if (NamespacedId.ReasonItIsNotAnId(written) is not { } reason)
        {
            return new NamespacedId(written);
        }

        faults.Add(Fault(
            def,
            field,
            ContentErrorKind.WrongFieldType,
            $"'{written}' is no '{field}': it is named 'pack:name', and {reason}."));
        return default;
    }

    // A wording names a language a language def of the same load declares: without one the wording would
    // never be read, and the code named is almost always a typo for one that is there.
    private static void ReportLanguagesThatAreNotThere(
        List<PackLanguage> languages, List<ReadText> texts, ICollection<ContentError> faults)
    {
        foreach (var read in texts)
        {
            if (!Declares(languages, read.Text.Language))
            {
                faults.Add(new ContentError(
                    ContentErrorKind.MissingReference,
                    ContentStage.Checks,
                    read.Def.WhereOf(LanguageField) ?? read.Def.Where,
                    $"'{read.Text.Language}' is no language any pack of this load declares.")
                {
                    Ids = [read.Text.Id.ToString(), read.Text.Language],
                });
            }
        }
    }

    // Two wordings of one text in one language leave nothing to say which a widget would show, and one of
    // them would never be read: a mod that means to reword a line patches or replaces the def that has it.
    private static void ReportATextWordedTwiceInOneLanguage(
        List<ReadText> texts, ICollection<ContentError> faults)
    {
        var seen = new Dictionary<(NamespacedId Text, string Language), PackText>();
        foreach (var read in texts)
        {
            var slot = (read.Text.Text, read.Text.Language);
            if (seen.TryGetValue(slot, out var first))
            {
                faults.Add(new ContentError(
                    ContentErrorKind.TextWordedTwiceInOneLanguage,
                    ContentStage.Checks,
                    read.Def.WhereOf(TextField) ?? read.Def.Where,
                    $"Text '{read.Text.Text}' is worded in language '{read.Text.Language}' twice, here and "
                        + $"by '{first.Id}' at {first.Where}. Patch or replace that def to reword the line.")
                {
                    Ids = [read.Text.Id.ToString(), first.Id.ToString()],
                });
                continue;
            }

            seen.Add(slot, read.Text);
        }
    }

    // A wording filling a placeholder the default language's wording has not would be handed no value for it
    // by the code that fills the text, and would show the placeholder itself on screen.
    private static void ReportAPlaceholderTheFallbackLacks(
        List<ReadText> texts, string? fallback, ICollection<ContentError> faults)
    {
        if (fallback is null)
        {
            return;
        }

        var baseTexts = new Dictionary<NamespacedId, ReadText>();
        foreach (var read in texts)
        {
            if (string.Equals(read.Text.Language, fallback, StringComparison.Ordinal))
            {
                baseTexts.TryAdd(read.Text.Text, read);
            }
        }

        foreach (var read in texts)
        {
            if (string.Equals(read.Text.Language, fallback, StringComparison.Ordinal)
                || !baseTexts.TryGetValue(read.Text.Text, out var wordedByDefault))
            {
                continue;
            }

            foreach (var part in read.Parts)
            {
                if (part.IsSlot && !Fills(wordedByDefault.Parts, part.Text))
                {
                    faults.Add(new ContentError(
                        ContentErrorKind.PlaceholderTheFallbackLacks,
                        ContentStage.Checks,
                        read.Def.WhereOf(ValueField) ?? read.Def.Where,
                        $"'{{{part.Text}}}' is no placeholder the wording of '{read.Text.Text}' in the "
                            + $"default language '{fallback}' has, so nothing would fill it. Its placeholders "
                            + $"are: {Placeholders(wordedByDefault.Parts)}.")
                    {
                        Ids = [read.Text.Id.ToString(), wordedByDefault.Text.Id.ToString()],
                    });
                }
            }
        }
    }

    private static bool Fills(ImmutableArray<TextPart> parts, string name)
    {
        foreach (var part in parts)
        {
            if (part.IsSlot && string.Equals(part.Text, name, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static string Placeholders(ImmutableArray<TextPart> parts)
    {
        var named = parts.Where(static part => part.IsSlot).Select(static part => $"{{{part.Text}}}").ToList();
        return named.Count == 0 ? "none" : string.Join(", ", named);
    }

    private static bool Declares(List<PackLanguage> languages, string code)
    {
        foreach (var language in languages)
        {
            if (string.Equals(language.Code, code, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    // The language every text falls back to: the last pack to name one in load order, as a later pack wins
    // on a style's fields too, and the first language declared when no pack names one at all.
    private static string? DefaultLanguageOf(List<PackLanguage> languages)
    {
        string? named = null;
        foreach (var language in languages)
        {
            if (language.IsDefault)
            {
                named = language.Code;
            }
        }

        return named ?? (languages.Count == 0 ? null : languages[0].Code);
    }

    private static ContentError Fault(BoundDef def, string field, ContentErrorKind kind, string message) =>
        new(kind, ContentStage.Checks, def.WhereOf(field) ?? def.Where, message)
        {
            Ids = [def.Id.ToString()],
        };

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

    // One wording as the load read it: the def it came from, for a fault that names a place, the wording
    // itself, and the parts it was parsed into.
    private sealed record ReadText(BoundDef Def, PackText Text, ImmutableArray<TextPart> Parts);
}
