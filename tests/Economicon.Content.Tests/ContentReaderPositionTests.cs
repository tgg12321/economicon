// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// Lines and columns are 1-based, a column counts UTF-16 code units, and a value's position is its first
/// character - for a string and a member name, the opening quote.
/// </summary>
public class ContentReaderPositionTests
{
    // One file in three shapes: Unix line ends, Windows line ends, and the old Mac single return. Written
    // from these bytes in the test, so nothing a checkout does to a committed file can change them.
    private const string Body = "{LF  \"a\": 1,LF  \"b\": [LF    2LF  ]LF}";

    private static readonly string[] ExpectedPositions = ["1:1", "2:3", "2:8", "3:3", "3:8", "4:5"];

    [Test]
    public void Read_TheFirstValue_IsAtLineOneColumnOne()
    {
        var file = ContentFiles.ReadWithoutFault("{ \"a\": 1 }");

        Assert.That(file.Root.Line, Is.EqualTo(1));
        Assert.That(file.Root.Column, Is.EqualTo(1));
    }

    [Test]
    public void Read_AMemberName_IsAtItsOpeningQuote()
    {
        var file = ContentFiles.ReadWithoutFault("{ \"a\": 1 }");

        var member = file.Root.Child(0);

        Assert.That(member.Line, Is.EqualTo(1));
        Assert.That(member.Column, Is.EqualTo(3));
        Assert.That(member.Child(0).Column, Is.EqualTo(8));
    }

    [Test]
    public void Read_TheSameFileWithEveryLineEnd_GivesTheSameLinesAndColumns()
    {
        var unix = PositionsOf(Body.Replace("LF", "\n", StringComparison.Ordinal));
        var windows = PositionsOf(Body.Replace("LF", "\r\n", StringComparison.Ordinal));
        var mac = PositionsOf(Body.Replace("LF", "\r", StringComparison.Ordinal));

        Assert.That(windows, Is.EqualTo(unix));
        Assert.That(mac, Is.EqualTo(unix));
        Assert.That(unix, Is.EqualTo(ExpectedPositions));
    }

    [Test]
    public void Read_AValueAfterAMultiLineComment_IsOnItsOwnLine()
    {
        var file = ContentFiles.ReadWithoutFault("{\n  /* one\n     two\n     three */ \"a\": 1\n}");

        var member = file.Root.Child(0);

        Assert.That(member.Line, Is.EqualTo(4));
        Assert.That(member.Column, Is.EqualTo(15));
    }

    [Test]
    public void Read_AValueAfterMultiByteCharacters_HasTheColumnAnEditorShows()
    {
        // "é" is two UTF-8 bytes and one UTF-16 unit; the emoji is four bytes and a surrogate pair, so two
        // units, which is what an editor's caret counts.
        var file = ContentFiles.ReadWithoutFault("{ \"éé\": 1, \"\U0001F600\": 2 }");

        Assert.That(file.Root.Child(0).Column, Is.EqualTo(3));
        Assert.That(file.Root.Child(0).Child(0).Column, Is.EqualTo(9));
        Assert.That(file.Root.Child(1).Column, Is.EqualTo(12));
        Assert.That(file.Root.Child(1).Child(0).Column, Is.EqualTo(18));
    }

    [Test]
    public void Read_AValueOnALastLineWithNoLineEnd_IsOnThatLine()
    {
        var file = ContentFiles.ReadWithoutFault("[\n  1,\n  2]");

        Assert.That(file.Root.Child(1).Line, Is.EqualTo(3));
        Assert.That(file.Root.Child(1).Column, Is.EqualTo(3));
    }

    [Test]
    public void Read_AFaultOnALastLineWithNoLineEnd_IsOnThatLine()
    {
        var error = ContentFiles.Fault("[\n  1,\n  2");

        Assert.That(error.Kind, Is.EqualTo(ContentErrorKind.UnclosedArray));
        Assert.That(error.Where.Line, Is.EqualTo(1));
    }

    [Test]
    public void Read_AFaultAfterMultiByteCharacters_ReportsTheColumnInTheSameUnitAsValues()
    {
        var error = ContentFiles.Fault("{ \"\U0001F600\": @ }");

        Assert.That(error.Kind, Is.EqualTo(ContentErrorKind.StrayCharacter));
        Assert.That(error.Where.Line, Is.EqualTo(1));
        Assert.That(error.Where.Column, Is.EqualTo(9));
    }

    private static string[] PositionsOf(string text)
    {
        var file = ContentFiles.ReadWithoutFault(text);
        List<string> found = [];
        Collect(file.Root, found);
        return [.. found];
    }

    private static void Collect(ContentValue value, List<string> found)
    {
        found.Add($"{value.Line}:{value.Column}");
        for (var i = 0; i < value.ChildCount; i++)
        {
            Collect(value.Child(i), found);
        }
    }
}
