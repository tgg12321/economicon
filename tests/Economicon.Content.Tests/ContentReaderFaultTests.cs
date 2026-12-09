// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// Every broken file gives exactly one content error at the fault's line, never an exception: a modder sees
/// the pack, the file, the line and what is wrong, and loading stops there.
/// </summary>
public class ContentReaderFaultTests
{
    [Test]
    public void Read_AnUnclosedString_FaultsAtTheOpeningQuote()
    {
        var error = ContentFiles.Fault("{\n  \"a\": \"salt");

        Assert.That(error.Kind, Is.EqualTo(ContentErrorKind.UnclosedString));
        Assert.That(error.Where.Line, Is.EqualTo(2));
        Assert.That(error.Where.Column, Is.EqualTo(8));
    }

    [Test]
    public void Read_AnUnclosedComment_FaultsWhereTheCommentOpened()
    {
        var error = ContentFiles.Fault("{\n  /* never closed\n  \"a\": 1\n");

        Assert.That(error.Kind, Is.EqualTo(ContentErrorKind.UnclosedComment));
        Assert.That(error.Where.Line, Is.EqualTo(2));
        Assert.That(error.Where.Column, Is.EqualTo(3));
    }

    [Test]
    public void Read_AnInvalidEscape_FaultsAtTheBackslash()
    {
        var error = ContentFiles.Fault("{\n  \"a\": \"sa\\qlt\"\n}");

        Assert.That(error.Kind, Is.EqualTo(ContentErrorKind.InvalidEscape));
        Assert.That(error.Where.Line, Is.EqualTo(2));
        Assert.That(error.Where.Column, Is.EqualTo(11));
    }

    [Test]
    public void Read_AShortUnicodeEscape_FaultsAtTheBackslash()
    {
        var error = ContentFiles.Fault("[\"\\u12\"]");

        Assert.That(error.Kind, Is.EqualTo(ContentErrorKind.InvalidEscape));
        Assert.That(error.Where.Column, Is.EqualTo(3));
    }

    [TestCase("[\"\\ud800\"]", TestName = "Read_AnUnpairedHighSurrogate_Faults")]
    [TestCase("[\"\\udc00\"]", TestName = "Read_AnUnpairedLowSurrogate_Faults")]
    [TestCase("[\"\\ud800x\"]", TestName = "Read_AHighSurrogateFollowedByText_Faults")]
    public void Read_AnUnpairedSurrogateEscape_Faults(string text)
    {
        var error = ContentFiles.Fault(text);

        Assert.That(error.Kind, Is.EqualTo(ContentErrorKind.UnpairedSurrogate));
        Assert.That(error.Where.Column, Is.EqualTo(3));
    }

    [Test]
    public void Read_APairedSurrogateEscape_IsAccepted()
    {
        var file = ContentFiles.ReadWithoutFault("[\"\\ud83d\\ude00\"]");

        Assert.That(file.Root.Child(0).Text, Is.EqualTo("\\ud83d\\ude00"));
    }

    [Test]
    public void Read_AMissingComma_FaultsAtTheValueThatNeededOne()
    {
        var error = ContentFiles.Fault("{\n  \"a\": 1\n  \"b\": 2\n}");

        Assert.That(error.Kind, Is.EqualTo(ContentErrorKind.MissingComma));
        Assert.That(error.Where.Line, Is.EqualTo(3));
        Assert.That(error.Where.Column, Is.EqualTo(3));
    }

    [Test]
    public void Read_AMissingColon_FaultsAfterTheMemberName()
    {
        var error = ContentFiles.Fault("{\n  \"a\" 1\n}");

        Assert.That(error.Kind, Is.EqualTo(ContentErrorKind.MissingColon));
        Assert.That(error.Where.Line, Is.EqualTo(2));
        Assert.That(error.Where.Column, Is.EqualTo(7));
    }

    [Test]
    public void Read_AStrayCharacter_FaultsWhereAValueShouldStart()
    {
        var error = ContentFiles.Fault("{\n  \"a\": @\n}");

        Assert.That(error.Kind, Is.EqualTo(ContentErrorKind.StrayCharacter));
        Assert.That(error.Where.Line, Is.EqualTo(2));
        Assert.That(error.Where.Column, Is.EqualTo(8));
    }

    [Test]
    public void Read_InvalidUtf8_FaultsAtTheByteSequenceThatIsNotText()
    {
        byte[] source = [(byte)'[', (byte)'"', (byte)'a', 0x80, (byte)'"', (byte)']'];

        var error = ContentFiles.Fault(source);

        Assert.That(error.Kind, Is.EqualTo(ContentErrorKind.InvalidUtf8));
        Assert.That(error.Where.Line, Is.EqualTo(1));
        Assert.That(error.Where.Column, Is.EqualTo(4));
    }

    [TestCase("", TestName = "Read_AnEmptyFile_Faults")]
    [TestCase("  \n  ", TestName = "Read_AFileOfWhitespace_Faults")]
    [TestCase("// nothing but a comment\n", TestName = "Read_AFileOfOnlyAComment_Faults")]
    public void Read_ADocumentWithNoValue_Faults(string text)
    {
        var error = ContentFiles.Fault(text);

        Assert.That(error.Kind, Is.EqualTo(ContentErrorKind.EmptyDocument));
    }

    [Test]
    public void Read_TwoTopLevelValues_FaultsAtTheSecond()
    {
        var error = ContentFiles.Fault("{ \"a\": 1 }\n{ \"b\": 2 }\n");

        Assert.That(error.Kind, Is.EqualTo(ContentErrorKind.TwoTopLevelValues));
        Assert.That(error.Where.Line, Is.EqualTo(2));
        Assert.That(error.Where.Column, Is.EqualTo(1));
    }

    [Test]
    public void Read_OneLevelTooDeep_FaultsWhereThatLevelOpens()
    {
        var text = new string('[', ContentReader.MaxDepth + 1) + new string(']', ContentReader.MaxDepth + 1);

        var error = ContentFiles.Fault(text);

        Assert.That(error.Kind, Is.EqualTo(ContentErrorKind.NestingTooDeep));
        Assert.That(error.Where.Line, Is.EqualTo(1));
        Assert.That(error.Where.Column, Is.EqualTo(ContentReader.MaxDepth + 1));
    }

    [Test]
    public void Read_AKeyRepeatedInOneObject_FaultsAndNamesBothLines()
    {
        var error = ContentFiles.Fault("{\n  \"a\": 1,\n  \"b\": 2,\n  \"a\": 3\n}");

        Assert.That(error.Kind, Is.EqualTo(ContentErrorKind.RepeatedKey));
        Assert.That(error.Where.Line, Is.EqualTo(4));
        Assert.That(error.Where.Column, Is.EqualTo(3));
        Assert.That(error.Also, Is.Not.Null);
        Assert.That(error.Also!.Value.Line, Is.EqualTo(2));
        Assert.That(error.Also!.Value.Column, Is.EqualTo(3));
    }

    [Test]
    public void Read_TheSameKeyInTwoDifferentObjects_IsAccepted()
    {
        var file = ContentFiles.ReadWithoutFault("{ \"a\": { \"id\": 1 }, \"b\": { \"id\": 2 } }");

        Assert.That(file.Root.ChildCount, Is.EqualTo(2));
    }

    [Test]
    public void Read_AnUnclosedObject_FaultsWhereItOpened()
    {
        var error = ContentFiles.Fault("{\n  \"a\": 1,\n");

        Assert.That(error.Kind, Is.EqualTo(ContentErrorKind.UnclosedObject));
        Assert.That(error.Where.Line, Is.EqualTo(1));
        Assert.That(error.Where.Column, Is.EqualTo(1));
    }

    [Test]
    public void Read_ARawNewlineInsideAString_FaultsAsAControlCharacter()
    {
        var error = ContentFiles.Fault("[\"two\nlines\"]");

        Assert.That(error.Kind, Is.EqualTo(ContentErrorKind.ControlCharacterInString));
        Assert.That(error.Where.Line, Is.EqualTo(1));
        Assert.That(error.Where.Column, Is.EqualTo(6));
    }

    [TestCase("[01]", TestName = "Read_ALeadingZero_Faults")]
    [TestCase("[-]", TestName = "Read_AMinusWithNoDigits_Faults")]
    [TestCase("[1.]", TestName = "Read_APointWithNoDigits_Faults")]
    [TestCase("[1e]", TestName = "Read_AnExponentWithNoDigits_Faults")]
    public void Read_AMalformedNumber_Faults(string text)
    {
        var error = ContentFiles.Fault(text);

        Assert.That(error.Kind, Is.EqualTo(ContentErrorKind.MalformedNumber));
        Assert.That(error.Where.Column, Is.EqualTo(2));
    }

    [Test]
    public void Read_AMemberWhoseValueIsAClosingBrace_FaultsAsAStrayCharacter()
    {
        var error = ContentFiles.Fault("{ \"a\": }");

        Assert.That(error.Kind, Is.EqualTo(ContentErrorKind.StrayCharacter));
    }

    [Test]
    public void Read_AMemberWhoseValueIsMissingAtTheEndOfTheFile_Faults()
    {
        var error = ContentFiles.Fault("{ \"a\":");

        Assert.That(error.Kind, Is.EqualTo(ContentErrorKind.MissingValue));
        Assert.That(error.Where.Column, Is.EqualTo(7));
    }

    [Test]
    public void Read_AMemberNameThatIsNotAString_Faults()
    {
        var error = ContentFiles.Fault("{ a: 1 }");

        Assert.That(error.Kind, Is.EqualTo(ContentErrorKind.ExpectedMemberName));
        Assert.That(error.Where.Column, Is.EqualTo(3));
    }

    [Test]
    public void Read_EveryFaultOfTheReader_IsAtTheReadingStage()
    {
        var error = ContentFiles.Fault("{");

        Assert.That(error.Stage, Is.EqualTo(ContentStage.Reading));
        Assert.That(error.Where.Pack, Is.EqualTo(ContentFiles.Pack));
        Assert.That(error.Where.Path, Is.EqualTo(ContentFiles.Path));
        Assert.That(error.Ids, Is.Empty);
        Assert.That(error.Message, Is.Not.Empty);
    }
}
