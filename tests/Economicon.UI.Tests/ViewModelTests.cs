// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The members the view model generator writes, read as a widget reads them: a name resolved to an index
/// once when the widget binds, then the kind and the value read by that index every frame.
/// </summary>
public class ViewModelTests
{
    [Test]
    public void TryPropertyNamed_TheNameOfABoundProperty_AnswersItsIndex()
    {
        Assert.That(WarmthView.TryPropertyNamed("Warmth", out var property), Is.True);
        Assert.That(property, Is.EqualTo(0));
    }

    [Test]
    public void KindOf_TheIndexOfAWholeNumberProperty_AnswersWhole()
    {
        WarmthView.TryPropertyNamed("Warmth", out var property);

        Assert.That(WarmthView.KindOf(property), Is.EqualTo(ColumnKind.Whole));
    }

    [Test]
    public void Whole_TheIndexOfAWholeNumberProperty_AnswersTheValueTheViewModelHolds()
    {
        var view = new WarmthView { Warmth = 12 };
        WarmthView.TryPropertyNamed("Warmth", out var property);

        Assert.That(view.Whole(property), Is.EqualTo(12));
    }

    [Test]
    public void TryCommandNamed_TheNameOfABoundCommand_AnswersItsIndex()
    {
        Assert.That(WarmthView.TryCommandNamed("Cool", out var command), Is.True);
        Assert.That(command, Is.EqualTo(0));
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

    [Test]
    public void TryCommandNamed_ANameNoBoundCommandHas_AnswersNotFound()
    {
        Assert.That(WarmthView.TryCommandNamed("Warmth", out var command), Is.False);
        Assert.That(command, Is.EqualTo(-1));
    }
}
