// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The guide, followed. Every fenced block of every numbered page of <c>docs/guide</c> is applied to a game
/// created beside a copy of this engine, in the order a reader comes to them, and every command the guide
/// tells the reader to run is run: so the guide's code is the code that compiles, its numbers are the numbers
/// the game prints, and a step that stopped working turns this test red with the page and line to fix
/// (work/m7-new-game-guide/goal.md, <i>The guide is run</i>).
/// </summary>
[Category("Slow")]
public class GuideTests
{
    /// <summary>The folder name a created game's build props walk up for.</summary>
    private const string TheEnginesFolderName = "economicon";

    /// <summary>
    /// How long one command of the guide may take. The longest is the game's own gate, which builds the
    /// engine's simulation half and its host in Release and runs the game's tests; ten minutes means
    /// something is stuck.
    /// </summary>
    private static readonly TimeSpan CommandTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(10));

    // econ.dll is beside these tests because this project references Economicon.Cli, so the `econ` of the
    // guide is the one this solution build produced (EconProcessTests).
    private static readonly string Econ = Path.Combine(AppContext.BaseDirectory, "econ.dll");

    [Test]
    public async Task EveryPageOfTheGuide_FollowedInOrderFromAnEmptyFolder_BuildsAndPlaysTheGameItDescribes()
    {
        using var engine = await RepoCopy.CreateFilesOnlyAsync();
        using var beside = ScratchFolder.CreateOutsideTheRepository();
        string? asTheGameLooksForIt = null;
        try
        {
            // The engine under the name a created game walks up for, so the guide's own commands find it the
            // way a reader's folder does and nothing stands in for the game's build props.
            asTheGameLooksForIt = await LinkedFolder.AtAsync(
                Path.Combine(beside.Root, TheEnginesFolderName), engine.Root);
            var walk = new GuideWalk(beside.Root, Econ, CommandTimeout);

            var followed = await walk.FollowAsync(GuidePages.Blocks());

            // The whole walk, so whoever runs this test with its output turned on reads every step the guide
            // really took rather than only what the assertions below look for.
            await TestContext.Out.WriteLineAsync(string.Join(Environment.NewLine, followed));
            Assert.Multiple(() =>
            {
                Assert.That(
                    walk.At,
                    Is.EqualTo(Path.Combine(beside.Root, "my-game")),
                    "the guide left the reader somewhere other than the game it made.");
                Assert.That(
                    followed.Where(step => step.StartsWith("run ", StringComparison.Ordinal)).ToArray(),
                    Is.Not.Empty,
                    "the guide told the reader to run nothing at all.");
                Assert.That(
                    Path.Combine(walk.At, "Game.slnx"),
                    Does.Exist,
                    "the guide's first command did not leave a game behind.");
                Assert.That(
                    Path.Combine(walk.At, "screen.png"),
                    Does.Exist,
                    "the guide's picture of the screen was never drawn.");

                // The save step: the guide writes a save, then starts the game again over that file, and its
                // own 'prints' block holds the second run to the tick and the counts the save was taken at.
                Assert.That(
                    Path.Combine(walk.At, "game.save"),
                    Does.Exist,
                    "the guide's save step wrote no save.");
                Assert.That(
                    followed,
                    Has.Some.Contains("--load game.save"),
                    "the guide never started the game again over the save it had just written.");

                // The mod step: a pack beside the game, and a run of the game over it.
                Assert.That(
                    Path.Combine(walk.At, "mods", "more-boosts", "pack.json"),
                    Does.Exist,
                    "the guide's last step added no mod beside the game.");
                Assert.That(
                    followed,
                    Has.Some.Contains("--mods mods"),
                    "the guide never ran the game over the mod it added.");
                Assert.That(
                    Path.Combine(walk.At, "with-the-mod.png"),
                    Does.Exist,
                    "the guide drew no picture of the game with the mod in it.");
            });
        }
        finally
        {
            LinkedFolder.Delete(asTheGameLooksForIt);
        }
    }
}
