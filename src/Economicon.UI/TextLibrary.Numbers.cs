// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Globalization;
using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// How numbers filled into a text are written: the engine's own writing, which reads no culture from the
/// operating system and takes an exact fraction's digits from its own bits, and the registration a game or a
/// mod replaces it with for one language.
/// </summary>
public sealed partial class TextLibrary
{
    // The characters a number's writing is given. Past the longest the engine writes (a sign, ten whole
    // digits, a point and ten places), with room for the grouping and the signs a language of its own adds;
    // a writing that wants more leaves the number out of the filled text and counts it.
    private const int LongestNumberText = 64;

    // The engine's own writing, held once per library rather than made per fill: a method group becomes a
    // new delegate every time it is converted. Per library and not in a static, as every field of a
    // presentation assembly is (PresentationArchitectureTests).
    private readonly NumberText _invariantNumbers = TheNumberInvariantly;

    private readonly Dictionary<string, NumberText> _numberTexts = new(StringComparer.Ordinal);

    /// <summary>
    /// Puts <paramref name="numbers"/> in use for every number filled into a text while
    /// <paramref name="language"/> is the language in use, in place of the engine's own writing. The code
    /// need not be one any loaded pack declares yet: a mod registers its writing as it starts, before the
    /// load that brings its language. A second registration for one code replaces the first, as a later
    /// pack's patch of a style's field replaces an earlier one.
    /// </summary>
    /// <param name="language">The code of the language whose numbers these are.</param>
    /// <param name="numbers">How that language writes a number.</param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="language"/> or <paramref name="numbers"/> is null.
    /// </exception>
    public void FormatNumbersOf(string language, NumberText numbers)
    {
        ArgumentNullException.ThrowIfNull(language);
        ArgumentNullException.ThrowIfNull(numbers);

        lock (_changing)
        {
            _numberTexts[language] = numbers;
            var loaded = _loaded;
            Volatile.Write(ref _loaded, loaded with { NumberTexts = NumberTextsOf(loaded.Languages) });
        }
    }

    /// <summary>
    /// Whether a writing of its own is in use for <paramref name="language"/> rather than the engine's, which
    /// is what an agent reads to tell whose digits a screen is showing.
    /// </summary>
    /// <param name="language">The code of a language.</param>
    /// <exception cref="ArgumentNullException"><paramref name="language"/> is null.</exception>
    public bool FormatsNumbersItself(string language)
    {
        ArgumentNullException.ThrowIfNull(language);

        lock (_changing)
        {
            return _numberTexts.ContainsKey(language);
        }
    }

    // The engine's own writing: a whole number in digits and an exact fraction to the places the wording
    // asked for, or to as many as tell it apart from its neighbours with the trailing zero places left off
    // where it asked for none. Culture-invariant throughout (determinism rule, "Culture-invariant"), and no
    // float on the way: the digits of a fraction come from its raw count of steps, which Fixed64.TryFormat
    // works out in integers.
    private static bool TheNumberInvariantly(TextNumber number, Span<char> into, out int written)
    {
        if (!number.IsExactFraction)
        {
            return number.Raw.TryFormat(into, out written, default, CultureInfo.InvariantCulture);
        }

        if (!number.ExactFraction.TryFormat(into, out written, number.Places))
        {
            written = 0;
            return false;
        }

        // A wording that asked for places asked for exactly those, zeros and all: 1.90 keeps its second place.
        if (number.Places == Fixed64.EveryPlace)
        {
            written = WithoutTrailingZeroPlaces(into[..written]);
        }

        return true;
    }

    // Fixed64 writes ten places always, so 1.5 arrives as "1.5000000000": the zeros below the last digit that
    // says anything carry no information, and a whole value loses its point altogether.
    private static int WithoutTrailingZeroPlaces(ReadOnlySpan<char> text)
    {
        var point = text.IndexOf('.');
        if (point < 0)
        {
            return text.Length;
        }

        var last = text.Length;
        while (last > point + 1 && text[last - 1] == '0')
        {
            last--;
        }

        return last == point + 1 ? point : last;
    }

    private NumberText NumberTextOf(Loaded loaded) =>
        loaded.Chosen == NoLanguage ? _invariantNumbers : loaded.NumberTexts[loaded.Chosen];

    // One writing per loaded language, by the number that language is read at, so a fill reads it as an
    // array entry rather than by looking its code up.
    private ImmutableArray<NumberText> NumberTextsOf(ImmutableArray<PackLanguage> languages)
    {
        if (languages.Length == 0)
        {
            return [];
        }

        var texts = ImmutableArray.CreateBuilder<NumberText>(languages.Length);
        foreach (var language in languages)
        {
            texts.Add(_numberTexts.GetValueOrDefault(language.Code, _invariantNumbers));
        }

        return texts.MoveToImmutable();
    }
}
