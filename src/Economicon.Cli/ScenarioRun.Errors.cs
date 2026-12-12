// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What a tick that threw becomes: an engine error naming the tick, the system that was running and
/// that system's module, so a shell is told where a run broke and never reads a stack trace
/// (.claude/rules/visibility.md).
/// </summary>
internal sealed partial class ScenarioRun
{
    private readonly List<RunError> _errors = [];

    /// <summary>The engine errors the run met, each naming its tick, its system and that system's module.</summary>
    public IReadOnlyList<RunError> Errors => _errors;

    // Which system was running: the one whose ID the world set on the log when it started it, which it
    // leaves there when the system throws.
    private RunError TheErrorOf(long tick, Exception failure)
    {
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
