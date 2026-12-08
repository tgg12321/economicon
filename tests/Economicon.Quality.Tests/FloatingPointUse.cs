// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;

namespace Economicon.Quality.Tests;

/// <summary>
/// One line of C# that names floating point: <c>float</c>, <c>double</c>, <c>decimal</c>, their framework
/// names or <c>System.Math</c>. Comments and the text of string literals do not count, so prose about a
/// <c>double</c> is not a use of one.
/// </summary>
internal sealed partial record FloatingPointUse(string File, int Line, string Code)
{
    private const int MatchTimeoutMilliseconds = 1000;

    public static IReadOnlyList<FloatingPointUse> In(string file, string source)
    {
        var code = CSharpCode.WithoutCommentsOrLiteralText(file, source).Split('\n');

        return [.. source.Split('\n')
            .Select((text, index) => new FloatingPointUse(file, index + 1, text.Trim()))
            .Where(use => FloatingPointName().IsMatch(code[use.Line - 1]))];
    }

    public override string ToString() => $"{File}:{Line}: {Code}";

    // The keywords and the framework names of the three floating-point types, and System.Math, whose every
    // member returns one. Half is left out: it is also the name of a constant these sources hold.
    [GeneratedRegex(
        @"\b(float|double|decimal|Single|Double|Decimal|Math|MathF)\b",
        RegexOptions.ExplicitCapture,
        MatchTimeoutMilliseconds)]
    private static partial Regex FloatingPointName();
}
