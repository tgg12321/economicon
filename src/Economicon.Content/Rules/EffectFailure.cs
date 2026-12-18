// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Content;

/// <summary>
/// What became of one row's effects: the default for a row every effect was applied to, and otherwise the
/// effect that could not be applied to it. <see cref="ValueEffects.FailureOf"/> reads it.
/// </summary>
/// <param name="Effect">
/// 0 where every effect was applied to the row, and otherwise the effect's place in
/// <see cref="ValueEffects.InOrder"/> counted from one, so that no failure is the default.
/// </param>
/// <param name="Code">
/// The failure of the rule named by <paramref name="InCondition"/>, as <see cref="CompiledRule.FailureOf"/>
/// reads it, or 0 where the value rule gave a number that adding to the row's value left the range.
/// </param>
/// <param name="InCondition">
/// Whether the rule that failed is the effect's condition rather than its value. A condition that cannot be
/// evaluated abandons the row; it is not a row the condition rejected.
/// </param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct EffectFailure(int Effect, int Code, bool InCondition);
