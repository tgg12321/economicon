// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;

namespace Economicon.Quality.Tests;

/// <summary>
/// One line of C# that names <c>System.Random</c>. Comments and the text of string literals do not count, so
/// prose about why it is banned is not a use of it. .NET does not promise its sequence between versions, so a
/// draw taken from it is a draw that may change under a runtime upgrade, and one shared between threads gives
/// a different sequence whenever they take turns differently.
/// </summary>
internal sealed partial record SystemRandomUse(string File, int Line, string Code)
{
    private const int MatchTimeoutMilliseconds = 1000;

    public static IReadOnlyList<SystemRandomUse> In(string file, string source)
    {
        var code = CSharpCode.WithoutCommentsOrLiteralText(file, source).Split('\n');

        return [.. source.Split('\n')
            .Select((text, index) => new SystemRandomUse(file, index + 1, text.Trim()))
            .Where(use => TheSharedGenerator().IsMatch(code[use.Line - 1]))];
    }

    public override string ToString() => $"{File}:{Line}: {Code}";

    // The type's own name, on its own: RandomSource and RandomNumberGenerator hold it without being it, and a
    // word boundary is what tells them apart.
    [GeneratedRegex(@"\bRandom\b", RegexOptions.ExplicitCapture, MatchTimeoutMilliseconds)]
    private static partial Regex TheSharedGenerator();
}
