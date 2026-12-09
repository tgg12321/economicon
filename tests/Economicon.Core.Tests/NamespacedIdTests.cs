// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

public class NamespacedIdTests
{
    [Test]
    public void Constructor_PackColonName_ExposesThePackAndTheName()
    {
        var id = new NamespacedId("engine:rng-draws");

        Assert.That((id.Pack, id.Name), Is.EqualTo(("engine", "rng-draws")));
    }

    [Test]
    public void ToString_AnId_PrintsPackColonName()
    {
        Assert.That(new NamespacedId("testmod:pricing").ToString(), Is.EqualTo("testmod:pricing"));
    }

    [Test]
    public void Constructor_TheTextAnIdPrints_GivesAnEqualId()
    {
        var id = new NamespacedId("my_pack-2.0:some.name_1-x");

        Assert.That(new NamespacedId(id.ToString()), Is.EqualTo(id));
    }

    // Every character the rule allows, on both sides: lowercase ASCII letters, digits, '_', '-' and '.'.
    [TestCase("a:b")]
    [TestCase("abcdefghijklmnopqrstuvwxyz:abcdefghijklmnopqrstuvwxyz")]
    [TestCase("0123456789_-.:0123456789_-.")]
    public void Constructor_OnlyCharactersTheRuleAllows_IsAccepted(string text)
    {
        Assert.That(new NamespacedId(text).ToString(), Is.EqualTo(text));
    }

    [Test]
    public void Constructor_AtTheLengthLimit_IsAccepted()
    {
        var text = "engine:" + new string('a', NamespacedId.MaxLength - "engine:".Length);

        Assert.That(new NamespacedId(text).ToString().Length, Is.EqualTo(NamespacedId.MaxLength));
    }

    [Test]
    public void Constructor_NoColon_ThrowsQuotingTheTextAndNamingTheColon()
    {
        var thrown = Assert.Throws<ArgumentException>(() => new NamespacedId("rngdraws"));

        Assert.That(thrown.Message, Does.Contain("'rngdraws'").And.Contain("no colon"));
    }

    [Test]
    public void Constructor_MoreThanOneColon_ThrowsQuotingTheTextAndNamingTheColons()
    {
        var thrown = Assert.Throws<ArgumentException>(() => new NamespacedId("engine:rng:draws"));

        Assert.That(thrown.Message, Does.Contain("'engine:rng:draws'").And.Contain("more than one colon"));
    }

    [Test]
    public void Constructor_EmptyPack_ThrowsQuotingTheTextAndNamingThePack()
    {
        var thrown = Assert.Throws<ArgumentException>(() => new NamespacedId(":rng-draws"));

        Assert.That(thrown.Message, Does.Contain("':rng-draws'").And.Contain("pack").And.Contain("empty"));
    }

    [Test]
    public void Constructor_EmptyName_ThrowsQuotingTheTextAndNamingTheName()
    {
        var thrown = Assert.Throws<ArgumentException>(() => new NamespacedId("engine:"));

        Assert.That(thrown.Message, Does.Contain("'engine:'").And.Contain("name").And.Contain("empty"));
    }

    [TestCase("Engine:rng-draws", "E")]
    [TestCase("engine:Rng", "R")]
    [TestCase("engine:rng draws", " ")]
    [TestCase("engine:rng/draws", "/")]
    [TestCase("engine:rng+draws", "+")]
    [TestCase("engine:rngé", "é")]
    public void Constructor_ACharacterTheRuleForbids_ThrowsQuotingTheTextAndTheCharacter(string text, string forbidden)
    {
        var thrown = Assert.Throws<ArgumentException>(() => new NamespacedId(text));

        Assert.That(thrown.Message, Does.Contain($"'{text}'").And.Contain($"'{forbidden}'").And.Contain("not allowed"));
    }

    [Test]
    public void Constructor_OverTheLengthLimit_ThrowsQuotingTheTextAndTheLimit()
    {
        var text = "engine:" + new string('a', NamespacedId.MaxLength);

        var thrown = Assert.Throws<ArgumentException>(() => new NamespacedId(text));

        Assert.That(thrown.Message, Does.Contain($"'{text}'").And.Contain("135").And.Contain("128"));
    }

    [Test]
    public void Constructor_Null_ThrowsNamingTheArgument()
    {
        var thrown = Assert.Throws<ArgumentNullException>(() => new NamespacedId(null!));

        Assert.That(thrown.ParamName, Is.EqualTo("text"));
    }

    // Every struct has a default value; no text makes one, so it reads as empty rather than as some ID.
    [Test]
    public void Default_NeverMadeFromText_ReadsAsEmpty()
    {
        NamespacedId none = default;

        Assert.That((none.Pack, none.Name, none.ToString()), Is.EqualTo(("", "", "")));
    }
}
