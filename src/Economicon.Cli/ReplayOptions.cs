// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Cli;

/// <summary>
/// What <c>econ replay</c> was told: the replay file, the packs the recorded run's world read, how many
/// threads the played-back world's systems may split their work across, and whether to answer in JSON. The
/// thread count is the host's and is not in the replay, so a recording plays back on any count; giving it on
/// the command line is what shows that.
/// </summary>
internal sealed class ReplayOptions
{
    /// <summary>The replay file, or empty where the command line named none.</summary>
    public string ReplayFile { get; private set; } = "";

    /// <summary>
    /// Where each pack of the content the recorded run's world read lies, in the order they were named. A
    /// replay holds how many defs its run read and never the defs themselves, so a playback of a run over
    /// packs is given them here or refused.
    /// </summary>
    public ImmutableArray<string> Packs { get; private set; } = [];

    /// <summary>The thread count the command line gave, or null where the host's default decides.</summary>
    public int? JobThreads { get; private set; }

    /// <summary>Whether to answer in JSON instead of as text.</summary>
    public bool AnswersInJson { get; private set; }

    /// <summary>
    /// Takes the option at the front of <paramref name="rest"/> and answers how many words of it that took,
    /// or 0 where the front of it is no option of this verb and none was taken.
    /// </summary>
    public int Take(ReadOnlySpan<string> rest)
    {
        switch (rest)
        {
            case ["--json", ..]:
                AnswersInJson = true;
                return 1;
            case ["--threads", var count, ..] when Program.IsAThreadCount(count, out var told):
                JobThreads = told;
                return 2;
            case ["--pack", var folder, ..] when !folder.StartsWith("--", StringComparison.Ordinal):
                Packs = Packs.Add(folder);
                return 2;
            case [var named, ..] when !named.StartsWith('-') && ReplayFile.Length == 0:
                ReplayFile = named;
                return 1;
            default:
                return 0;
        }
    }
}
