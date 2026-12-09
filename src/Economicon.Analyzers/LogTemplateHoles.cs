// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Analyzers;

/// <summary>
/// Counts the <c>{Name}</c> holes of a log template, by the same grammar the engine's own LogTemplate reads
/// at run time: text and holes, and nothing else. It is written again here rather than shared because this
/// assembly targets netstandard2.0, which has none of the span API the engine's copy is built on; the two
/// agreeing is what the generator's template tests check, through the line a generated call writes.
/// </summary>
internal static class LogTemplateHoles
{
    private static readonly char[] Braces = ['{', '}'];

    // A hole's name ends at its closing brace. Any of these inside one means the template holds more than
    // text and holes - the logging package's escaped braces, formats and alignments - which is refused.
    private static readonly char[] NotInAName = ['{', '}', ':', ','];

    /// <summary>
    /// How many holes <paramref name="template"/> has, or null when it holds something other than text and
    /// <c>{Name}</c> holes, which the engine's typed call refuses by throwing.
    /// </summary>
    public static int? Count(string template)
    {
        var holes = 0;
        var at = 0;
        while (true)
        {
            var brace = template.IndexOfAny(Braces, at);
            if (brace < 0)
            {
                return holes;
            }

            var end = template.IndexOfAny(NotInAName, brace + 1);
            if (template[brace] == '}' || end < 0 || template[end] != '}')
            {
                return null;
            }

            holes++;
            at = end + 1;
        }
    }
}
