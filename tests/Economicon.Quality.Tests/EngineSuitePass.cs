// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Cli;

namespace Economicon.Quality.Tests;

/// <summary>
/// How long one pass of the engine's own suite may run before whoever started it stops it and says it is
/// stuck: the limit production reads, read off that suite (<see cref="PassTimeLimit"/>). The fixtures here
/// that run a real pass as a process of its own share it, so they cannot drift apart or from production.
/// </summary>
internal static class EngineSuitePass
{
    /// <summary>The limit, read off the suite once for the whole test run.</summary>
    internal static TimeSpan Limit { get; } = LimitOfTheSuite();

    // The suite is made and dropped again: nothing of it runs until a scenario is started, and its
    // scenarios are what the limit is read from.
    private static TimeSpan LimitOfTheSuite()
    {
        using var engine = new EngineSuite();
        return PassTimeLimit.OfAPassOf(engine.Scenarios());
    }
}
