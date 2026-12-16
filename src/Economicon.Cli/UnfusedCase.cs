// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// A case of <c>(a * b) + c</c>: the operands as their bits, the answer two roundings give and the answer
/// one rounding gives. The two answers always differ, which is what makes the case worth asking about.
/// </summary>
/// <param name="Name">What the case catches, for a failure message.</param>
/// <param name="A">The multiplier's bits, in the low 32 for a <c>float</c> case.</param>
/// <param name="B">The multiplicand's bits.</param>
/// <param name="C">The addend's bits.</param>
/// <param name="Unfused">The bits of <c>(a * b) + c</c> with the product rounded first.</param>
/// <param name="Fused">The bits the one-rounding answer has instead.</param>
public readonly record struct UnfusedCase(string Name, ulong A, ulong B, ulong C, ulong Unfused, ulong Fused);
