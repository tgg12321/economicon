// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The repository a created game is, rather than the code in it: the gate it runs, the CI that runs that
/// gate against a pinned engine, the agent instructions that point at the engine's shared guidance, the
/// licence note and the ignore file. <c>NewGameCommandTests</c> holds the whole manifest; these tests are
/// about what each of those files has to say.
/// </summary>
public class NewGameRepositoryTests
{
    /// <summary>The engine's own gate, which the game's check script has to forward to rather than copy.</summary>
    private const string TheEnginesGate = "economicon' 'scripts' 'check.ps1";

    private static NewGameFolder ACreatedGame()
    {
        var folder = NewGameFolder.Create();
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Program.Run(["new-game", folder.Game], output, error);
        Assert.That(exitCode, Is.Zero, error.ToString());
        return folder;
    }

    // The gate is the engine's, not a copy of it: a check the engine gains has to reach every game built on
    // it, and a copy would drift the day the engine's own gate changes.
    [Test]
    public void TheCheckScriptItWrites_ForwardsToTheEnginesOwnGate_AndRunsNoGateOfItsOwn()
    {
        using var game = ACreatedGame();

        var script = game.Text("scripts/check.ps1");

        Assert.Multiple(() =>
        {
            Assert.That(script, Does.Contain(TheEnginesGate));
            Assert.That(script, Does.Contain("@args"), "the game's own options never reach the engine's gate.");

            // A copy of the gate would run the build and the tests itself; a forward does neither.
            Assert.That(script, Does.Not.Contain("dotnet build").And.Not.Contain("dotnet test"));
        });
    }

    // Both checkouts, side by side under the names the game's own build props walk up for, and the engine at
    // the commit engine-version.txt pins: a game whose CI took the engine's newest would go red the day the
    // engine changed, for a change nobody in the game made.
    [Test]
    public void TheWorkflowItWrites_ChecksOutTheGameAndTheEngine_AtTheCommitThePinnedFileHolds()
    {
        using var game = ACreatedGame();

        var workflow = game.Text(".github/workflows/check.yml");

        Assert.Multiple(() =>
        {
            Assert.That(workflow, Does.Contain("path: game"), "the workflow checks the game out nowhere.");
            Assert.That(
                workflow, Does.Contain("path: economicon"), "the workflow checks no engine out beside the game.");
            Assert.That(
                workflow,
                Does.Contain("engine-version.txt"),
                "the workflow does not read the engine commit out of the file that holds it.");
            Assert.That(
                workflow,
                Does.Contain("ref: ${{ steps.engine.outputs.ref }}"),
                "the engine is checked out at something other than the commit the workflow chose.");
            Assert.That(
                workflow,
                Does.Contain("scripts/check.ps1 -Full"),
                "the workflow runs something other than the game's full gate.");
        });
    }

    // One copy of the workflow, which the engine improves: the guidance is imported, never pasted in.
    [Test]
    public void TheAgentInstructionsItWrites_ImportTheEnginesSharedGuidance_RatherThanCopyingIt()
    {
        using var game = ACreatedGame();

        var instructions = game.Text("CLAUDE.md");

        Assert.Multiple(() =>
        {
            Assert.That(instructions, Does.Contain("@../economicon/docs/agents/workflow.md"));
            Assert.That(instructions, Does.Contain("@../economicon/.claude/rules/determinism.md"));
            Assert.That(instructions, Does.Contain("scripts/check.ps1"), "an agent is told no way to check its work.");

            // A heading of the engine's own workflow document, which a copy would bring with it.
            Assert.That(
                instructions,
                Does.Not.Contain("## Stop for the owner"),
                "the engine's agent guidance was copied into the game instead of imported.");
        });
    }

    // What the engine's licence asks of a game built on it, which its author has to know before they give the
    // game to anybody: the licence by name, the source it asks for, and the network clause that is the part
    // an ordinary copyleft licence does not have.
    [Test]
    public void TheLicenceNoteItWrites_NamesTheEnginesLicence_AndWhatItAsksOfAGameBuiltOnIt()
    {
        using var game = ACreatedGame();

        var note = game.Text("LICENSE-NOTE.md");

        Assert.Multiple(() =>
        {
            Assert.That(note, Does.Contain("AGPL-3.0-only"));
            Assert.That(note, Does.Contain("Affero"));
            Assert.That(note, Does.Contain("source").IgnoreCase);
            Assert.That(note, Does.Contain("network").IgnoreCase);
        });
    }

    [TestCase("[Oo]bj/", Description = "build output")]
    [TestCase("[Bb]in/", Description = "build output")]
    [TestCase("TestResults/", Description = "test results")]
    [TestCase(".claude/settings.local.json", Description = "local settings that can switch the hooks off")]
    [TestCase("*.user", Description = "local build settings MSBuild imports unseen")]
    public void TheIgnoreFileItWrites_Covers(string line)
    {
        using var game = ACreatedGame();

        Assert.That(game.Text(".gitignore").Split('\n').Select(ignored => ignored.Trim()), Does.Contain(line));
    }

    // With no engine checkout beside it there is no commit to pin, and a game is written all the same: it is
    // checked against the engine's newest until its author pins a commit of their own.
    [Test]
    public void ThePinItWrites_WithNoEngineCheckoutBesideTheGame_IsTheEnginesNewest()
    {
        using var game = ACreatedGame();

        Assert.That(game.Text("engine-version.txt"), Is.EqualTo("main\n"));
    }

    // Slow because reading a commit runs git, which the fast tier starts no process for (BenchCommandTests).
    [Test]
    [Category("Slow")]
    public void ThePinItWrites_BesideAnEngineCheckout_IsTheCommitThatCheckoutIsAt()
    {
        using var folder = NewGameFolder.Create();
        var commit = folder.AnEngineCheckoutBeside();

        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Program.Run(["new-game", folder.Game], output, error);

        Assert.That(exitCode, Is.Zero, error.ToString());
        Assert.That(folder.Text("engine-version.txt"), Is.EqualTo(commit + "\n"));
    }
}
