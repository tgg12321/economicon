// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What kind of value one of a scenario's claims is about, which is what says how its expected value is read
/// from the file and how both values are written into the report.
/// </summary>
internal enum AssertedKind
{
    /// <summary>The world's whole state as one 64-bit hash, written as sixteen hexadecimal digits.</summary>
    Hash,

    /// <summary>A field of whole numbers: a count, a quantity, money.</summary>
    WholeNumber,

    /// <summary>A field of exact fractions (<c>Fixed64</c>): a price, a rate, a ratio.</summary>
    ExactFraction,
}
