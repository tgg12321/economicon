// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What bounds a copy of a screen: how many widgets one answer holds, where a caller starts it, and how the
/// caller learns where the next copy starts. An answer that held a whole screen would bury an agent in a
/// screen it did not ask for, and one that reported no total would leave it unable to tell a short answer
/// from a whole one.
/// </summary>
[TestFixture]
internal sealed class ScreenCopyPagingTests
{
    private const int Screen = 200;
    private const int Widgets = ScreenCopy.DefaultLimit + 50;

    private WidgetTree _tree = null!;
    private ScreenCopy _copy = null!;

    [SetUp]
    public void BuildAScreenPastTheDefaultLimit()
    {
        _tree = new WidgetTree();
        var row = _tree.KindFor(WidgetTree.Row);
        for (var widget = 1; widget < Widgets; widget++)
        {
            _tree.Add(WidgetTree.Root, row, default);
        }

        _tree.LayOut(Screen, Screen);
        _copy = new ScreenCopy();
    }

    [Test]
    public void Take_AScreenPastTheDefaultLimit_HoldsTheLimitAndSaysMoreFollow()
    {
        _copy.Take(_tree, frame: 1);

        Assert.Multiple(() =>
        {
            Assert.That(_copy.Count, Is.EqualTo(ScreenCopy.DefaultLimit));
            Assert.That(_copy.Limit, Is.EqualTo(ScreenCopy.DefaultLimit));
            Assert.That(_copy.Total, Is.EqualTo(Widgets));
            Assert.That(_copy.From, Is.Zero);
            Assert.That(_copy.Next, Is.EqualTo(ScreenCopy.DefaultLimit));
        });
    }

    [Test]
    public void Take_TheLastPageOfAScreen_SaysNoMoreFollow()
    {
        _copy.Take(_tree, frame: 1, from: ScreenCopy.DefaultLimit);

        Assert.Multiple(() =>
        {
            Assert.That(_copy.Count, Is.EqualTo(Widgets - ScreenCopy.DefaultLimit));
            Assert.That(_copy.From, Is.EqualTo(ScreenCopy.DefaultLimit));
            Assert.That(_copy.Total, Is.EqualTo(Widgets));
            Assert.That(_copy.Next, Is.Null);
        });
    }

    [Test]
    public void Take_AStartingWidget_HoldsTheWidgetsFromThere()
    {
        _copy.Take(_tree, frame: 1, from: 3, limit: 2);

        Assert.Multiple(() =>
        {
            Assert.That(_copy.Count, Is.EqualTo(2));
            Assert.That(_copy.IdOf(0).ToString(), Is.EqualTo(_tree.IdOf(3)));
            Assert.That(_copy.IdOf(1).ToString(), Is.EqualTo(_tree.IdOf(4)));
        });
    }

    [Test]
    public void Take_AStartingWidgetPastTheScreen_IsEmptyAndStillReportsTheTotal()
    {
        _copy.Take(_tree, frame: 1, from: Widgets);

        Assert.Multiple(() =>
        {
            Assert.That(_copy.Count, Is.Zero);
            Assert.That(_copy.Total, Is.EqualTo(Widgets));
            Assert.That(_copy.Next, Is.Null);
        });
    }

    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(ScreenCopy.LargestLimit + 1)]
    public void Take_ALimitOutsideWhatOneCopyHolds_IsRefusedWithTheRange(int limit)
    {
        var refusal = Assert.Throws<ArgumentOutOfRangeException>(
            () => _copy.Take(_tree, frame: 1, from: 0, limit));

        Assert.That(
            refusal!.Message,
            Does.Contain($"{limit}").And.Contain("1").And.Contain($"{ScreenCopy.LargestLimit}"));
    }

    [Test]
    public void IdOf_AWidgetPastWhatThisCopyHolds_IsRefused()
    {
        _copy.Take(_tree, frame: 1, from: 0, limit: 2);

        Assert.Throws<ArgumentOutOfRangeException>(() => _copy.IdOf(2).ToString());
    }

    [Test]
    public void ParentOf_AWidgetWhoseChildrenArePastThePage_IsStillTheScreensOwnWidgetNumber()
    {
        _copy.Take(_tree, frame: 1, from: 0, limit: 2);

        Assert.Multiple(() =>
        {
            Assert.That(_copy.FirstChildOf(0), Is.EqualTo(1));
            Assert.That(_copy.ChildCountOf(0), Is.EqualTo(Widgets - 1));
            Assert.That(_copy.ParentOf(1), Is.EqualTo(WidgetTree.Root));
        });
    }
}
