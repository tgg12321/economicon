// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// The stand-in position tree, read from a def file over System.Text.Json's own reader. It stands in for the
/// tree `m3-content-packs` ships until that is on `main`; what the binder needs of it is that every value
/// carries the pack, file and line it was written at.
/// </summary>
public class DefFileTests
{
    private const string Pack = "sample";
    private const string File = "things.json";
    private static readonly int[] TheTwoDefLines = [2, 3];
    private static readonly int[] BothLinesOfTheRepeatedField = [3, 4];

    [Test]
    public void Read_ADefFile_GivesEachDefTheLineItStartsOn()
    {
        const string text = """
            [
              { "type": "sample:thing" },
              { "type": "sample:thing" }
            ]
            """;

        var defs = DefFile.Read(Pack, File, text);

        Assert.That(defs.Select(def => def.Position.Line), Is.EqualTo(TheTwoDefLines));
    }

    [Test]
    public void Read_ADefFile_GivesEveryValueThePackAndFileItCameFrom()
    {
        const string text = """[ { "type": "sample:thing" } ]""";

        var defs = DefFile.Read(Pack, File, text);

        Assert.That(defs.Single().Fields.Single().Value.Position,
            Is.EqualTo(new ContentPosition(Pack, File, 1)));
    }

    [Test]
    public void Read_AFieldWrittenOnItsOwnLine_GivesThatValueThatLine()
    {
        const string text = """
            [
              {
                "count": 7,
                "inner": {
                  "limit": 9
                },
                "steps": [
                  1,
                  2
                ]
              }
            ]
            """;

        var def = DefFile.Read(Pack, File, text).Single();

        Assert.Multiple(() =>
        {
            Assert.That(LineOf(def, "count"), Is.EqualTo(3), "a number on its own line");
            Assert.That(LineOf(def, "inner"), Is.EqualTo(4), "a nested record starts where its brace is");
            Assert.That(LineOf(Field(def, "inner"), "limit"), Is.EqualTo(5), "a field of a nested record");
            Assert.That(Field(def, "steps").Items[1].Position.Line, Is.EqualTo(9), "an item of a list");
        });
    }

    [Test]
    public void Read_AFileWithCommentsAndATrailingComma_ReadsTheDefsInIt()
    {
        const string text = """
            [
              // Modders edit these files by hand (design section 7).
              {
                "count": 7, /* as many as the test needs */
              },
            ]
            """;

        var def = DefFile.Read(Pack, File, text).Single();

        Assert.Multiple(() =>
        {
            Assert.That(Field(def, "count").Text, Is.EqualTo("7"));
            Assert.That(LineOf(def, "count"), Is.EqualTo(4), "the comments do not shift the line a value is on");
        });
    }

    [Test]
    public void Read_EachKindOfValue_KeepsWhatWasWritten()
    {
        const string text = """
            [
              {
                "count": -12.5,
                "label": "a thing",
                "enabled": true,
                "off": false,
                "nothing": null
              }
            ]
            """;

        var def = DefFile.Read(Pack, File, text).Single();

        Assert.Multiple(() =>
        {
            Assert.That(Field(def, "count").Kind, Is.EqualTo(DefValueKind.Number));
            Assert.That(Field(def, "count").Text, Is.EqualTo("-12.5"), "the digits as written, not reformatted");
            Assert.That(Field(def, "label").Kind, Is.EqualTo(DefValueKind.Text));
            Assert.That(Field(def, "label").Text, Is.EqualTo("a thing"));
            Assert.That(Field(def, "enabled").Kind, Is.EqualTo(DefValueKind.True));
            Assert.That(Field(def, "off").Kind, Is.EqualTo(DefValueKind.False));
            Assert.That(Field(def, "nothing").Kind, Is.EqualTo(DefValueKind.Null));
        });
    }

    [Test]
    public void Read_AFieldWrittenTwice_KeepsBothSoTheBinderCanSayWhere()
    {
        const string text = """
            [
              {
                "count": 7,
                "count": 8
              }
            ]
            """;

        var def = DefFile.Read(Pack, File, text).Single();

        Assert.That(def.Fields.Where(field => string.Equals(field.Name, "count", StringComparison.Ordinal)).Select(field => field.Value.Position.Line),
            Is.EqualTo(BothLinesOfTheRepeatedField));
    }

    private static DefValue Field(DefValue def, string name)
        => def.Fields.First(field => string.Equals(field.Name, name, StringComparison.Ordinal)).Value;

    private static int LineOf(DefValue def, string name) => Field(def, name).Position.Line;
}
