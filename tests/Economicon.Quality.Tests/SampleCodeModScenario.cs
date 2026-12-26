// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Quality.Tests;

/// <summary>
/// The scenario the sample mod is run by: the engine's def types, the sample base pack's module and the
/// mod's own, over the pack folders it is given. The file is written beside the pack the mod's build laid
/// out rather than committed (work/m6-sample-mod/questions.md, A2), and every fixture that runs the mod
/// writes it through here, so the run they describe is one run.
/// </summary>
internal static class SampleCodeModScenario
{
    /// <summary>
    /// The sample base pack as it sits in the checkout, as a path a scenario file written anywhere can name.
    /// </summary>
    public static string TheBasePack { get; } = Path.Combine(Worktree.Root, "samples/SampleBasePack/pack");

    /// <summary>
    /// Writes the scenario of <paramref name="run"/> in <paramref name="folder"/> and answers its path. The
    /// pack paths are rooted, which a scenario file leaves as it is
    /// (<c>src/Economicon.Cli/ScenarioFile.cs</c>), and written with forward slashes, which Windows reads as
    /// well as JSON does. A checkpoint every tick, so the report carries the hash of every tick the run ran:
    /// that trail is what two runs of one scenario are compared by.
    /// </summary>
    public static string WrittenIn(ScratchFolder folder, string run, int ticks, IReadOnlyList<string> packs)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(packs);

        return folder.Write(
            "tally-" + run + ".json",
            FormattableString.Invariant($$"""
                {
                  "formatVersion": 3,
                  "name": "sample:code-mod",
                  "modules": [
                    { "id": "engine:defs", "version": "1.0.0" },
                    { "id": "sample:base", "version": "1.0.0" },
                    { "id": "sample.code:tally", "version": "1.0.0" }
                  ],
                  "packs": [{{Quoted(packs)}}],
                  "seed": 1,
                  "ticks": {{ticks}},
                  "settings": { "checkpointInterval": 1 }
                }
                """));
    }

    private static string Quoted(IReadOnlyList<string> packs) =>
        string.Join(", ", packs.Select(pack => '"' + pack.Replace('\\', '/') + '"'));
}
