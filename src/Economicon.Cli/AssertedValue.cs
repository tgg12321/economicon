// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// How one of a scenario's claimed values is written for a reader: a hash as its sixteen hexadecimal digits,
/// and everything else through <see cref="StoredValue"/>, the one printer the engine writes a value of a
/// world's state through. Written in one place, so the line the verb prints, the summary it answers with,
/// <c>report.json</c> and a state query all say a value the same way.
/// </summary>
internal static class AssertedValue
{
    public static string Written(AssertedKind kind, long raw) => kind == AssertedKind.Hash
        ? TrailRow.Hex(unchecked((ulong)raw))
        : Stored(kind, raw).ToString();

    /// <summary>The claimed value as the engine's printer holds it; only a hash is none of its kinds.</summary>
    public static StoredValue Stored(AssertedKind kind, long raw) => kind == AssertedKind.WholeNumber
        ? StoredValue.OfAWholeNumber(raw)
        : StoredValue.OfAnExactFraction(Fixed64.FromRaw(raw));
}
