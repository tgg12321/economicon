// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The ID a widget is named by inside its screen: the one a screen gives it when it is added, and, for a
/// widget added without one, the place in the tree the screen derives. An agent drives a screen by these
/// IDs, so an ID that names two widgets or that changes between two builds of the same screen would send a
/// click to the wrong widget.
/// </summary>
[TestFixture]
internal sealed class WidgetIdTests
{
    private const string Named = "buy";
    private WidgetTree _tree = null!;
    private int _row;
    private int _column;

    [SetUp]
    public void SetUp()
    {
        _tree = new WidgetTree();
        _row = _tree.KindFor(WidgetTree.Row);
        _column = _tree.KindFor(WidgetTree.Column);
    }

    [Test]
    public void IdOf_AWidgetAddedWithAnId_IsThatId()
    {
        var widget = _tree.Add(WidgetTree.Root, _row, default, id: Named);

        Assert.That(_tree.IdOf(widget), Is.EqualTo(Named));
    }

    [Test]
    public void Add_AnIdAnotherWidgetOfTheScreenHasAlready_IsRefusedNamingTheIdAndBothWidgets()
    {
        var first = _tree.Add(WidgetTree.Root, _row, default, id: Named);

        var refusal = Assert.Throws<ArgumentException>(
            () => _tree.Add(WidgetTree.Root, _row, default, id: Named));

        Assert.That(
            refusal!.Message,
            Does.Contain(Named).And.Contain($"{first}").And.Contain($"{first + 1}"));
    }

    [Test]
    public void Add_AnIdStartingWithTheMarkOfAPlaceInTheTree_IsRefused()
    {
        var refusal = Assert.Throws<ArgumentException>(
            () => _tree.Add(WidgetTree.Root, _row, default, id: "/0"));

        Assert.That(refusal!.Message, Does.Contain("/0"));
    }

    [TestCase("")]
    [TestCase("   ")]
    public void Add_ABlankId_IsRefused(string id) =>
        Assert.Throws<ArgumentException>(() => _tree.Add(WidgetTree.Root, _row, default, id: id));

    [Test]
    public void IdOf_AWidgetAddedWithoutAnId_IsWhichChildItIsOfEachWidgetDownFromTheRoot()
    {
        _tree.Add(WidgetTree.Root, _row, default);
        var second = _tree.Add(WidgetTree.Root, _row, default);
        var inside = _tree.Add(second, _column, default);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.IdOf(WidgetTree.Root), Is.EqualTo("/"));
            Assert.That(_tree.IdOf(second), Is.EqualTo("/1"));
            Assert.That(_tree.IdOf(inside), Is.EqualTo("/1/0"));
        });
    }

    [Test]
    public void IdOf_TheSameScreenBuiltTwice_IsTheSameId()
    {
        var before = IdsOfATwoDeepScreen(_tree);

        _tree.Clear();
        var after = IdsOfATwoDeepScreen(_tree);

        Assert.That(after, Is.EqualTo(before));
    }

    [Test]
    public void IdOf_AfterASiblingsStateChanged_IsTheSameId()
    {
        var text = new TextWidget("before", new FixedAdvanceFontFace(), pixelSize: 2);
        _tree.Add(WidgetTree.Root, _tree.KindFor(WidgetTree.Text), default, text);
        var beside = _tree.Add(WidgetTree.Root, _row, default);
        var before = _tree.IdOf(beside);

        text.Text = "after";

        Assert.That(_tree.IdOf(beside), Is.EqualTo(before));
    }

    [Test]
    public void WidgetOf_AnIdGivenWhenTheWidgetWasAdded_IsThatWidget()
    {
        _tree.Add(WidgetTree.Root, _row, default);
        var widget = _tree.Add(WidgetTree.Root, _row, default, id: Named);

        Assert.That(_tree.WidgetOf(Named), Is.EqualTo(widget));
    }

    [Test]
    public void WidgetOf_APlaceInTheTree_IsTheWidgetAtThatPlace()
    {
        _tree.Add(WidgetTree.Root, _row, default);
        var second = _tree.Add(WidgetTree.Root, _row, default);
        var inside = _tree.Add(second, _column, default);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.WidgetOf("/"), Is.EqualTo(WidgetTree.Root));
            Assert.That(_tree.WidgetOf("/1"), Is.EqualTo(second));
            Assert.That(_tree.WidgetOf("/1/0"), Is.EqualTo(inside));
        });
    }

    [TestCase("nobody", TestName = "WidgetOf_AnIdNoWidgetWasGiven_IsNoWidget")]
    [TestCase("/4", TestName = "WidgetOf_APlaceWithNoWidgetAtIt_IsNoWidget")]
    [TestCase("/0/0", TestName = "WidgetOf_APlaceInsideAWidgetWithNoChildren_IsNoWidget")]
    [TestCase("/x", TestName = "WidgetOf_APlaceThatIsNotANumber_IsNoWidget")]
    [TestCase("/0/", TestName = "WidgetOf_APlaceEndingInTheSeparator_IsNoWidget")]
    [TestCase("/-1", TestName = "WidgetOf_APlaceBelowTheFirstChild_IsNoWidget")]
    public void WidgetOf_AnUnknownId_IsNoWidget(string id)
    {
        _tree.Add(WidgetTree.Root, _row, default);

        Assert.That(_tree.WidgetOf(id), Is.EqualTo(WidgetTree.NoWidget));
    }

    [Test]
    public void WidgetOf_AnIdOfAScreenThatWasCleared_IsNoWidget()
    {
        _tree.Add(WidgetTree.Root, _row, default, id: Named);

        _tree.Clear();

        Assert.That(_tree.WidgetOf(Named), Is.EqualTo(WidgetTree.NoWidget));
    }

    [Test]
    public void Add_AnIdTheScreenHeldBeforeItWasCleared_IsTaken()
    {
        _tree.Add(WidgetTree.Root, _row, default, id: Named);
        _tree.Clear();

        var again = _tree.Add(WidgetTree.Root, _row, default, id: Named);

        Assert.That(_tree.WidgetOf(Named), Is.EqualTo(again));
    }

    private static string[] IdsOfATwoDeepScreen(WidgetTree tree)
    {
        var row = tree.KindFor(WidgetTree.Row);
        var outside = tree.Add(WidgetTree.Root, row, default);
        var inside = tree.Add(outside, row, default);
        var beside = tree.Add(outside, row, default, id: Named);
        return [tree.IdOf(outside), tree.IdOf(inside), tree.IdOf(beside)];
    }
}
