// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.Quality.Tests;

/// <summary>
/// How long a test waits for a program it started (a build, git, the gate, econ) before it stops it as stuck.
/// Each timeout is sized for the owner's PC. A hosted runner, the two-core Windows one above all, ran those
/// programs past them (owner, 2026-12-12), so it names a scale in <see cref="Variable"/>, which only
/// <c>.github/workflows/ci.yml</c> sets. Where it is unset every timeout is the one its test names.
/// </summary>
internal static class ChildProcessTimeout
{
    /// <summary>Holds how many times longer a hosted runner waits; unset or empty everywhere else.</summary>
    internal const string Variable = "ECONOMICON_CI_TIMEOUT_SCALE";

    /// <summary>The scale this machine waits at, read once for the whole test run.</summary>
    private static double Scale { get; } = ScaleOf(Environment.GetEnvironmentVariable(Variable));

    /// <summary>The timeout this machine waits, for one that is <paramref name="onThisPc"/> on the owner's PC.</summary>
    internal static TimeSpan Of(TimeSpan onThisPc) => onThisPc * Scale;

    /// <summary><paramref name="onThisPc"/> scaled by <paramref name="scale"/>, the variable's value.</summary>
    /// <exception cref="InvalidOperationException">The value is no positive number.</exception>
    internal static TimeSpan Of(TimeSpan onThisPc, string? scale) => onThisPc * ScaleOf(scale);

    private static double ScaleOf(string? scale)
    {
        if (string.IsNullOrEmpty(scale))
        {
            return 1;
        }

        if (!double.TryParse(scale, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var times)
            || !double.IsFinite(times)
            || times <= 0)
        {
            throw new InvalidOperationException(
                $"{Variable} holds '{scale}', which is no positive number of times to scale a timeout by.");
        }

        return times;
    }
}
