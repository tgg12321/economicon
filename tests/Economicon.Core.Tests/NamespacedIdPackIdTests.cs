// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// The pack part of an ID checked on its own, which is what a pack's manifest declares. One rule in one
/// place: whatever this accepts is exactly what can stand before the colon of a <c>pack:name</c> ID, so a
/// mod's pack ID is always a valid engine ID.
/// </summary>
public class NamespacedIdPackIdTests
{
    [TestCase("a")]
    [TestCase("economicon")]
    [TestCase("abcdefghijklmnopqrstuvwxyz")]
    [TestCase("0123456789_-.")]
    public void ReasonItIsNotAPackId_OnlyCharactersTheRuleAllows_IsNull(string text)
    {
        Assert.That(NamespacedId.ReasonItIsNotAPackId(text), Is.Null);
    }

    [Test]
    public void ReasonItIsNotAPackId_Empty_SaysItIsEmpty()
    {
        Assert.That(NamespacedId.ReasonItIsNotAPackId(""), Does.Contain("empty"));
    }

    [TestCase("Economicon", "E")]
    [TestCase("trade game", " ")]
    [TestCase("trade/game", "/")]
    [TestCase("trade+game", "+")]
    [TestCase("tradegamé", "é")]
    public void ReasonItIsNotAPackId_ACharacterTheRuleForbids_NamesTheCharacter(string text, string forbidden)
    {
        Assert.That(NamespacedId.ReasonItIsNotAPackId(text), Does.Contain($"'{forbidden}'").And.Contain("not allowed"));
    }

    [Test]
    public void ReasonItIsNotAPackId_AColon_NamesTheColonAsAForbiddenCharacter()
    {
        Assert.That(NamespacedId.ReasonItIsNotAPackId("economicon:goods"), Does.Contain("':'"));
    }

    [Test]
    public void ReasonItIsNotAPackId_AtTheLengthLimit_IsNull()
    {
        Assert.That(NamespacedId.ReasonItIsNotAPackId(new string('a', NamespacedId.MaxPackIdLength)), Is.Null);
    }

    [Test]
    public void ReasonItIsNotAPackId_OverTheLengthLimit_NamesTheLengthAndTheLimit()
    {
        var text = new string('a', NamespacedId.MaxPackIdLength + 1);

        Assert.That(
            NamespacedId.ReasonItIsNotAPackId(text),
            Does.Contain($"{NamespacedId.MaxPackIdLength + 1}").And.Contain($"{NamespacedId.MaxPackIdLength}"));
    }

    // The limit only earns its keep if a pack at it still leaves room for a name worth having.
    [Test]
    public void MaxPackIdLength_LeavesRoomForANameWithinAnId()
    {
        var longestName = NamespacedId.MaxLength - NamespacedId.MaxPackIdLength - 1;

        Assert.That(longestName, Is.AtLeast(NamespacedId.MaxPackIdLength));
    }

    // One rule in one place: a pack ID the check accepts is always the pack part of a real ID, and one it
    // refuses is never the pack part of one.
    [TestCase("economicon", true)]
    [TestCase("my_pack-2.0", true)]
    [TestCase("Economicon", false)]
    [TestCase("trade game", false)]
    [TestCase("", false)]
    public void ReasonItIsNotAPackId_AgreesWithWhatAnIdAccepts(string pack, bool isAPackId)
    {
        var acceptedAsAnId = true;
        try
        {
            _ = new NamespacedId($"{pack}:name");
        }
        catch (ArgumentException)
        {
            acceptedAsAnId = false;
        }

        Assert.That(NamespacedId.ReasonItIsNotAPackId(pack) is null, Is.EqualTo(isAPackId));
        Assert.That(acceptedAsAnId, Is.EqualTo(isAPackId));
    }
}
