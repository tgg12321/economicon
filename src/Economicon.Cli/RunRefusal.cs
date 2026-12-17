// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What <c>econ run --json</c> prints of a scenario it refuses over its content: a run that did not pass,
/// what it was refused over, the line a person reads and a page of the faults, each naming its pack, the
/// file inside that pack and the line, as <c>econ content validate</c> writes them. It opens with
/// <c>pass</c>, as <see cref="RunSummary"/> does, so a tool reads whether a run held from the same field
/// whichever answer it got, and it names no path of the machine it ran on.
/// </summary>
internal sealed record RunRefusal(bool Pass, string What, string Message, FaultListing Faults)
{
    /// <summary>The refusal of a scenario whose packs did not load, as a tool reads it.</summary>
    /// <param name="faults">The faults the load found, already cut to the page the answer prints.</param>
    public static RunRefusal Of(FaultListing faults)
    {
        ArgumentNullException.ThrowIfNull(faults);
        return new(
            Pass: false,
            What: "content",
            FormattableString.Invariant(
                $"The packs the scenario names hold {faults.Total} fault{(faults.Total == 1 ? "" : "s")}, so no world was built."),
            faults);
    }
}
