// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;

namespace Economicon.Quality.Tests;

/// <summary>
/// One line of C# that holds floating point: <c>float</c>, <c>double</c>, <c>decimal</c>, their framework
/// names, <c>System.Math</c>, or a literal that is one of them by its own shape - <c>2.0</c>, <c>1e9</c>,
/// <c>1.5f</c>, <c>3m</c>, <c>.5</c> - which is floating-point arithmetic with none of those words anywhere
/// near it. Comments and the text of string literals do not count, so prose about a <c>double</c> is not a
/// use of one.
/// </summary>
internal sealed partial record FloatingPointUse(string File, int Line, string Code)
{
    private const int MatchTimeoutMilliseconds = 1000;

    public static IReadOnlyList<FloatingPointUse> In(string file, string source)
    {
        var code = CSharpCode.WithoutCommentsOrLiteralText(file, source).Split('\n');

        return [.. source.Split('\n')
            .Select((text, index) => new FloatingPointUse(file, index + 1, text.Trim()))
            .Where(use => FloatingPoint().IsMatch(code[use.Line - 1]))];
    }

    public override string ToString() => $"{File}:{Line}: {Code}";

    // The keywords and the framework names of the three floating-point types, and System.Math, whose every
    // member returns one. Half is left out: it is also the name of a constant these sources hold. Then a
    // literal whose own shape makes it one: digits with a point, an exponent or an f, d or m suffix, or a
    // point before digits with no name in front of it. A hex literal is not one of those - its digits run
    // straight on from the 0x, so there is no word boundary in front of the ones an F or a D could end.
    [GeneratedRegex(
        @"\b(float|double|decimal|Single|Double|Decimal|Math|MathF)\b"
            + @"|\b[0-9][0-9_]*(\.[0-9]|[eE][-+]?[0-9]|[fFdDmM]\b)"
            + @"|(?<![\w.])\.[0-9]",
        RegexOptions.ExplicitCapture,
        MatchTimeoutMilliseconds)]
    private static partial Regex FloatingPoint();
}
