// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// The shortest text a decimal number reads back from exactly, worked out from the bits a store holds it as.
/// Whatever reads a store of decimal numbers hands one of these in: a lockstep tier assembly holds and prints
/// those bits but does no decimal arithmetic at all, so the digits are formatted outside it (determinism rule,
/// "Tier L").
/// </summary>
/// <param name="kind">
/// <see cref="StoredValueKind.Binary64"/> or <see cref="StoredValueKind.Binary32"/>, which says how many of
/// the bits are the number.
/// </param>
/// <param name="bits">The value's bits, the narrower form in the low four bytes.</param>
/// <returns>The number as text, which is culture-invariant and is JSON number text for a finite value.</returns>
public delegate string DecimalNumberText(StoredValueKind kind, long bits);
