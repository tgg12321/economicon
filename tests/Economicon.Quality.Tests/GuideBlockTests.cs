// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The guide test's own harness, held to what it must refuse. The guide is the one source of its code
/// (work/m7-new-game-guide/progress.md, T5): every fenced block of docs/guide is applied to a created game
/// and built, so a block that says nothing about where it goes, a change whose context the file does not
/// hold, or a block the file and the guide disagree on has to fail loudly rather than quietly do nothing.
/// These are the harness's own tests; GuideTests follows the real guide.
/// </summary>
public class GuideBlockTests
{
    private const string Page = "9-fixture.md";

    private static readonly string[] AFileThenARun = ["3 File src/Game/A.cs", "9 Run "];

    private static readonly string[] OneMatch = ["matches a.txt"];

    private static readonly string[] OneAside = ["aside"];

    [Test]
    public void ABlock_WithNoDirective_IsRefusedWithItsPageAndLine()
    {
        var fault = Assert.Throws<GuideFault>(() => GuideBlock.AllIn(Page, "intro\n\n```csharp\nvar a = 1;\n```\n"));

        Assert.That(fault!.Message, Does.Contain("9-fixture.md:3").And.Contain("no directive"));
    }

    [Test]
    public void ABlock_WithADirectiveTheHarnessDoesNotKnow_IsRefused()
    {
        var fault = Assert.Throws<GuideFault>(
            () => GuideBlock.AllIn(Page, "```csharp fiile=src/Game/A.cs\nvar a = 1;\n```\n"));

        Assert.That(fault!.Message, Does.Contain("fiile").And.Contain("9-fixture.md:1"));
    }

    [Test]
    public void ABlock_ThatNamesNoFileWhereItsDirectiveNeedsOne_IsRefused()
    {
        var fault = Assert.Throws<GuideFault>(() => GuideBlock.AllIn(Page, "```csharp file\nvar a = 1;\n```\n"));

        Assert.That(fault!.Message, Does.Contain("file").And.Contain("names no file"));
    }

    [Test]
    public void ABlock_ThatNamesAFileWhereItsDirectiveTakesNone_IsRefused()
    {
        var fault = Assert.Throws<GuideFault>(() => GuideBlock.AllIn(Page, "```pwsh run=here\ngit status\n```\n"));

        Assert.That(fault!.Message, Does.Contain("run").And.Contain("names a file"));
    }

    [Test]
    public void ABlock_OpenedAndNeverClosed_IsRefused()
    {
        var fault = Assert.Throws<GuideFault>(() => GuideBlock.AllIn(Page, "```csharp aside\nvar a = 1;\n"));

        Assert.That(fault!.Message, Does.Contain("never closed"));
    }

    [Test]
    public void TheBlocksOfAPage_AreReadInTheOrderTheyStandWithTheirDirectivesAndPaths()
    {
        var blocks = GuideBlock.AllIn(
            Page,
            "# Step\n\n```csharp file=src/Game/A.cs\nvar a = 1;\n```\n\nthen\n\n```pwsh run\ndotnet build\n```\n");

        Assert.That(
            blocks.Select(block => $"{block.Line} {block.Directive} {block.Path}"),
            Is.EqualTo(AFileThenARun));
    }

    [Test]
    public async Task AWholeFileBlock_IsWrittenAtThePathItNames()
    {
        using var folder = ScratchFolder.Create();
        var walk = new GuideWalk(folder.Root);

        await walk.FollowAsync(GuideBlock.AllIn(Page, "```csharp file=src/Game/A.cs\nvar a = 1;\n```\n"));

        Assert.That(File.ReadAllText(folder.PathOf("src/Game/A.cs")), Is.EqualTo("var a = 1;\n"));
    }

    [Test]
    public async Task AChangeBlock_PutsItsAddedLinesWhereItsContextMatches()
    {
        using var folder = ScratchFolder.Create();
        folder.Write("a.txt", "one\ntwo\nthree\n");
        var walk = new GuideWalk(folder.Root);

        await walk.FollowAsync(GuideBlock.AllIn(Page, "```text change=a.txt\n two\n+two and a half\n```\n"));

        Assert.That(File.ReadAllText(folder.PathOf("a.txt")), Is.EqualTo("one\ntwo\ntwo and a half\nthree\n"));
    }

    [Test]
    public async Task AChangeBlock_TakesAwayTheLinesItMarksWithAMinus()
    {
        using var folder = ScratchFolder.Create();
        folder.Write("a.txt", "one\ntwo\nthree\n");
        var walk = new GuideWalk(folder.Root);

        await walk.FollowAsync(GuideBlock.AllIn(Page, "```text change=a.txt\n one\n-two\n+second\n```\n"));

        Assert.That(File.ReadAllText(folder.PathOf("a.txt")), Is.EqualTo("one\nsecond\nthree\n"));
    }

    [Test]
    public async Task AChangeBlock_WhoseContextTheFileDoesNotHold_IsRefusedNamingThePageAndTheFile()
    {
        using var folder = ScratchFolder.Create();
        folder.Write("a.txt", "one\ntwo\n");
        var walk = new GuideWalk(folder.Root);

        var fault = await Assert.ThrowsAsync<GuideFault>(
            () => walk.FollowAsync(GuideBlock.AllIn(Page, "```text change=a.txt\n ten\n+eleven\n```\n")));

        Assert.That(fault!.Message, Does.Contain("9-fixture.md:1").And.Contain("a.txt").And.Contain("no place"));
    }

    [Test]
    public async Task AChangeBlock_WhoseContextTheFileHoldsTwice_IsRefused()
    {
        using var folder = ScratchFolder.Create();
        folder.Write("a.txt", "one\ntwo\none\n");
        var walk = new GuideWalk(folder.Root);

        var fault = await Assert.ThrowsAsync<GuideFault>(
            () => walk.FollowAsync(GuideBlock.AllIn(Page, "```text change=a.txt\n one\n+first\n```\n")));

        Assert.That(fault!.Message, Does.Contain("twice").Or.Contain("more than one place"));
    }

    [Test]
    public async Task AChangeBlock_WithNoLineOfContext_IsRefused()
    {
        using var folder = ScratchFolder.Create();
        folder.Write("a.txt", "one\n");
        var walk = new GuideWalk(folder.Root);

        var fault = await Assert.ThrowsAsync<GuideFault>(
            () => walk.FollowAsync(GuideBlock.AllIn(Page, "```text change=a.txt\n+two\n```\n")));

        Assert.That(fault!.Message, Does.Contain("context"));
    }

    [Test]
    public async Task AChangeBlock_WhoseLinesCarryNoMark_IsRefused()
    {
        using var folder = ScratchFolder.Create();
        folder.Write("a.txt", "one\n");
        var walk = new GuideWalk(folder.Root);

        var fault = await Assert.ThrowsAsync<GuideFault>(
            () => walk.FollowAsync(GuideBlock.AllIn(Page, "```text change=a.txt\none\n+two\n```\n")));

        Assert.That(fault!.Message, Does.Contain("' ', '+' or '-'"));
    }

    [Test]
    public async Task AMatchesBlock_OverAFileTheGuideAndTheSourceAgreeOn_ChangesNothing()
    {
        using var folder = ScratchFolder.Create();
        folder.Write("a.txt", "one\ntwo\n");
        var walk = new GuideWalk(folder.Root);

        var did = await walk.FollowAsync(GuideBlock.AllIn(Page, "```text matches=a.txt\none\ntwo\n```\n"));

        Assert.Multiple(() =>
        {
            Assert.That(did, Is.EqualTo(OneMatch));
            Assert.That(File.ReadAllText(folder.PathOf("a.txt")), Is.EqualTo("one\ntwo\n"));
        });
    }

    /// <summary>
    /// The second thing the harness has to catch (goal T5): a guide that shows a file the created game does
    /// not really hold is a guide a reader cannot follow, and nothing about it fails to compile.
    /// </summary>
    [Test]
    public async Task AMatchesBlock_OverAFileTheGuideAndTheSourceDisagreeOn_IsRefusedNamingBoth()
    {
        using var folder = ScratchFolder.Create();
        folder.Write("a.txt", "one\nTWO\n");
        var walk = new GuideWalk(folder.Root);

        var fault = await Assert.ThrowsAsync<GuideFault>(
            () => walk.FollowAsync(GuideBlock.AllIn(Page, "```text matches=a.txt\none\ntwo\n```\n")));

        Assert.That(
            fault!.Message,
            Does.Contain("9-fixture.md:1").And.Contain("a.txt").And.Contain("two").And.Contain("TWO"));
    }

    [Test]
    public async Task APrintsBlock_WithNothingRunBeforeIt_IsRefused()
    {
        using var folder = ScratchFolder.Create();
        var walk = new GuideWalk(folder.Root);

        var fault = await Assert.ThrowsAsync<GuideFault>(
            () => walk.FollowAsync(GuideBlock.AllIn(Page, "```json prints\n{\"ticks\":10}\n```\n")));

        Assert.That(fault!.Message, Does.Contain("nothing has been run"));
    }

    [Test]
    public async Task ARunBlock_ThatStepsOutOfTheFolderTheGuideWasGiven_IsRefused()
    {
        using var folder = ScratchFolder.Create();
        var walk = new GuideWalk(folder.Root);

        var fault = await Assert.ThrowsAsync<GuideFault>(
            () => walk.FollowAsync(GuideBlock.AllIn(Page, "```pwsh run\ncd ..\n```\n")));

        Assert.That(fault!.Message, Does.Contain("outside"));
    }

    [Test]
    public async Task ARunBlock_ThatNamesEconWithNoEconToRun_IsRefused()
    {
        using var folder = ScratchFolder.Create();
        var walk = new GuideWalk(folder.Root);

        var fault = await Assert.ThrowsAsync<GuideFault>(
            () => walk.FollowAsync(GuideBlock.AllIn(Page, "```pwsh run\necon new-game my-game\n```\n")));

        Assert.That(fault!.Message, Does.Contain("econ"));
    }

    [Test]
    public async Task ARunBlocksCd_MovesTheFolderEveryBlockAfterItWorksIn()
    {
        using var folder = ScratchFolder.Create();
        var walk = new GuideWalk(folder.Root);

        await walk.FollowAsync(
            GuideBlock.AllIn(Page, "```csharp file=below/a.cs\nvar a = 1;\n```\n\n```pwsh run\ncd below\n```\n"));

        Assert.That(walk.At, Is.EqualTo(Path.Combine(folder.Root, "below")));
    }

    [Test]
    public async Task AnAsideBlock_IsReadAndNothingIsDoneWithIt()
    {
        using var folder = ScratchFolder.Create();
        var walk = new GuideWalk(folder.Root);

        var did = await walk.FollowAsync(GuideBlock.AllIn(Page, "```text aside\nnot code at all\n```\n"));

        Assert.Multiple(() =>
        {
            Assert.That(did, Is.EqualTo(OneAside));
            Assert.That(Directory.GetFileSystemEntries(folder.Root), Is.Empty);
        });
    }
}
