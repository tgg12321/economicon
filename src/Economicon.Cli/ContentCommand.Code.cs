// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Mods;

namespace Economicon.Cli;

/// <summary>
/// The <c>code</c> half of <c>econ content</c>: the code packs of a set with what became of each assembly
/// they name, which is what a game shows a player before any of that code runs
/// (work/m6-mod-loader/goal.md, Done when, item 4). It sits beside <see cref="ContentCommand"/> to keep
/// both files inside the length the guard allows.
/// </summary>
internal static partial class ContentCommand
{
    /// <summary>A page of the code packs, or null where the code was not asked about.</summary>
    private static CodeListing? Listed(LoadedCode? code, ContentOptions asked) =>
        code is null ? null : CodeListing.Of(code.Packs, asked.Skipped, asked.Limit);

    /// <summary>
    /// The code packs as one line each, with their assemblies under them: what a game shows a player before
    /// any of that code runs. The tier and the reason an assembly was left alone are in the <c>--json</c>
    /// output too, which is what a tool and an agent read.
    /// </summary>
    private static void WriteCode(CodeListing code, TextWriter output)
    {
        output.WriteLine(Counted.Line(code.Total, "code pack", code.Skipped, code.Shown.Length));
        for (var at = 0; at < code.Shown.Length; at++)
        {
            var pack = code.Shown[at];
            output.WriteLine($"  {code.Skipped + at + 1} {pack.Id} {pack.Version}");
            var carried = pack.Assemblies;
            output.WriteLine($"    {Counted.Line(
                carried.Total, "assembly", "assemblies", carried.Skipped, carried.Shown.Length)}");
            foreach (var assembly in carried.Shown)
            {
                output.WriteLine($"      {OneLineOf(assembly)}");
            }

            WriteHashes(pack.Hashed, output);
        }
    }

    // The hash of every file of the pack whose bytes became an assembly, under its own count: a reader
    // joining this to the list above does it by path, which is the same word in both.
    private static void WriteHashes(HashedAssemblyListing hashed, TextWriter output)
    {
        output.WriteLine($"    {Counted.Line(
            hashed.Total, "hashed file", hashed.Skipped, hashed.Shown.Length)}");
        foreach (var file in hashed.Shown)
        {
            output.WriteLine($"      {file.Path} {file.Hash}");
        }
    }

    // One assembly under its pack: where it is and which half it runs in, written the way the pack listing
    // writes it, then the tier it is stamped with, or why this host left it alone.
    private static string OneLineOf(CodeAssemblyListed assembly) =>
        $"{assembly.Path}@{assembly.Runs} " + (assembly.Skipped is { } why ? $"skipped: {why}" : $"{assembly.Tier} loaded");
}
