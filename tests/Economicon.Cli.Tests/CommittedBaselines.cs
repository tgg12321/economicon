// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli.Tests;

/// <summary>
/// The baseline file the repository commits, read from the checkout these tests were built in rather than
/// from the folder the test host happens to run in: the file is the owner's measured history and no test
/// writes to it.
/// </summary>
internal static class CommittedBaselines
{
    public static string Path { get; } = System.IO.Path.Combine(Checkout.Root, "benchmarks", "baselines.jsonl");

    /// <summary>Every entry of the file, in the order it holds them.</summary>
    public static IReadOnlyList<BaselineEntry> Entries()
    {
        var lines = File.ReadAllLines(Path);
        var entries = new List<BaselineEntry>(lines.Length);
        for (var line = 0; line < lines.Length; line++)
        {
            entries.Add(BaselineEntry.Read(Path, line + 1, lines[line]));
        }

        return entries;
    }
}
