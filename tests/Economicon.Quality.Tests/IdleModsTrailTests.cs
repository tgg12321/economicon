// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The idle-mods job's own script (<c>.github/idle-mods-trail.ps1</c>), held to the layout the mod is
/// actually built and installed in. The job builds the mod the way a modder does and is the goal's proof that
/// both mods run together on every machine, so the ways it could stop being able to pass at all are checked
/// here rather than left to one CI run to show (work/m7-idle-mods/goal.md, *Done when*, "Together").
/// </summary>
public class IdleModsTrailTests
{
    private static string TheScript =>
        File.ReadAllText(Path.Combine(Worktree.Root, ".github", "idle-mods-trail.ps1"));

    // The bug this catches, and the one that got past review once already: the mod's pack moves to another
    // of its projects and the script keeps building the project it used to be in, where the kit lays out no
    // pack at all. The script then throws on every machine, and the comparison it feeds has nothing to
    // compare, which is a goal item that cannot pass anywhere - and nothing but a CI run would have said so.
    [Test]
    public void TrailScript_InstallsBothCommittedFolders_AndReadsThePackFromTheProjectThatLaysItOut()
    {
        var script = TheScript;

        Assert.Multiple(() =>
        {
            Assert.That(script, Does.Contain($"'{IdleGameCodeModLayout.ModFolder}'"), "the ticked half's folder");
            Assert.That(script, Does.Contain($"'{IdleGameCodeModLayout.ScreensFolder}'"), "the drawing half's folder");
            Assert.That(script, Does.Contain($"'{IdleGameCodeModLayout.ModProject}'"), "the project a modder builds");
            Assert.That(
                script,
                Does.Contain(IdleGameCodeModLayout.PackBuiltIn("$Configuration")),
                "the pack that project's build lays out");
            Assert.That(script, Does.Contain($"'{IdleGameCodeModLayout.TrailLine}'"), "the line the trail carries");
        });
    }
}
