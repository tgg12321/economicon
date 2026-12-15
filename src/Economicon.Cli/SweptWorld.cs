// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.Cli;

/// <summary>
/// One world of a sweep, as the sweep's report and its printed summary say it: the seed it ran, the folder
/// its own report is in, whether it held, the hash its state ended on, how many of its claims did not hold,
/// how many of its rules it broke and the first of those, how many checks it ran, how many engine errors it
/// met and the first of them. Everything in full - every claim, every rule, every tick time, the whole hash
/// trail - is in that world's own <c>report.json</c>.
/// </summary>
/// <param name="Seed">The seed this world ran.</param>
/// <param name="Folder">The world's run folder, as its own report names it.</param>
/// <param name="Pass">Whether no error stopped it and every claim it made held.</param>
/// <param name="FinalHash">
/// The hash its state ended on, as the sixteen hexadecimal digits every report writes a hash in, or null
/// where no tick of it closed and there was no state to hash.
/// </param>
/// <param name="FailedAssertions">How many of its claims did not hold.</param>
/// <param name="BrokenRules">How many rules its world broke, which is a failed check and not an error.</param>
/// <param name="Broken">
/// The first rule it broke, where it broke one: a sweep is read to find the seed that breaks, so the summary
/// says which rule without opening that world's report.
/// </param>
/// <param name="Checks">How many times its world checked its rules.</param>
/// <param name="Errors">How many engine errors it met.</param>
/// <param name="Error">
/// The first engine error, where it met one: a sweep is read to find the world that broke, so the summary
/// says what broke without opening that world's report.
/// </param>
/// <param name="Bundle">
/// The bundle this world left, as its own folder names it, or null where every tick of it held: a sweep is
/// read to find the seed that breaks, and the bundle is what is opened next.
/// </param>
internal sealed record SweptWorld(
    ulong Seed,
    string Folder,
    bool Pass,
    string? FinalHash,
    int FailedAssertions,
    int BrokenRules,
    BrokenRule? Broken,
    long Checks,
    int Errors,
    RunError? Error,
    string? Bundle)
{
    /// <summary>The world as it stands once its run has finished.</summary>
    public static SweptWorld Of(ulong seed, ScenarioRun run)
    {
        ArgumentNullException.ThrowIfNull(run);

        var broken = run.BrokenRules;
        return new SweptWorld(
            seed, run.Folder.Path, run.Passed,
            run.FinalHash?.ToString("x16", CultureInfo.InvariantCulture), run.FailedClaims, broken.Count,
            broken.Count > 0 ? BrokenRule.Of(broken[0]) : null, run.World.ChecksRun, run.Errors.Count,
            run.Errors.Count > 0 ? run.Errors[0] : null, run.Bundle.File);
    }
}
