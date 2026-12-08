// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;

namespace Economicon.Quality.Tests;

/// <summary>
/// One line of C# that compares or folds text by a language's rules rather than byte by byte. Comments and
/// the text of string literals do not count. The engine builds with <c>InvariantGlobalization</c> on, where
/// every culture behaves as the invariant one, so a culture-aware comparison inside the engine cannot be
/// caught by running it here - a game that hosts the engine without that switch would get the language's
/// order instead. This finds it in the source, which is where it can be seen at all.
/// </summary>
internal sealed partial record CultureSensitiveTextUse(string File, int Line, string Code)
{
    private const int MatchTimeoutMilliseconds = 1000;

    public static IReadOnlyList<CultureSensitiveTextUse> In(string file, string source)
    {
        var code = CSharpCode.WithoutCommentsOrLiteralText(file, source).Split('\n');

        return [.. source.Split('\n')
            .Select((text, index) => new CultureSensitiveTextUse(file, index + 1, text.Trim()))
            .Where(use => ACultureSensitiveCall().IsMatch(code[use.Line - 1]))];
    }

    public override string ToString() => $"{File}:{Line}: {Code}";

    // A culture to compare or format by; the case foldings, whose Turkish answers differ from every other
    // language's; string.Compare, whose every overload but the ordinal ones asks a language (CompareOrdinal
    // is a different name, so it does not match); and any StringComparison that is not plain Ordinal, which
    // leaves out OrdinalIgnoreCase: two IDs that differ only in case are two IDs.
    [GeneratedRegex(
        @"\b(CultureInfo|CurrentCulture|InvariantCulture|CompareOptions|ToLower|ToUpper)\b"
            + @"|\bstring\.Compare\(|\bStringComparison\.(?!Ordinal\b)",
        RegexOptions.ExplicitCapture,
        MatchTimeoutMilliseconds)]
    private static partial Regex ACultureSensitiveCall();
}
