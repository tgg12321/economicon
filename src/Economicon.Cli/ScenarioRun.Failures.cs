// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// What a run makes of a tick that did not finish: whether the run held at all, the claims that did not
/// hold, the rules its world broke, and the engine errors it met, each named with where it happened rather
/// than handed on as a stack trace a shell would have to read. The three are kept apart because they earn
/// different exit codes: a broken rule and a claim that did not hold are failed checks, and an engine error
/// is a bug in a module (design section 9).
/// </summary>
internal sealed partial class ScenarioRun
{
    private readonly List<RunError> _errors = [];

    // The rules the run's world broke, which is the failure of one check: a check reports every rule it
    // found broken together, so the list is that check's and the run is over.
    private readonly List<InvariantFailure> _brokenRules = [];

    /// <summary>
    /// Whether the run held: no engine error stopped a tick, no rule of the world was broken, and every
    /// claim the scenario made was reached and true.
    /// </summary>
    public bool Passed => _errors.Count == 0 && _brokenRules.Count == 0 && _claims.Held;

    /// <summary>How many of the scenario's claims did not hold.</summary>
    public int FailedClaims
    {
        get
        {
            var failed = 0;
            foreach (var claim in _claims.All)
            {
                if (!claim.Held)
                {
                    failed++;
                }
            }

            return failed;
        }
    }

    /// <summary>The engine errors the run met, each naming its tick, its system and that system's module.</summary>
    public IReadOnlyList<RunError> Errors => _errors;

    /// <summary>
    /// The rules the run's world broke, each naming the rule, the part of the world it came out of, that
    /// part's module, the tick and what was said. Empty unless a check failed.
    /// </summary>
    public IReadOnlyList<InvariantFailure> BrokenRules => _brokenRules;

    // Both the changes the watches saw and every log line from the failed tick are flushed before the run
    // ends, so a reader of the folder sees the tick that broke as fully as any other.
    private bool TheFailedTick(long tick, Exception failure)
    {
        _errors.Add(RunError.Of(tick, _world, failure));
        _watches?.TickClosed();
        _log.Flush();
        return false;
    }

    // Why a run asked for a snapshot kept none: a tick that did not finish faulted the world, and a faulted
    // world refuses to be read into a snapshot, so the run names the step it broke in instead of ending on
    // the fault (questions.md, A1). A run asked for no snapshot in the first place has nothing to explain.
    private string? TheReasonTheWorldWasNotKept() =>
        _keepsSnapshot && _world.Fault is { } fault
            ? FormattableString.Invariant(
                $"The world faulted on tick {fault.Tick} in '{fault.Source}', so there was no world to keep")
            : null;
}
