// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI.Tests;

/// <summary>
/// The wordings the widgets of these tests say: a short language and a long one, so the same screen can be
/// read in a language whose lines are far wider than the boxes it gives them. The slots name the bound
/// properties of <see cref="WarmthView"/>, because that is what a widget fills them from.
/// </summary>
internal static class Wordings
{
    /// <summary>The second language's code, whose wordings are long enough to wrap in any box.</summary>
    internal const string LongLanguage = "zz";

    internal const string LongTitle = "The readings every station of the whole north sent in this month";

    internal const string LongPlace = "The place these readings were taken at is called {Place}, in the north";

    internal const string LongWarmth = "The warmth every one of those stations reported is {Warmth} degrees";

    /// <summary>A wording no widget's buffer holds whole, for what a text too long for it does.</summary>
    internal static string LongerThanTheBuffer =>
        new('w', BoundValues<WarmthView>.CharactersPerSaidText + 100);

    /// <summary>The def file of a pack bringing both languages and every wording these tests say.</summary>
    internal static string Defs => $$"""
        [
          {{Language("english", "en", isDefault: true)}},
          {{Language("long-words", LongLanguage, isDefault: false)}},
          {{Wording("title", "en", "Readings")}},
          {{Wording("title", LongLanguage, LongTitle)}},
          {{Wording("place", "en", "At {Place}.")}},
          {{Wording("place", LongLanguage, LongPlace)}},
          {{Wording("warmth", "en", "Warmth {Warmth}.")}},
          {{Wording("warmth", LongLanguage, LongWarmth)}},
          {{Wording("mean", "en", "Mean {average}.")}},
          {{Wording("longer-than-the-buffer", "en", LongerThanTheBuffer)}},
          {{Wording("dig", "en", "Dig a hole")}}
        ]
        """;

    private static string Language(string name, string code, bool isDefault) => $$"""
        {
          "type": "engine:ui-language", "id": "testpack.themes:{{name}}",
          "code": "{{code}}", "isDefault": {{(isDefault ? "true" : "false")}}
        }
        """;

    private static string Wording(string text, string language, string value) => $$"""
        {
          "type": "engine:ui-text", "id": "testpack.themes:{{text}}.{{language}}",
          "text": "testpack.themes:{{text}}", "language": "{{language}}", "value": "{{value}}"
        }
        """;
}
