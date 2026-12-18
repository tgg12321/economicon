// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Content;

/// <summary>
/// What became of one row's combining: the default for a row whose result stands, and otherwise the
/// modifier that could not be applied to it. <see cref="ValueModifiers.FailureOf"/> reads it.
/// </summary>
/// <param name="Modifier">
/// 0 where the row's result stands, and otherwise the modifier's place in
/// <see cref="ValueModifiers.InOrder"/> counted from one, so that no failure is the default.
/// </param>
/// <param name="Code">
/// The failure of the rule named by <paramref name="InCondition"/>, as <see cref="CompiledRule.FailureOf"/>
/// reads it, or 0 where the amount rule gave a number that applying to the row's value left the range.
/// </param>
/// <param name="InCondition">
/// Whether the rule that failed is the modifier's condition rather than its amount. A condition that cannot
/// be evaluated abandons the row; it is not a row the condition rejected.
/// </param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct ModifierFailure(int Modifier, int Code, bool InCondition);
