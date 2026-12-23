// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Mods;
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
    /// <param name="catalog">The modules the host has, which the packs' own code adds to.</param>
    /// <param name="error">Where the faults are written: a verb's answer never holds half of one.</param>
    /// <param name="limit">How many of the faults to print.</param>
    /// <param name="withTheirCode">
    /// The catalog again with every module the packs' code declares, which is what a world of those packs is
    /// built from. The one handed in comes back where no pack carried code.
    /// </param>
    /// <param name="fingerprint">The fingerprint of the loaded packs, or no packs on failure.</param>
    public static ScenarioWorldContent? Read(
        IReadOnlyList<string> folders, string cannot, ModuleCatalog catalog, TextWriter error, int limit,
        out ModuleCatalog withTheirCode, out ContentFingerprint fingerprint)
    {
        ArgumentNullException.ThrowIfNull(error);
        ArgumentNullException.ThrowIfNull(catalog);

        fingerprint = ContentFingerprint.OfNoPacks([]);
        if (!TheCodeOf(folders, catalog, cannot, error, limit, out withTheirCode, out var code))
        {
            return null;
        }

        var read = ScenarioContent.LoadedFrom(
            folders, withTheirCode.DefTypes(), withTheirCode.RuleValues(), code);
        fingerprint = read.Fingerprint ?? ContentFingerprint.OfNoPacks([]);
        if (read.Defs is { } defs)
        {
            return new ScenarioWorldContent(defs, read.Rules);
        }

        // A pack that does not load is said to be the fault, naming the pack and the file, rather than an
        // answer that quietly holds no defs.
        Say(cannot, read.Faults, error, limit);
        return null;
    }

    /// <summary>
    /// The code these packs carry, loaded before their content is read and before any world is built: a
    /// playback of a run over a pack that brought a mod runs on the module that pack's code declares, and
    /// the def types that code registers are what its own defs are read against. No code and the catalog as
    /// it came where no pack carries any; false once a fault in that code has been written to
    /// <paramref name="error"/>.
    /// </summary>
    private static bool TheCodeOf(
        IReadOnlyList<string> folders,
        ModuleCatalog catalog,
        string cannot,
        TextWriter error,
        int limit,
        out ModuleCatalog withTheirCode,
        out ImmutableArray<FingerprintedCode> code)
    {
        withTheirCode = catalog;
        code = [];
        if (folders.Count == 0)
        {
            return true;
        }

        // Opened here and again by the content read below, as a scenario's packs are (ScenarioCode): the def
        // types that read needs come from the modules, and the modules come from the code in these packs.
        // A set that would not open carries no code, and its own faults are the content read's to tell.
        using var packs = PackSet.Open([.. folders]);
        var loaded = LoadedCode.Of(packs);
        var brought = PackModules.Of(loaded);
        if (!brought.Ok)
        {
            Say(cannot, brought.Errors, error, limit);
            return false;
        }

        var alreadyHeld = ScenarioCode.AlreadyHeldBy(catalog, brought.Modules);
        if (!alreadyHeld.IsEmpty)
        {
            Say(cannot, alreadyHeld, error, limit);
            return false;
        }

        code = loaded.Fingerprinted;
        withTheirCode = brought.Modules.IsEmpty
            ? catalog
            : catalog.With([.. brought.Modules.Select(module => module.New)]);
        return true;
    }

    private static void Say(
        string cannot, ImmutableArray<ContentError> faults, TextWriter error, int limit)
    {
        var listed = FaultListing.Of(faults, skipped: 0, limit);
        var counted = FormattableString.Invariant($"{faults.Length} fault{(faults.Length == 1 ? "" : "s")}");
        error.WriteLine($"{cannot}: the packs named hold {counted}, so no content was read.");
        foreach (var fault in listed.Shown)
        {
            error.WriteLine($"  {ContentError.NameOf(fault.Stage)} {fault}");
        }
    }
}
