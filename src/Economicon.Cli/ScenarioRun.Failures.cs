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

    // The error reads the running system before the watches write their changes. Both the changes and
    // every log line from the failed tick are flushed before the run ends.
    private bool TheFailedTick(long tick, Exception failure)
    {
        _errors.Add(TheErrorOf(tick, failure));
        _watches?.TickClosed();
        _log.Flush();
        return false;
    }

    // Which system was running: the one whose ID the world set on the log when it started it, which it
    // leaves there when the system throws.
    private RunError TheErrorOf(long tick, Exception failure)
    {
        // A bug inside an invariant is an engine error like any other, but no system was running when it
        // threw, so the invariant and its module are what the report has to name.
        if (failure is InvariantThrewException threw)
        {
            return new RunError(tick, threw.Invariant.ToString(), threw.Module.ToString(), failure.Message);
        }

        var system = _log.System;
        return new RunError(tick, system, ModuleOf(system), failure.Message);
    }

    private string ModuleOf(string system)
    {
        for (var order = 0; order < _world.SystemCount; order++)
        {
            if (string.Equals(_world.GetSystem(order).ToString(), system, StringComparison.Ordinal))
            {
                return _world.GetModule(order).ToString();
            }
        }

        // A line written between two ticks belongs to no system, so neither does what failed there.
        return "";
    }
}
