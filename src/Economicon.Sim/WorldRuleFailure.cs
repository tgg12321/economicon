// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One rule of a world's content that could not be worked out while the world ran, and every row it
/// abandoned: the same rule failing the same way is one of these however many rows or ticks it failed on, so
/// a rule that fails on every row of a large store cannot bury the rest of a run's report
/// (work/m3-rules-world/questions.md, A2).
/// </summary>
/// <param name="System">The system that was running when the rule was worked out.</param>
/// <param name="Rule">
/// What went wrong, the operation it went wrong in, and the pack, file and line that operation is written
/// on, as the compiler recorded them.
/// </param>
/// <param name="FirstTick">The tick it first failed on.</param>
/// <param name="LatestTick">The tick it last failed on, which is <paramref name="FirstTick"/> until it fails again.</param>
/// <param name="Rows">How many rows it has abandoned in all.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct WorldRuleFailure(
    NamespacedId System, RuleFailure Rule, long FirstTick, long LatestTick, long Rows)
{
    public override string ToString() => FormattableString.Invariant(
        $"tick {FirstTick} {System}: {Rule.Kind} in {Rule.Operation} at {Rule.Position.Pack}/{Rule.Position.File}:{Rule.Position.Line} ({Rows} rows)");
}
