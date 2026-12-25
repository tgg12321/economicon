// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The members the view model generator writes, read as a widget reads them: a name resolved to an index
/// once when the widget binds, then the kind and the value read by that index every frame.
/// </summary>
public class ViewModelTests
{
    [TestCase("Place", 0)]
    [TestCase("Warmth", 1)]
    [TestCase("average", 2)]
    [TestCase("Freezing", 3)]
    [TestCase("Readings", 4)]
    public void TryPropertyNamed_TheNameOfABoundProperty_AnswersItsIndex(string name, int expected)
    {
        Assert.That(WarmthView.TryPropertyNamed(name, out var property), Is.True);
        Assert.That(property, Is.EqualTo(expected));
    }

    [TestCase("Place", BoundKind.Text)]
    [TestCase("Warmth", BoundKind.Whole)]
    [TestCase("average", BoundKind.FixedPoint)]
    [TestCase("Freezing", BoundKind.Truth)]
    [TestCase("Readings", BoundKind.Rows)]
    public void KindOf_TheIndexOfABoundProperty_AnswersTheKindOfValueItHolds(string name, BoundKind expected)
    {
        WarmthView.TryPropertyNamed(name, out var property);

        Assert.That(WarmthView.KindOf(property), Is.EqualTo(expected));
    }

    [Test]
    public void Text_TheIndexOfATextProperty_AnswersTheValueTheViewModelHolds()
    {
        var view = new WarmthView { Place = "Rimehold" };
        WarmthView.TryPropertyNamed("Place", out var property);

        Assert.That(view.Text(property).ToString(), Is.EqualTo("Rimehold"));
    }

    [Test]
    public void Whole_TheIndexOfAWholeNumberProperty_AnswersTheValueTheViewModelHolds()
    {
        var view = new WarmthView { Warmth = 12 };
        WarmthView.TryPropertyNamed("Warmth", out var property);

        Assert.That(view.Whole(property), Is.EqualTo(12));
    }

    [Test]
    public void FixedPoint_TheIndexOfAFixedPointProperty_AnswersTheValueTheViewModelHolds()
    {
        var view = new WarmthView { Mean = Fixed64.FromRaw(1700) };
        WarmthView.TryPropertyNamed("average", out var property);

        Assert.That(view.FixedPoint(property), Is.EqualTo(Fixed64.FromRaw(1700)));
    }

    [Test]
    public void Truth_TheIndexOfATruthProperty_AnswersTheValueTheViewModelHolds()
    {
        var view = new WarmthView { Freezing = true };
        WarmthView.TryPropertyNamed("Freezing", out var property);

        Assert.That(view.Truth(property), Is.True);
    }

    [TestCase("Cool", 0)]
    [TestCase("warm", 1)]
    public void TryCommandNamed_TheNameOfABoundCommand_AnswersItsIndex(string name, int expected)
    {
        Assert.That(WarmthView.TryCommandNamed(name, out var command), Is.True);
        Assert.That(command, Is.EqualTo(expected));
    }

    // A screen names what it binds to, and a mod's screen may name a property this view model does not have.
    // That is the screen's mistake to report, not an exception out of the lookup.
    [TestCase("Chill")]
    [TestCase("warmth")]
    [TestCase("")]
    public void TryPropertyNamed_ANameNoBoundPropertyHas_AnswersNotFound(string name)
    {
        Assert.That(WarmthView.TryPropertyNamed(name, out var property), Is.False);
        Assert.That(property, Is.EqualTo(-1));
    }

    // The attribute's name wins outright: a screen binds to the name the view model publishes, so the
    // declared name is no longer one of its names.
    [TestCase("Mean")]
    [TestCase("Average")]
    public void TryPropertyNamed_TheDeclaredNameOfARenamedProperty_AnswersNotFound(string name)
    {
        Assert.That(WarmthView.TryPropertyNamed(name, out var property), Is.False);
        Assert.That(property, Is.EqualTo(-1));
    }

    // "Warm" is the declared name of the command bound as "warm": renaming a command hides its declared
    // name exactly as renaming a property does.
    [TestCase("Warmth")]
    [TestCase("Warm")]
    [TestCase("cool")]
    public void TryCommandNamed_ANameNoBoundCommandHas_AnswersNotFound(string name)
    {
        Assert.That(WarmthView.TryCommandNamed(name, out var command), Is.False);
        Assert.That(command, Is.EqualTo(-1));
    }

    // A widget lays a value out again only when its version moved, so a version that moves on a set of the
    // same value would lay out every frame, and one that stands still on a new value would show the old one.
    [Test]
    public void VersionOf_ATextPropertySet_MovesOnlyWhenTheValueIsNew()
    {
        var view = new WarmthView { Place = "Rimehold" };
        WarmthView.TryPropertyNamed("Place", out var property);
        var version = view.VersionOf(property);

        view.Place = "Rimehold";
        Assert.That(view.VersionOf(property), Is.EqualTo(version), "the value held was set again");

        view.Place = "Thawfield";
        Assert.That(view.VersionOf(property), Is.Not.EqualTo(version), "a new value was set");
    }

    [Test]
    public void VersionOf_AWholeNumberPropertySet_MovesOnlyWhenTheValueIsNew()
    {
        var view = new WarmthView { Warmth = 12 };
        WarmthView.TryPropertyNamed("Warmth", out var property);
        var version = view.VersionOf(property);

        view.Warmth = 12;
        Assert.That(view.VersionOf(property), Is.EqualTo(version), "the value held was set again");

        view.Warmth = 13;
        Assert.That(view.VersionOf(property), Is.Not.EqualTo(version), "a new value was set");
    }

    [Test]
    public void VersionOf_AFixedPointPropertySet_MovesOnlyWhenTheValueIsNew()
    {
        var view = new WarmthView { Mean = Fixed64.FromRaw(1700) };
        WarmthView.TryPropertyNamed("average", out var property);
        var version = view.VersionOf(property);

        view.Mean = Fixed64.FromRaw(1700);
        Assert.That(view.VersionOf(property), Is.EqualTo(version), "the value held was set again");

        view.Mean = Fixed64.FromRaw(1701);
        Assert.That(view.VersionOf(property), Is.Not.EqualTo(version), "a new value was set");
    }

    [Test]
    public void VersionOf_ATruthPropertySet_MovesOnlyWhenTheValueIsNew()
    {
        var view = new WarmthView { Freezing = true };
        WarmthView.TryPropertyNamed("Freezing", out var property);
        var version = view.VersionOf(property);

        view.Freezing = true;
        Assert.That(view.VersionOf(property), Is.EqualTo(version), "the value held was set again");

        view.Freezing = false;
        Assert.That(view.VersionOf(property), Is.Not.EqualTo(version), "a new value was set");
    }

    // A list property is never set: the rows under it are taken, and a table over them reads which rows moved
    // from the source itself, so the property's own version has nothing to say.
    [Test]
    public void VersionOf_AListPropertyWhoseRowsWereTaken_StaysWhereItIs()
    {
        var view = new WarmthView();
        WarmthView.TryPropertyNamed("Readings", out var property);
        view.Readings.Take([new Reading { Entity = 7, Degrees = Fixed64.FromRaw(1700) }]);

        Assert.That(view.VersionOf(property), Is.Zero);
    }

    [Test]
    public void Rows_TheIndexOfAListProperty_AnswersOneColumnPerFieldOfTheRow()
    {
        var view = new WarmthView();
        WarmthView.TryPropertyNamed("Readings", out var property);

        var rows = view.Rows(property);

        Assert.Multiple(() =>
        {
            Assert.That(rows.ColumnCount, Is.EqualTo(2));
            Assert.That(rows.KindOf(0), Is.EqualTo(ColumnKind.Whole));
            Assert.That(rows.KindOf(1), Is.EqualTo(ColumnKind.FixedPoint));
        });
    }

    [Test]
    public void Rows_TheIndexOfAListProperty_AnswersASourceATableLaysCellsOutFrom()
    {
        var view = new WarmthView();
        view.Readings.Take([new Reading { Entity = 7, Degrees = Fixed64.FromRaw(1L << 32) }]);
        WarmthView.TryPropertyNamed("Readings", out var property);
        var table = new TableWidget(view.Rows(property), [40, 40], 20, new FixedAdvanceFontFace(), 6);
        var tree = new WidgetTree();
        Trees.TableIn(tree, WidgetTree.Root, table);

        tree.LayOut(80, 20);

        Assert.Multiple(() =>
        {
            Assert.That(table.TextOf(table.Cells[0]).ToString(), Is.EqualTo("7"));
            Assert.That(table.TextOf(table.Cells[1]).ToString(), Is.EqualTo("1.0000000000"));
        });
    }
}
