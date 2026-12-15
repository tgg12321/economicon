// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>What one command line of <c>bench</c> asked for, read from the words after the verb.</summary>
internal readonly record struct BenchOptions(
    string Suite,
    string BaselineFilePath,
    bool TheDefaultBaselineFile,
    bool Json,
    bool Record,
    string? Against,
    string? Pictures)
{
    /// <summary>The file the baselines are read from when <c>--baselines</c> names none.</summary>
    internal static readonly string DefaultBaselineFile = Path.Combine("benchmarks", "baselines.jsonl");

    /// <summary>
    /// What the options after the suite asked for, or none when one of them is not an option of this verb.
    /// </summary>
    internal static BenchOptions? Of(string suite, string[] afterTheSuite)
    {
        var json = false;
        var record = false;
        string? against = null;
        string? pictures = null;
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

                // A word starting with '-' where a folder or a commit-ish belongs is the option missing its
                // value and not a value: neither a folder a run writes into nor a git revision starts with one.
                case ["--pictures", var folder, ..] when !folder.StartsWith('-'):
                    pictures = folder;
                    rest = rest[2..];
                    break;
                case ["--against", var commitish, ..] when !commitish.StartsWith('-'):
                    against = commitish;
                    rest = rest[2..];
                    break;

                default:
                    return null;
            }
        }

        return new BenchOptions(suite, baselineFile, theDefaultBaselineFile, json, record, against, pictures);
    }
}
