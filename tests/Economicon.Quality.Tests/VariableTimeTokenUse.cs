// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;

namespace Economicon.Quality.Tests;

/// <summary>
/// One line of C# that compares the control API's token with a comparison that stops at the first byte that
/// differs. How long such a comparison takes says how much of the token a caller guessed right, which is what
/// lets a caller guess the rest of it byte by byte, so the token is compared only through
/// <c>CryptographicOperations.FixedTimeEquals</c>. Comments and the text of string literals do not count.
/// </summary>
/// <remarks>
/// A timing difference cannot be asserted by running the code: the difference a comparison leaks is smaller
/// than the noise of a busy PC, and a test that measured it would be the flakiest in the suite. This finds it
/// in the source, which is where it can be seen at all.
/// </remarks>
internal sealed partial record VariableTimeTokenUse(string File, int Line, string Code)
{
    private const int MatchTimeoutMilliseconds = 1000;

    public static IReadOnlyList<VariableTimeTokenUse> In(string file, string source)
    {
        var code = CSharpCode.WithoutCommentsOrLiteralText(file, source).Split('\n');

        return [.. source.Split('\n')
            .Select((text, index) => new VariableTimeTokenUse(file, index + 1, text.Trim()))
            .Where(use => ATokenComparison().IsMatch(code[use.Line - 1]))];
    }

    public override string ToString() => $"{File}:{Line}: {Code}";

    // The run's token is the field, so a line that does not name it compares something else: the name of a
    // header, the kind of JSON token the reader is on. A line that names it and hands it to FixedTimeEquals
    // is the one comparison it is allowed; anything else that could tell equal bytes from different ones is
    // this finding.
    [GeneratedRegex(
        @"^(?!.*\bFixedTimeEquals\b)(?=.*\b_token\b).*(\bSequenceEqual\b|\bStartsWith\b|\bCompareTo\b|\.Equals\(|==|!=)",
        RegexOptions.ExplicitCapture,
        MatchTimeoutMilliseconds)]
    private static partial Regex ATokenComparison();
}
