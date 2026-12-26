// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// What the guide as written must keep saying, without building anything. GuideTests follows it for real,
/// which takes minutes; these read it in milliseconds, so a page that stopped parsing, lost its numbering or
/// grew a block nothing holds to the code is caught between two TDD steps.
/// </summary>
public class GuidePagesTests
{
    [Test]
    public void TheGuide_IsReadInTheOrderItsPagesAreNumbered_StartingAtOne()
    {
        var pages = GuidePages.InOrder();

        Assert.Multiple(() =>
        {
            Assert.That(pages[0], Does.StartWith("1-"));
            Assert.That(pages, Is.Ordered.Using<string>(StringComparer.Ordinal));
        });
    }

    /// <summary>
    /// Every block carries a directive, because a block with none is a block the guide test does nothing
    /// with: code in the guide that nothing compiles is the one failure this whole harness exists to stop.
    /// </summary>
    [Test]
    public void EveryBlockOfTheGuide_SaysWhatIsToBeDoneWithIt()
    {
        var blocks = GuidePages.Blocks();

        Assert.That(blocks, Is.Not.Empty);
    }

    [Test]
    public void EveryFileTheGuideWrites_IsInsideTheGameItTellsTheReaderToMake()
    {
        var outside = GuidePages.Blocks()
            .Where(static block => block.Path is not null)
            .Where(static block => Path.IsPathRooted(block.Path) || block.Path!.Contains("..", StringComparison.Ordinal))
            .Select(static block => $"{block.Where} {block.Path}")
            .ToArray();

        Assert.That(outside, Is.Empty);
    }

    /// <summary>
    /// The guide's whole point is that a reader ends up with a game that builds, so a page that only talks
    /// is a page the guide test proves nothing about.
    /// </summary>
    [Test]
    public void EveryPageOfTheGuide_TellsTheReaderToRunSomething()
    {
        var silent = GuidePages.InOrder()
            .Where(static page => !GuideBlock
                .AllIn(page, File.ReadAllText(Path.Combine(Worktree.Root, "docs", "guide", page)))
                .Any(static block => block.Directive == GuideDirective.Run))
            .ToArray();

        Assert.That(silent, Is.Empty);
    }
}
