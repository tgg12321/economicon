// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// One scenario only one of the two builds of an A/B comparison measured - added, renamed or removed between
/// the two commits - with that build's runs of it, one a pair. There is no pair and so no ratio to be had for
/// it, and a comparison reports it as not compared rather than dropping it or stopping: a real
/// <c>--against</c> against an older commit meets a suite that has moved on, and the scenarios both builds do
/// have are still judged.
/// </summary>
public sealed record ScenarioOfOneBuild(
    string Scenario, ComparedBuild MeasuredBy, IReadOnlyList<ScenarioMeasurement> Runs);
