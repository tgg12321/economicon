// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// One rule that failed while the world ran, as a run's JSON carries it: what went wrong, where the compiler
/// read it, the system that was working it out, and how many rows it had to abandon. A rule that fails again
/// is this one entry counting the rows, between the first tick it failed on and the latest, so a rule that
/// fails on a whole store cannot fill the page.
/// </summary>
/// <param name="FirstTick">The tick the rule first failed on.</param>
/// <param name="LatestTick">The last tick it failed on, which is the first one when it failed once.</param>
/// <param name="System">The system that was working the rule out.</param>
/// <param name="Kind">What went wrong: an overflow, or a division by zero.</param>
/// <param name="Operation">The step of the rule that could not be worked out.</param>
/// <param name="Pack">The pack the rule was written in.</param>
/// <param name="File">The file of that pack, as the pack names it.</param>
/// <param name="Line">The line of that file the rule is written on.</param>
/// <param name="Column">The column of that line the rule starts at.</param>
/// <param name="Rows">How many rows the rule abandoned over the whole run.</param>
internal sealed record FailedRule(
    long FirstTick,
    long LatestTick,
    string System,
    RuleFailureKind Kind,
    string Operation,
    string Pack,
    string File,
    int Line,
    int Column,
    long Rows)
{
    /// <summary>The entry for one failure a world held.</summary>
    public static FailedRule Of(WorldRuleFailure failure) => new(
        failure.FirstTick,
        failure.LatestTick,
        failure.System.ToString(),
        failure.Rule.Kind,
        failure.Rule.Operation,
        failure.Rule.Position.Pack,
        failure.Rule.Position.File,
        failure.Rule.Position.Line,
        failure.Rule.Position.Column,
        failure.Rows);
}
