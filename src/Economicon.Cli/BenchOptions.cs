// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Cli;

/// <summary>What one command line of <c>bench</c> asked for.</summary>
// Nothing reads its bytes, so the runtime may lay the fields out as it likes.
[StructLayout(LayoutKind.Auto)]
internal readonly record struct BenchOptions(
    string Suite,
    string BaselineFilePath,
    bool TheDefaultBaselineFile,
    bool Json,
    bool Record,
    string? Against)
{
    /// <summary>The file the baselines are read from when the command line names none.</summary>
    internal static readonly string DefaultBaselineFile = Path.Combine("benchmarks", "baselines.jsonl");

    /// <summary>
    /// What the options after the suite asked for, or none when one of them is not an option of this verb.
    /// </summary>
    internal static BenchOptions? Of(string suite, string[] afterTheSuite)
    {
        var json = false;
        var record = false;
        string? against = null;
        var baselineFile = DefaultBaselineFile;
        var theDefaultBaselineFile = true;
        var rest = afterTheSuite.AsSpan();
        while (rest.Length > 0)
        {
            switch (rest)
            {
                case ["--json", ..]:
                    json = true;
                    rest = rest[1..];
                    break;
                case ["--record", ..]:
                    record = true;
                    rest = rest[1..];
                    break;
                case ["--baselines", var file, ..]:
                    baselineFile = file;
                    theDefaultBaselineFile = false;
                    rest = rest[2..];
                    break;

                // A word starting with '-' in the commit's place is a missing commit and not a commit-ish:
                // git's own revisions never start with one.
                case ["--against", var commitish, ..] when !commitish.StartsWith('-'):
                    against = commitish;
                    rest = rest[2..];
                    break;
                default:
                    return null;
            }
        }

        return new BenchOptions(suite, baselineFile, theDefaultBaselineFile, json, record, against);
    }
}
