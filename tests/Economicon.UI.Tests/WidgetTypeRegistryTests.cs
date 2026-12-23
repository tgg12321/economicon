// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The registry a game builds when it starts, holding every kind of widget its screens can show under the ID
/// a pack registered it under. The engine's own kinds go in through the same call a mod's kind does, so a
/// screen cannot tell them apart and a mistake in either is refused the same way.
/// </summary>
public class WidgetTypeRegistryTests
{
    private static readonly NamespacedId Shop = new("testmod:ui");
    private static readonly NamespacedId OtherShop = new("othermod:ui");

    [Test]
    public void Register_WithAnIdAnotherRegistrantUsed_NamesTheIdAndBothRegistrants()
    {
        var types = new WidgetTypes();
        types.Register(Shop, new TestWidgetType(new NamespacedId("testmod:swatch")));

        var refused = Assert.Throws<ArgumentException>(
            () => types.Register(OtherShop, new TestWidgetType(new NamespacedId("testmod:swatch"))));

        Assert.That(refused!.Message, Does.Contain("testmod:swatch"));
        Assert.That(refused.Message, Does.Contain("testmod:ui"));
        Assert.That(refused.Message, Does.Contain("othermod:ui"));
    }

    [Test]
    public void Register_WithAnIdTheEngineUsed_NamesTheEngineAsTheFirstRegistrant()
    {
        var types = new WidgetTypes();

        var refused = Assert.Throws<ArgumentException>(
            () => types.Register(Shop, new TestWidgetType(WidgetTree.Button)));

        Assert.That(refused!.Message, Does.Contain("engine:button"));
        Assert.That(refused.Message, Does.Contain(WidgetTypes.Engine.ToString()));
        Assert.That(refused.Message, Does.Contain("testmod:ui"));
    }

    [Test]
    public void KindFor_WithAnIdNobodyRegistered_NamesItAndListsWhatIsRegistered()
    {
        var types = new WidgetTypes();
        types.Register(Shop, new TestWidgetType(new NamespacedId("testmod:swatch")));

        var refused = Assert.Throws<ArgumentException>(() => types.KindFor(new NamespacedId("testmod:absent")));

        Assert.That(refused!.Message, Does.Contain("testmod:absent"));
        Assert.That(refused.Message, Does.Contain("engine:text"));
        Assert.That(refused.Message, Does.Contain("engine:button"));
        Assert.That(refused.Message, Does.Contain("testmod:swatch"));
    }

    [Test]
    public void KindFor_AfterRegistering_AnswersAKindThatNamesItsIdBack()
    {
        var types = new WidgetTypes();
        var swatch = new NamespacedId("testmod:swatch");
        types.Register(Shop, new TestWidgetType(swatch));

        var kind = types.KindFor(swatch);

        Assert.That(types.IdOfKind(kind), Is.EqualTo(swatch));
    }

    [Test]
    public void Register_InTwoRegistries_KeepsEachRegistrysKindsToItself()
    {
        var swatch = new NamespacedId("testmod:swatch");
        var one = new WidgetTypes();
        var other = new WidgetTypes();
        one.Register(Shop, new TestWidgetType(new NamespacedId("testmod:sign")));
        one.Register(Shop, new TestWidgetType(swatch));
        other.Register(Shop, new TestWidgetType(swatch));

        Assert.That(one.KindFor(swatch), Is.Not.EqualTo(other.KindFor(swatch)));
        Assert.That(() => other.KindFor(new NamespacedId("testmod:sign")), Throws.ArgumentException);
    }

    private sealed class TestWidgetType(NamespacedId id) : WidgetType(id)
    {
        protected internal override void LayOut(WidgetTree tree, int widget, LaidOutRect clip)
        {
        }

        protected internal override void WriteDrawList(WidgetTree tree, int widget, UiDrawList list, WidgetLooks looks)
        {
        }

        protected internal override bool TakesPointer(WidgetTree tree, int widget) => true;
    }
}
