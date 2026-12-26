// SPDX-License-Identifier: AGPL-3.0-only

// Compiled into every program that reads a world's state out of this engine - the CLI and the programs that
// serve a game host - so the one printer answers for all of them (src/DrivenHost/DrivenTicks.cs says why this
// folder is linked rather than referenced).

using System.Globalization;
using Economicon.Core;

namespace Economicon.DrivenHost;

/// <summary>
/// Prints a decimal number a store holds, for a tool reading state out of a lockstep tier assembly, which
/// holds the bits but may do no decimal arithmetic of its own (determinism rule, "Tier L").
/// </summary>
internal static class DecimalNumberPrinter
{
    /// <summary>
    /// The shortest text <paramref name="bits"/> reads back from exactly, culture-invariant. .NET's own
    /// shortest-round-trip formatting since .NET Core 3.0, so no digit of it is worked out here.
    /// </summary>
    internal static string Text(StoredValueKind kind, long bits) => kind == StoredValueKind.Binary64
        ? BitConverter.Int64BitsToDouble(bits).ToString(null, CultureInfo.InvariantCulture)
        : BitConverter.Int32BitsToSingle((int)bits).ToString(null, CultureInfo.InvariantCulture);
}
