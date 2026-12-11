// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// How one of a scenario's claimed values is written for a reader: a hash as its sixteen hexadecimal digits,
/// a count as its digits, an exact fraction as the decimal a scenario file writes it in. Written in one
/// place, so the line the verb prints and the summary it answers with say a value the same way
/// (<c>report.json</c> writes the same text, in the field's own JSON type).
/// </summary>
internal static class AssertedValue
{
    public static string Written(AssertedKind kind, long raw) => kind switch
    {
        AssertedKind.Hash => TrailRow.Hex(unchecked((ulong)raw)),
        AssertedKind.WholeNumber => raw.ToString(CultureInfo.InvariantCulture),
        _ => Fixed64.FromRaw(raw).ToString(),
    };
}
