// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What <c>econ run --peers N --json</c> prints: how many peers played the scenario at what turn delay, how
/// far they got, how many checkpoints of their state were compared and whether they agreed, and then the
/// four lists a reader acts on - the stores a peer did not share, each peer's claims, the rules that failed
/// as each peer ticked, and the engine error that ended the run. It names no run folder and no time: a peered run writes none, so two PCs handed the
/// same file print the same line (.claude/rules/visibility.md, bounded output).
/// </summary>
internal sealed record PeeredRunSummary(
    string Scenario,
    bool Pass,
    int Peers,
    int TurnDelay,
    ulong Seed,
    long TicksRun,
    int Ticks,
    int Systems,
    long CheckpointsCompared,
    bool CheckpointsAgreed,
    IReadOnlyList<PeerMismatch> Mismatches,
    IReadOnlyList<PeerClaims> Claims,
    IReadOnlyList<PeerRuleFailures> RuleFailures,
    IReadOnlyList<PeerError> Errors)
{
    /// <summary>The group as it stands once it has stopped, with every list cut to the scenario's page size.</summary>
    public static PeeredRunSummary Of(ScenarioPeers peers, ScenarioFile scenario, bool pass)
    {
        ArgumentNullException.ThrowIfNull(peers);
        ArgumentNullException.ThrowIfNull(scenario);

        var pageSize = scenario.Settings.PageSize;
        var claims = new List<PeerClaims>(peers.PeerCount);
        var failures = new List<PeerRuleFailures>(peers.PeerCount);
        for (var peer = 0; peer < peers.PeerCount; peer++)
        {
            claims.Add(new PeerClaims(peer, RunClaims.Of(peers.ClaimsOf(peer).All, pageSize)));
            failures.Add(new PeerRuleFailures(peer, RunRuleFailures.Of(peers.RulesOf(peer), pageSize)));
        }

        return new(
            scenario.Name.ToString(),
            pass,
            peers.PeerCount,
            peers.TurnDelay,
            scenario.Seed.Value,
            peers.TicksRun,
            scenario.Ticks,
            peers.SystemCount,
            peers.CheckpointsCompared,
            peers.Mismatches.Count == 0,
            [.. peers.Mismatches.Take(pageSize).Select(PeerMismatch.Of)],
            claims,
            failures,
            [.. peers.Errors.Take(pageSize)]);
    }
}
