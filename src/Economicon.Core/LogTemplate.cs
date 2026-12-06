// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;

namespace Economicon.Core;

/// <summary>
/// The message templates <see cref="JsonLinesLogger.Write"/> takes: text with <c>{Name}</c> holes. The
/// logging package's escaped braces, formats and alignments are refused, not half understood.
/// </summary>
internal static class LogTemplate
{
    private static readonly SearchValues<char> Braces = SearchValues.Create("{}");
    private static readonly SearchValues<char> NotInAName = SearchValues.Create("{}:,");

    public static int CountHoles(string template)
    {
        var rest = template.AsSpan();
        var holes = 0;
        while (true)
        {
            var brace = rest.IndexOfAny(Braces);
            if (brace < 0)
            {
                return holes;
            }

            var name = rest[(brace + 1)..];
            var end = name.IndexOfAny(NotInAName);
            if (rest[brace] == '}' || end < 0 || name[end] != '}')
            {
                throw new ArgumentException(
                    $"Log template '{template}' holds more than text and {{Name}} holes; escaped braces, formats and alignments are not taken.",
                    nameof(template));
            }

            holes++;
            rest = name[(end + 1)..];
        }
    }
}
