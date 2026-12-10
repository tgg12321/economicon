// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// The writer behind <c>econ hash-trail</c>: the bytes of one trail, written by the program itself so a line
/// ends with a line feed alone on every OS, each line carrying the section it belongs to.
/// </summary>
public class HashTrailTests
{
    [Test]
    public void Write_OfASectionsLines_NamesTheSectionOnEachAndEndsEachWithALineFeedAlone()
    {
        using var output = new MemoryStream();
        var section = new HashTrailSection("engine:fixed64", trail =>
        {
            trail.Line("add", "0000000000000001", "7fffffffffffffff", "ok", "8000000000000000");
            trail.Line("add", "fold", "2", "9ee4173926cd28d0");
        });

        HashTrail.Write(output, section);

        Assert.That(
            Encoding.UTF8.GetString(output.ToArray()),
            Is.EqualTo(
                "engine:fixed64 add 0000000000000001 7fffffffffffffff ok 8000000000000000\n"
                + "engine:fixed64 add fold 2 9ee4173926cd28d0\n"));
    }

    [Test]
    public void Write_OfSeveralSections_WritesThemInTheOrderTheyWereGiven()
    {
        using var output = new MemoryStream();
        var first = new HashTrailSection("engine:fixed64", trail => trail.Line("add", "ok"));
        var second = new HashTrailSection("engine:dmath", trail => trail.Line("sqrt", "refused"));

        HashTrail.Write(output, first, second);

        Assert.That(
            Encoding.UTF8.GetString(output.ToArray()),
            Is.EqualTo("engine:fixed64 add ok\nengine:dmath sqrt refused\n"));
    }

    [TestCase("fixed64", "it has no colon")]
    [TestCase("engine:Fixed64", "'F' at 7 is not allowed")]
    public void Section_WithANameThatIsNotAnId_IsRefusedWithTheReason(string name, string reason)
    {
        var refusal = Assert.Throws<ArgumentException>(() => new HashTrailSection(name, _ => { }));

        Assert.That(refusal.Message, Does.Contain(name).And.Contain(reason));
    }

    // A piece holding a space would move the next field into the one before it, and a piece holding a
    // carriage return would end a line in bytes no other OS writes: either makes the comparison meaningless,
    // so a mod's section is refused rather than quietly writing a line nothing can read.
    [TestCase("")]
    [TestCase("two words")]
    [TestCase("ends\r")]
    [TestCase("ends\n")]
    public void Line_WithAPieceThatIsNotOneWordOfPrintableAscii_IsRefusedNamingTheSection(string piece)
    {
        using var output = new MemoryStream();
        var section = new HashTrailSection("testmod:pricing", trail => trail.Line("widget", piece));

        var refusal = Assert.Throws<ArgumentException>(() => HashTrail.Write(output, section));

        Assert.That(refusal.Message, Does.Contain("testmod:pricing"));
    }

    [Test]
    public void Line_WithNoPieceAtAll_IsRefusedNamingTheSection()
    {
        using var output = new MemoryStream();
        var section = new HashTrailSection("testmod:pricing", trail => trail.Line());

        var refusal = Assert.Throws<ArgumentException>(() => HashTrail.Write(output, section));

        Assert.That(refusal.Message, Does.Contain("testmod:pricing"));
    }

    // 64 KiB is the buffer the bytes pass through, so a section longer than it is the case where a flush
    // happens mid-section: the bytes must come out whole and in order.
    [Test]
    public void Write_OfASectionLongerThanTheBuffer_WritesEveryLineInOrder()
    {
        const int Lines = 4_000;
        using var output = new MemoryStream();
        var section = new HashTrailSection("engine:fixed64", trail =>
        {
            for (var index = 0; index < Lines; index++)
            {
                trail.Line("add", index.ToString("x8", System.Globalization.CultureInfo.InvariantCulture), "ok");
            }
        });

        HashTrail.Write(output, section);

        var written = Encoding.UTF8.GetString(output.ToArray()).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Multiple(() =>
        {
            Assert.That(written, Has.Length.EqualTo(Lines));
            Assert.That(written[0], Is.EqualTo("engine:fixed64 add 00000000 ok"));
            Assert.That(written[^1], Is.EqualTo("engine:fixed64 add 00000f9f ok"));
        });
    }
}
