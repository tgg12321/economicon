// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// An engine error one run met: the tick it happened on, the system that was running, the module that
/// brought that system, and what the exception said. It is what makes a run's report say where a run broke
/// rather than only that it did (design section 9, <c>errors</c> with tick and system).
/// </summary>
internal sealed record RunError(long Tick, string System, string Module, string Message)
{
    /// <summary>The world's fault, or a host failure outside the world's tick.</summary>
    public static RunError Of(long tick, World world, Exception failure) =>
        world.Fault is { } fault
            ? new RunError(fault.Tick, fault.Source.ToString(), fault.Module.ToString(), fault.ErrorMessage)
            : new RunError(tick, "", "", failure.Message);

    /// <summary>
    /// What a system of <paramref name="world"/> threw on <paramref name="tick"/>. Which system that was is
    /// the one whose ID the world set on <paramref name="log"/> when it started it, which it leaves there
    /// when the system throws.
    /// </summary>
    public static RunError Of(long tick, World world, JsonLinesLog log, Exception failure)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(failure);

        var system = log.System;
        return new RunError(tick, system, ModuleOf(world, system), failure.Message);
    }

    private static string ModuleOf(World world, string system)
    {
        for (var order = 0; order < world.SystemCount; order++)
        {
            if (string.Equals(world.GetSystem(order).ToString(), system, StringComparison.Ordinal))
            {
                return world.GetModule(order).ToString();
            }
        }

        // A line written between two ticks belongs to no system, so neither does what failed there.
        return "";
    }
}
