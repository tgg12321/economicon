// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The words a bound row carries in a cell of text: that they are the characters content gave, that a name
/// longer than a cell holds is cut to it rather than overrunning its neighbour, and that two rows whose words
/// differ compare as moved, which is how a table hears that a row's name changed.
/// </summary>
public class CellWordsTests
{
    [Test]
    public void Characters_WordsOfANameShorterThanACell_AreThatName()
    {
        var words = CellWords.Of("Grain");

        Assert.That(words.Characters.ToString(), Is.EqualTo("Grain"));
    }

    [Test]
    public void Characters_WordsOfNoCharactersAtAll_AreEmpty()
    {
        Assert.That(default(CellWords).Characters.IsEmpty, Is.True);
    }

    [Test]
    public void Characters_WordsOfANameLongerThanACell_AreCutToWhatACellHolds()
    {
        var name = new string('o', CellWords.CharactersPerCell + 7);

        var words = CellWords.Of(name);

        Assert.That(words.Characters.Length, Is.EqualTo(CellWords.CharactersPerCell));
    }

    [Test]
    public void Equals_WordsOfTheSameName_AreEqual()
    {
        Assert.That(CellWords.Of("Grain") == CellWords.Of("Grain"), Is.True);
    }

    [Test]
    public void Equals_WordsOfAnotherName_AreNotEqual()
    {
        Assert.That(CellWords.Of("Grain") != CellWords.Of("Grail"), Is.True);
    }

    [Test]
    public void Equals_WordsOfANameAndOfItsFirstCharacters_AreNotEqual()
    {
        Assert.That(CellWords.Of("Grain") != CellWords.Of("Grai"), Is.True);
    }

    [Test]
    public void CharactersPerCell_IsWhatACellOfATableShows()
    {
        Assert.That(CellWords.CharactersPerCell, Is.EqualTo(TableWidget.CharactersPerCell));
    }
}
