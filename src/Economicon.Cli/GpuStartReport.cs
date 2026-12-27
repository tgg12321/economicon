// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Platform;

namespace Economicon.Cli;

/// <summary>
/// What <c>econ info --gpu</c> answers: how this machine reached a graphics device, and the drivers it
/// offers, so an agent or a player whose picture never came up can see both with no window at all
/// (.claude/rules/visibility.md).
/// </summary>
/// <param name="Drivers">SDL's names for the drivers this system offers, in the order SDL itself tries them.</param>
/// <param name="AskedFor">The driver asked for first, or null where none was named and SDL picked.</param>
/// <param name="AskedForByTheEnvironment">True when SDL's own SDL_GPU_DRIVER named it, which never falls back.</param>
/// <param name="Used">SDL's name for the driver the device runs on.</param>
/// <param name="Device">The name the driver gives the device, for a person to read.</param>
/// <param name="FellBack">True when the driver asked for did not work and another was used in its place.</param>
/// <param name="Tried">Every driver asked for, in order, each with the reason it failed or null where it worked.</param>
internal sealed record GpuStartReport(
    IReadOnlyList<string> Drivers,
    string? AskedFor,
    bool AskedForByTheEnvironment,
    string Used,
    string Device,
    bool FellBack,
    IReadOnlyList<GpuDriverAttempt> Tried)
{
    // Said the way GameHost's log line says it, so the report and the log read alike.
    private const string NoDriverInParticular = "no driver in particular";

    // SDL's own environment variable, named in the text so whoever reads a report of a driver he did not
    // choose knows what to unset.
    private const string TheEnvironmentVariable = "SDL_GPU_DRIVER";

    public static GpuStartReport Of(GpuStart start, string device, ImmutableArray<string> drivers) => new(
        drivers,
        start.AskedFor,
        start.AskedForByTheEnvironment,
        start.Used,
        device,
        start.FellBack,
        start.Tried);

    public string AsText() => string.Join(Environment.NewLine, Lines());

    private IEnumerable<string> Lines()
    {
        yield return $"GPU device on {Used} ({Device})";
        yield return $"Asked for {AskedFor ?? NoDriverInParticular}"
            + (AskedForByTheEnvironment ? $", named by {TheEnvironmentVariable}" : string.Empty);

        foreach (var attempt in Tried.Where(attempt => attempt.Failure is not null))
        {
            yield return $"Fell back over {attempt.Driver ?? NoDriverInParticular}: {attempt.Failure}";
        }

        yield return $"This system offers: {string.Join(", ", Drivers)}";
    }
}
