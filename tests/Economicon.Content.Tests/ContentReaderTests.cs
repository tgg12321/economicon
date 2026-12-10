// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using NUnit.Framework;

namespace Economicon.Content.Tests;

public class ContentReaderTests
{
    [Test]
    public void Read_AnObjectWithMembers_GivesEachMemberItsNameAndValue()
    {
        var file = ContentFiles.ReadWithoutFault("{ \"cost\": 12, \"name\": \"salt\" }");

        var root = file.Root;

        Assert.That(root.Kind, Is.EqualTo(ContentValueKind.Record));
        Assert.That(root.ChildCount, Is.EqualTo(2));
        Assert.That(root.Child(0).Kind, Is.EqualTo(ContentValueKind.Member));
        Assert.That(root.Child(0).Text, Is.EqualTo("cost"));
        Assert.That(root.Child(0).Child(0).Kind, Is.EqualTo(ContentValueKind.Number));
        Assert.That(root.Child(0).Child(0).Text, Is.EqualTo("12"));
        Assert.That(root.Child(1).Text, Is.EqualTo("name"));
        Assert.That(root.Child(1).Child(0).Kind, Is.EqualTo(ContentValueKind.Text));
        Assert.That(root.Child(1).Child(0).Text, Is.EqualTo("salt"));
    }

    [Test]
    public void Read_AnArrayOfLiterals_GivesEachItemItsKind()
    {
        var file = ContentFiles.ReadWithoutFault("[true, false, null]");

        var root = file.Root;

        Assert.That(root.Kind, Is.EqualTo(ContentValueKind.Array));
        Assert.That(root.ChildCount, Is.EqualTo(3));
        Assert.That(root.Child(0).Kind, Is.EqualTo(ContentValueKind.True));
        Assert.That(root.Child(1).Kind, Is.EqualTo(ContentValueKind.False));
        Assert.That(root.Child(2).Kind, Is.EqualTo(ContentValueKind.Null));
    }

    [Test]
    public void Read_EveryValue_CarriesThePackAndThePathItCameFrom()
    {
        var file = ContentFiles.ReadWithoutFault("{ \"a\": [1] }");

        var inner = file.Root.Child(0).Child(0).Child(0);

        Assert.That(file.Pack, Is.EqualTo(ContentFiles.Pack));
        Assert.That(file.Path, Is.EqualTo(ContentFiles.Path));
        Assert.That(inner.Pack, Is.EqualTo(ContentFiles.Pack));
        Assert.That(inner.Path, Is.EqualTo(ContentFiles.Path));
    }

    [TestCase("0.1")]
    [TestCase("-0")]
    [TestCase("1e400")]
    [TestCase("123456789012345678901234567890")]
    public void Read_ANumber_KeepsTheTextThatWasWritten(string written)
    {
        var file = ContentFiles.ReadWithoutFault($"[{written}]");

        var number = file.Root.Child(0);

        Assert.That(number.Kind, Is.EqualTo(ContentValueKind.Number));
        Assert.That(number.Text, Is.EqualTo(written));
    }

    [Test]
    public void Read_CommentsAndTrailingCommas_AreAccepted()
    {
        const string text = """
            // what this file is
            {
              "a": 1, /* between */ "b": [2, 3,],
            }
            """;

        var file = ContentFiles.ReadWithoutFault(text);

        Assert.That(file.Root.ChildCount, Is.EqualTo(2));
        Assert.That(file.Root.Child(1).Child(0).ChildCount, Is.EqualTo(2));
    }

    [Test]
    public void Read_AByteOrderMark_DoesNotShiftTheFirstValuesPosition()
    {
        var withMark = new List<byte> { 0xEF, 0xBB, 0xBF };
        withMark.AddRange(Encoding.UTF8.GetBytes("{ \"a\": 1 }"));

        var marked = ContentFiles.Read([.. withMark]);
        var plain = ContentFiles.ReadWithoutFault("{ \"a\": 1 }");

        Assert.That(marked.Error, Is.Null);
        Assert.That(marked.File!.Root.Line, Is.EqualTo(plain.Root.Line));
        Assert.That(marked.File!.Root.Column, Is.EqualTo(plain.Root.Column));
        Assert.That(marked.File!.Root.Child(0).Column, Is.EqualTo(plain.Root.Child(0).Column));
    }

    [Test]
    public void Read_AContainer_HasNoTextOfItsOwn()
    {
        var file = ContentFiles.ReadWithoutFault("{ \"a\": [] }");

        Assert.That(file.Root.Text, Is.Empty);
        Assert.That(file.Root.Child(0).Child(0).Text, Is.Empty);
    }

    [Test]
    public void Read_AFile_CountsEveryValueItHolds()
    {
        // The object, its two members, the two numbers, and the array holding them.
        var file = ContentFiles.ReadWithoutFault("{ \"a\": 1, \"b\": [2] }");

        Assert.That(file.ValueCount, Is.EqualTo(6));
    }

    [Test]
    public void Read_SixtyFourLevelsOfNesting_IsAccepted()
    {
        var text = new string('[', ContentReader.MaxDepth) + new string(']', ContentReader.MaxDepth);

        var file = ContentFiles.ReadWithoutFault(text);

        Assert.That(file.Root.Kind, Is.EqualTo(ContentValueKind.Array));
    }
}
