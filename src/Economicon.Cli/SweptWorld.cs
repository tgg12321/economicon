// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.Cli;

/// <summary>
/// One world of a sweep, as the sweep's report and its printed summary say it: the seed it ran, the folder
/// its own report is in, whether it held, the hash its state ended on, how many of its claims did not hold,
/// how many engine errors it met and the first of them. Everything in full - every claim, every tick time,
/// the whole hash trail - is in that world's own <c>report.json</c>.
/// </summary>
/// <param name="Seed">The seed this world ran.</param>
/// <param name="Folder">The world's run folder, as its own report names it.</param>
/// <param name="Pass">Whether no error stopped it and every claim it made held.</param>
/// <param name="FinalHash">
/// The hash its state ended on, as the sixteen hexadecimal digits every report writes a hash in, or null
/// where no tick of it closed and there was no state to hash.
/// </param>
/// <param name="FailedAssertions">How many of its claims did not hold.</param>
/// <param name="Errors">How many engine errors it met.</param>
/// <param name="Error">
/// The first engine error, where it met one: a sweep is read to find the world that broke, so the summary
/// says what broke without opening that world's report.
/// </param>
internal sealed record SweptWorld(
    ulong Seed,
    string Folder,
    bool Pass,
    string? FinalHash,
    int FailedAssertions,
    int Errors,
    RunError? Error)
{
    /// <summary>The world as it stands once its run has finished.</summary>
    public static SweptWorld Of(ulong seed, ScenarioRun run)
    {
        ArgumentNullException.ThrowIfNull(run);

        return new SweptWorld(
            seed, run.Folder.Path, run.Passed,
            run.FinalHash?.ToString("x16", CultureInfo.InvariantCulture), run.FailedClaims, run.Errors.Count,
            run.Errors.Count > 0 ? run.Errors[0] : null);
    }
}
