// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Core;
using Economicon.Platform;
using Microsoft.Extensions.Logging;

namespace Economicon.UI;

/// <summary>
/// The texts and languages a load's packs declared. A host loads it as a stage of the content load
/// (<see cref="Load"/>), so a wording naming a language no pack declares, or writing a placeholder the
/// language it falls back to has not, is a fault of that load with its pack, file and line, and a load that
/// reported anything leaves the texts and the language already in use in use. A frame reaches a text by the
/// number <see cref="NumberOf"/> gave it, which is an array read rather than a lookup by string.
/// </summary>
public sealed partial class TextLibrary
{
    // Where no language sits: what the default and the language in use are before anything is loaded.
    private const int NoLanguage = -1;

    // How many characters a whole wording is written into: longer than any line a screen puts in a widget,
    // and the same room whether the wording goes to a widget (BoundValues.CharactersPerSaidText) or is read
    // by ID here. A wording past it is cut to fit and counted in CutTexts.
    internal const int CharactersPerWording = 512;

    private readonly JsonLinesLogger _logger;

    // One thread at a time changes the published set: a load and a host's choice of language both run off
    // the frame thread, and each publishes the whole set with one write.
    private readonly Lock _changing = new();

    // The IDs asked for that no pack of the load words, by the number they were given: a widget whose text
    // ID is a typo still has a number to read by, and what it shows is that ID.
    private readonly Dictionary<NamespacedId, int> _askedFor = [];

    private Loaded _loaded = new([], [], [], [], [], [], [], NoLanguage, NoLanguage);

    // What a read published nothing of, waiting for the frame that puts it in use (Prepare).
    private Loaded? _prepared;

    private string[] _askedForIds = [];
    private string? _chosen;
    private int _cutTexts;

    /// <summary>Takes the log a text nothing words is reported to.</summary>
    /// <param name="logger">Where a text with no wording in the language in use or the default is recorded.</param>
    /// <exception cref="ArgumentNullException"><paramref name="logger"/> is null.</exception>
    public TextLibrary(JsonLinesLogger logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        _logger = logger;
    }

    /// <summary>The def type ID a wording def is registered under: what a def file writes in its <c>type</c>.</summary>
    public static NamespacedId TextDefType => new("engine:ui-text");

    /// <summary>The def type ID a language def is registered under.</summary>
    public static NamespacedId LanguageDefType => new("engine:ui-language");

    /// <summary>
    /// The player setting the language is chosen by, declared over the languages the loaded packs brought
    /// (<see cref="UseTheLanguageSetting"/>).
    /// </summary>
    public static NamespacedId LanguageSettingId => new("economicon:language");

    /// <summary>The languages the loaded packs declared, one per code, sorted by code.</summary>
    public ImmutableArray<PackLanguage> Languages => Volatile.Read(ref _loaded).Languages;

    /// <summary>The wordings the loaded packs declared, in the order the packs declared them.</summary>
    public ImmutableArray<PackText> Texts => Volatile.Read(ref _loaded).Texts;

    /// <summary>
    /// The code of the language a text is read in: the one a host chose, or the default language while it has
    /// chosen none. Empty before anything is loaded.
    /// </summary>
    public string Language => LanguageInUse(Volatile.Read(ref _loaded));

    /// <summary>The code of the language every text falls back to. Empty before anything is loaded.</summary>
    public string DefaultLanguage
    {
        get
        {
            var loaded = Volatile.Read(ref _loaded);
            return CodeOf(loaded, loaded.Default);
        }
    }

    /// <summary>
    /// How many filled texts did not fit the buffer they were written into and were cut short. A game shows
    /// this where it shows its other counts: a number above zero is a buffer or a wording to look at.
    /// </summary>
    public int CutTexts => Volatile.Read(ref _cutTexts);

    /// <summary>
    /// Declares the language as one of the player's own settings, over the languages the loaded packs
    /// brought, and puts the one the player chose in use. A game calls this once its content has loaded,
    /// because the options are the loaded languages, which is also why the language cannot be declared
    /// before the player's file is read. A settings file opened over <paramref name="settings"/> hands the
    /// language the last run was left in to the setting as it is declared here, so that is the one in use;
    /// with no file, it is the one every text falls back to.
    /// </summary>
    /// <param name="settings">The run's player settings, which must not have the language declared already.</param>
    /// <returns>The setting, for whoever shows the player the languages there are.</returns>
    /// <exception cref="InvalidOperationException">No loaded pack declares a language to choose from.</exception>
    /// <exception cref="ArgumentException">Something has already declared the language setting.</exception>
    public ChoiceSetting UseTheLanguageSetting(PlayerSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var loaded = Volatile.Read(ref _loaded);
        if (loaded.Languages.IsDefaultOrEmpty)
        {
            throw new InvalidOperationException(
                "No loaded pack declares a language, so there is none for the player to choose. Load the "
                + "content before the language setting is declared.");
        }

        var language = settings.DeclareChoice(
            LanguageSettingId,
            [.. loaded.Languages.Select(static each => each.Code)],
            CodeOf(loaded, loaded.Default),
            SettingEffect.AtTheNextStart);
        Choose(language.Chosen);
        return language;
    }

    /// <summary>
    /// Puts the wordings of <paramref name="language"/> in use, for every text a widget asks for from now on.
    /// </summary>
    /// <param name="language">The code of a language the loaded packs declare.</param>
    /// <exception cref="ArgumentNullException"><paramref name="language"/> is null.</exception>
    /// <exception cref="ArgumentException">No loaded pack declares a language of that code.</exception>
    public void Choose(string language)
    {
        ArgumentNullException.ThrowIfNull(language);

        lock (_changing)
        {
            var loaded = _loaded;
            var number = NumberOfLanguage(loaded.Languages, language);
            if (number == NoLanguage)
            {
                throw new ArgumentException(
                    $"'{language}' is no language any loaded pack declares. The languages loaded are: "
                        + $"{string.Join(", ", loaded.Languages.Select(static each => each.Code))}.",
                    nameof(language));
            }

            _chosen = language;
            Volatile.Write(ref _loaded, loaded with { Chosen = number });
        }
    }

    /// <summary>
    /// The number the text of <paramref name="text"/> is read by, which a widget asks for once and keeps.
    /// A text no pack words in the language in use or in the default language, and one no pack words at all,
    /// each get a number of their own that shows the ID itself, and each is logged once.
    /// </summary>
    /// <param name="text">The <c>pack:name</c> of the text, as a wording def's <c>text</c> field writes it.</param>
    public int NumberOf(NamespacedId text)
    {
        var loaded = Volatile.Read(ref _loaded);
        if (!loaded.Numbers.TryGetValue(text, out var number))
        {
            return NumberOfOneNoPackWords(text);
        }

        if (WordingOf(loaded, number).IsDefault && !loaded.Logged[number])
        {
            loaded.Logged[number] = true;
            NoWordingForAText(_logger, loaded.Ids[number], LanguageInUse(loaded));
        }

        return number;
    }

    /// <summary>
    /// The characters a pack worded <paramref name="text"/> with in the language in use, for code holding an
    /// ID where a player should read a wording: the action a key answers to, say, whose name is the packs' to
    /// give and never the game's own code. A text no pack words answers its own ID, as a widget saying it
    /// shows, so a mod's action reads as its ID until that mod words it. A placeholder of the wording is
    /// shown with its braces, exactly as a said text nothing fills shows it.
    /// </summary>
    /// <param name="text">The <c>pack:name</c> of the text, which for an action is the action's own ID.</param>
    /// <remarks>
    /// A plain wording - which is what a name is - is the string the load already holds, so reading one takes
    /// nothing from the heap. Only a wording with a placeholder is written out, and only when it is read.
    /// </remarks>
    public string Wording(NamespacedId text)
    {
        var number = this.NumberOf(text);
        if (number < 0)
        {
            return Volatile.Read(ref _askedForIds)[~number];
        }

        var loaded = Volatile.Read(ref _loaded);
        var parts = WordingOf(loaded, number);
        if (parts.IsDefault)
        {
            return loaded.Ids[number];
        }

        if (parts.Length == 1 && !parts[0].IsSlot)
        {
            return parts[0].Text;
        }

        Span<char> written = stackalloc char[CharactersPerWording];
        return new string(written[..this.Fill(number, written)]);
    }

    private static int NumberOfLanguage(ImmutableArray<PackLanguage> languages, string code)
    {
        for (var at = 0; at < languages.Length; at++)
        {
            if (string.Equals(languages[at].Code, code, StringComparison.Ordinal))
            {
                return at;
            }
        }

        return NoLanguage;
    }

    private static string LanguageInUse(Loaded loaded) => CodeOf(loaded, loaded.Chosen);

    private static string CodeOf(Loaded loaded, int language) =>
        language == NoLanguage ? "" : loaded.Languages[language].Code;

    // The wording in use for a text: the language in use, or the default language when that language has no
    // wording for it. Nothing when neither words it, which is what shows the text's own ID.
    private static ImmutableArray<TextPart> WordingOf(Loaded loaded, int number)
    {
        var languages = loaded.Languages.Length;
        if (languages == 0)
        {
            return default;
        }

        var at = number * languages;
        var chosen = loaded.ByLanguage[at + loaded.Chosen];
        return chosen.IsDefault ? loaded.ByLanguage[at + loaded.Default] : chosen;
    }

    private int NumberOfOneNoPackWords(NamespacedId text)
    {
        lock (_changing)
        {
            if (_askedFor.TryGetValue(text, out var asked))
            {
                return ~asked;
            }

            var at = _askedForIds.Length;
            var grown = new string[at + 1];
            Array.Copy(_askedForIds, grown, at);
            grown[at] = text.ToString();
            Volatile.Write(ref _askedForIds, grown);
            _askedFor.Add(text, at);
            NoWordingForAText(_logger, grown[at], Language);
            return ~at;
        }
    }

    [LogMessage(LogLevel.Warning, "No wording for text {Text} in language {Language} or the one it falls back to")]
    private static partial void NoWordingForAText(JsonLinesLogger logger, string text, string language);

    /// <summary>
    /// The whole published set as one value, so a load or a change of language replaces it with one write: a
    /// frame reads the set before or after one of those, never half of each.
    /// </summary>
    /// <param name="Languages">The languages declared, one per code, sorted by code.</param>
    /// <param name="Texts">The wordings declared, in the order the packs declared them.</param>
    /// <param name="Numbers">The number each text's ID is read by.</param>
    /// <param name="Ids">The ID of each text, by number, which is what a text with no wording shows.</param>
    /// <param name="ByLanguage">
    /// The parsed wording of each text in each language, at <c>number * Languages.Length + language</c>, and
    /// nothing where that language has no wording for that text.
    /// </param>
    /// <param name="NumberTexts">How each language writes a number, by the number that language is read at.</param>
    /// <param name="Logged">Whether a text with no wording at all has been reported to the log already.</param>
    /// <param name="Default">Where the language every text falls back to sits, or -1 when none is loaded.</param>
    /// <param name="Chosen">Where the language in use sits, or -1 when none is loaded.</param>
    private sealed record Loaded(
        ImmutableArray<PackLanguage> Languages,
        ImmutableArray<PackText> Texts,
        Dictionary<NamespacedId, int> Numbers,
        ImmutableArray<string> Ids,
        ImmutableArray<TextPart>[] ByLanguage,
        ImmutableArray<NumberText> NumberTexts,
        bool[] Logged,
        int Default,
        int Chosen);
}
