// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The packs a command line names, read for a verb that works on a file rather than on a scenario: a
/// snapshot to inspect, a replay to play back, two runs to bisect. None of those files holds the content its
/// run read - they hold state and the dense IDs it was written with - so the content comes from the command
/// line, through the one path <see cref="ScenarioContent"/> loads a scenario's packs by.
/// </summary>
internal static class NamedPacks
{
    /// <summary>
    /// The defs and rules these folders hold, or null once what is wrong with them has been written to
    /// <paramref name="error"/>. Naming no folder is a world with no content, which is what every file
    /// recorded before packs were in the scenario format needs; its rules are none, against the catalogue
    /// the program's own modules register, so a module binding a rule value is still built.
    /// </summary>
    /// <param name="folders">Where each pack lies, as the command line named them.</param>
    /// <param name="cannot">What the verb cannot do and to which file, e.g. <c>Cannot inspect 'world.esnp'</c>.</param>
    /// <param name="defTypes">The def types the modules of the program register.</param>
    /// <param name="values">The values the modules of the program let a rule name.</param>
    /// <param name="error">Where the faults are written: a verb's answer never holds half of one.</param>
    /// <param name="limit">How many of the faults to print.</param>
    /// <param name="fingerprint">The fingerprint of the loaded packs, or no packs on failure.</param>
    public static ScenarioWorldContent? Read(
        IReadOnlyList<string> folders, string cannot, DefTypeRegistry defTypes, RuleValueCatalogue values,
        TextWriter error, int limit, out ContentFingerprint fingerprint)
    {
        ArgumentNullException.ThrowIfNull(error);

        var read = ScenarioContent.LoadedFrom(folders, defTypes, values);
        fingerprint = read.Fingerprint ?? ContentFingerprint.OfNoPacks([]);
        if (read.Defs is { } defs)
        {
            return new ScenarioWorldContent(defs, read.Rules);
        }

        // A pack that does not load is said to be the fault, naming the pack and the file, rather than an
        // answer that quietly holds no defs.
        var faults = read.Faults;
        var listed = FaultListing.Of(faults, skipped: 0, limit);
        var counted = FormattableString.Invariant($"{faults.Length} fault{(faults.Length == 1 ? "" : "s")}");
        error.WriteLine($"{cannot}: the packs named hold {counted}, so no content was read.");
        foreach (var fault in listed.Shown)
        {
            error.WriteLine($"  {ContentError.NameOf(fault.Stage)} {fault}");
        }

        return null;
    }
}
