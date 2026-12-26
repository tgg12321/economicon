// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The idle-mods job's own script (<c>.github/idle-mods-trail.ps1</c>), held to what its run needs: the mod
/// built the way a modder builds it, the three packs installed where the shipped scenario's own relative paths
/// resolve, and the line the comparing job requires by name. The job is the goal's proof that both mods run
/// together on every machine, so the ways it could stop being able to pass at all are checked here rather
/// than left to one CI run to show (work/m7-idle-mods/goal.md, <i>Done when</i>, "Together"). How the mod
/// itself is built is in <see cref="IdleCodeModStepsTests"/>, because every job that needs it builds it
/// through one script.
/// </summary>
public class IdleModsTrailTests
{
    private static string TheScript =>
        File.ReadAllText(Path.Combine(Worktree.Root, ".github", "idle-mods-trail.ps1"));

    /// <summary>
    /// The run's three packs installed side by side under the folder names the scenario resolves against, and
    /// the trail line the comparing job requires. The bug this catches: the install folders drifting from the
    /// paths the committed scenario names, which makes the run fail on every machine at once and leaves the
    /// comparison it feeds with nothing to compare.
    /// </summary>
    [Test]
    public void TrailScript_InstallsTheGameAndBothMods_AndWritesTheLineTheComparisonRequires()
    {
        var script = TheScript;

        Assert.Multiple(() =>
        {
            Assert.That(script, Does.Contain("'IdleGame/pack'"), "the game's own pack");
            Assert.That(
                script,
                Does.Contain($"'{InstalledSampleMods.DataModFolder}/pack'"),
                "the data mod's, under the folder it is committed in");
            Assert.That(
                script,
                Does.Contain("idle-code-mod.ps1"),
                "the C# mod, built and installed by the one script every job builds it through");
            Assert.That(
                script,
                Does.Contain($"'{IdleGameCodeModLayout.ModFolder}'"),
                "under the folder the shipped scenario sits in");
            Assert.That(script, Does.Contain($"'{IdleGameCodeModLayout.TrailLine}'"), "the line the trail carries");
        });
    }
}
