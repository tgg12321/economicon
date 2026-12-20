// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Content.Tests;

public class FieldPositionsTests
{
    [TestCase(65_535, 65_535)]
    [TestCase(65_536, 1)]
    [TestCase(0, 65_536)]
    [TestCase(-1, 2)]
    public void WhereOf_AroundTheOffsetLimits_AgreesWithTheOriginalFields(int lines, int column)
    {
        var origin = new ContentLocation("base", "defs/sample.json", 100_000, 3);
        var place = origin with { Line = origin.Line + lines, Column = column };
        var field = new BoundField("weight", place);
        string[] paths = ["count"];
        var positions = new FieldPositions(origin, [field], ref paths);
        var def = new BoundDef(default, default, origin, new object(), positions, []);

        Assert.That(def.WhereOf("weight"), Is.EqualTo(place));
        Assert.That(def.WhereOf("count"), Is.Null);
        Assert.That(def.Fields, Is.EqualTo(new[] { field }));
        var first = def.Fields;
        Assert.That(def.Fields == first, Is.True);
    }
}
