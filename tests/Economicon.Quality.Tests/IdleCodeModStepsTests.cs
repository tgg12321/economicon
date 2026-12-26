// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The one script every job builds the idle game's C# mod through (<c>.github/idle-code-mod.ps1</c>), held to
/// the layout the mod is actually built and installed in, and held to by the two scripts that call it. The mod
/// is built from the kit alone, so the ways that could stop being possible at all are checked here rather
/// than left to one CI run to show.
/// </summary>
public class IdleCodeModStepsTests
{
    private const string BuildScript = "idle-code-mod.ps1";

    /// <summary>The two scripts that need the mod as a player would have it.</summary>
    private const string TrailScript = "idle-mods-trail.ps1";
    private const string ReleaseScript = "release-mods.ps1";

    // The bug this catches, and the one that got past review once already: the mod's pack moves to another
    // of its projects and the script keeps building the project it used to be in, where the kit lays out no
    // pack at all. Every job that needs the mod then throws on every machine, and nothing but a CI run would
    // have said so.
    [Test]
    public void BuildScript_BuildsTheProjectThatLaysThePackOut_AndInstallsBothOfTheModsPacks()
    {
        var script = Text(BuildScript);

        Assert.Multiple(() =>
        {
            Assert.That(script, Does.Contain($"'{IdleGameCodeModLayout.ModFolder}'"), "the ticked half's folder");
            Assert.That(script, Does.Contain($"'{IdleGameCodeModLayout.ScreensFolder}'"), "the drawing half's folder");
            Assert.That(script, Does.Contain($"'{IdleGameCodeModLayout.ModProject}'"), "the project a modder builds");
            Assert.That(
                script,
                Does.Contain(IdleGameCodeModLayout.PackBuiltIn("$Configuration")),
                "the pack that project's build lays out");
            Assert.That(script, Does.Contain("$modFolder/screens"), "the mod's second pack, which no build lays out");
        });
    }

    /// <summary>
    /// Neither caller builds the mod itself: a second copy of the restore settings, the folder names and the
    /// build would go stale the first time one of them changed, and a job building the mod its own way is a
    /// job proving something about a mod no player has.
    /// </summary>
    [TestCase(TrailScript)]
    [TestCase(ReleaseScript)]
    public void TheScriptsThatNeedTheMod_BuildItThroughThatOneScript(string script)
    {
        var text = Text(script);

        Assert.Multiple(() =>
        {
            Assert.That(text, Does.Contain(BuildScript), "the mod is built by the one script that builds it");
            Assert.That(text, Does.Not.Contain("NuGet.config"), "and restored by that script's settings");
            Assert.That(text, Does.Not.Contain("Economicon.slnx"), "and never packs the packages itself");
        });
    }

    private static string Text(string script) =>
        File.ReadAllText(Path.Combine(Worktree.Root, ".github", script));
}
