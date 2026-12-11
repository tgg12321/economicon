// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Text;
using Economicon.Core.Tests;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// Printing one bound def: every field it was written with, in the order its def type declares them, each
/// with its value as text and the pack, file and line that value came from. A def whose fields come from
/// more than one file - the shape a merged tree takes once inheritance and patching land - gives each field
/// the file that field was written in (work/m3-defs-database/goal.md, "Printing a def").
/// </summary>
public class DefPrinterTests
{
    private const string WholeDef = """
        [
          {
            "count": -7,
            "rate": 0.1,
            "enabled": true,
            "label": "a thing",
            "needs": "sample:thing-002",
            "steps": [1, 2, 3],
            "part": { "weight": 2.5, "limit": 9 }
          }
        ]
        """;

    /// <summary>
    /// Every field of that def, in the order <see cref="ThingDef"/> declares them: a list and a nested
    /// record say where they themselves were written and what they hold, and their parts follow under
    /// their own paths.
    /// </summary>
    private static readonly (string Path, string Kind, string Value)[] EveryFieldOfTheWholeDef =
    [
        ("count", "whole", "-7"),
        ("rate", "step", "0.1000000001"),
        ("enabled", "truth", "true"),
        ("label", "text", "a thing"),
        ("needs", "reference", "sample:thing-002"),
        ("steps", "list", "3"),
        ("steps[0]", "whole", "1"),
        ("steps[1]", "whole", "2"),
        ("steps[2]", "whole", "3"),
        ("part", "record", ""),
        ("part.weight", "step", "2.5000000000"),
        ("part.limit", "whole", "9"),
    ];

    private const string DefThatCarriesRules = """
        [
          {
            "base": 1.5,
            "minimum": 2,
            "closed": false,
            "label": "ruled",
            "output": "self.base * 2",
            "modifiers": [{ "target": "world.rate", "kind": "add", "value": "1" }],
            "effects": [{ "target": "world.rate", "kind": "set", "value": "2", "when": "self.closed" }]
          }
        ]
        """;

    /// <summary>
    /// Every field of that def: a rule prints as the text its file wrote, and a modifier and an effect as
    /// the records they are, each of their parts under its own path.
    /// </summary>
    private static readonly (string Path, string Kind, string Value)[] EveryFieldOfTheRuledDef =
    [
        ("base", "step", "1.5000000000"),
        ("minimum", "whole", "2"),
        ("closed", "truth", "false"),
        ("label", "text", "ruled"),
        ("output", "rule", "self.base * 2"),
        ("modifiers", "list", "1"),
        ("modifiers[0]", "modifier", ""),
        ("modifiers[0].target", "text", "world.rate"),
        ("modifiers[0].kind", "text", "add"),
        ("modifiers[0].value", "rule", "1"),
        ("effects", "list", "1"),
        ("effects[0]", "effect", ""),
        ("effects[0].target", "text", "world.rate"),
        ("effects[0].kind", "text", "set"),
        ("effects[0].value", "rule", "2"),
        ("effects[0].when", "rule", "self.closed"),
    ];

    [Test]
    public void FieldsOf_ADefOfEveryFieldKind_GivesEveryFieldItsPathKindAndValue()
    {
        var printed = DefPrinter.FieldsOf(Bound(WholeDef), Things.Registered());

        Assert.That(
            printed.Select(field => (field.Path, field.Kind, field.Value)).ToArray(),
            Is.EqualTo(EveryFieldOfTheWholeDef));
    }

    [Test]
    public void FieldsOf_ADefOfEveryFieldKind_GivesEveryFieldThePackFileAndLineItsValueCameFrom()
    {
        var printed = DefPrinter.FieldsOf(Bound(WholeDef), Things.Registered());

        Assert.Multiple(() =>
        {
            Assert.That(Where(printed, "count").Pack, Is.EqualTo(ContentFiles.Pack));
            Assert.That(Where(printed, "count").Path, Is.EqualTo(ContentFiles.Path));
            Assert.That(Where(printed, "count").Line, Is.EqualTo(3));
            Assert.That(Where(printed, "label").Line, Is.EqualTo(6));
            Assert.That(Where(printed, "steps[2]").Line, Is.EqualTo(8));
            Assert.That(Where(printed, "part.limit").Line, Is.EqualTo(9));
        });
    }

    // The point of the item: a modder reading a printed def sees which file each value really came from, so
    // a value a later pack wrote is told apart from the one it replaced (m3-inheritance-patching extends
    // this to the parents and the patches themselves).
    [Test]
    public void FieldsOf_ADefAssembledFromTwoFiles_GivesEachFieldTheFileItsValueCameFrom()
    {
        var printed = DefPrinter.FieldsOf(BoundFromTwoFiles(), Things.Registered());

        Assert.Multiple(() =>
        {
            Assert.That(Where(printed, "count").Pack, Is.EqualTo("base"));
            Assert.That(Where(printed, "count").Path, Is.EqualTo("defs/base.json"));
            Assert.That(Where(printed, "rate").Pack, Is.EqualTo("mod"));
            Assert.That(Where(printed, "rate").Path, Is.EqualTo("defs/patch.json"));
            Assert.That(Value(printed, "rate"), Is.EqualTo("2.5000000000"), "the patch's own value");
            Assert.That(Where(printed, "part.limit").Path, Is.EqualTo("defs/patch.json"),
                "a nested record's fields come from the file that record was written in");
            Assert.That(Where(printed, "steps[1]").Path, Is.EqualTo("defs/base.json"));
        });
    }

    // A rule, a modifier and an effect are fields like any other: a rule prints as its own text and the two
    // records as their parts, so a modder sees what a def really carries and where each part was written.
    [Test]
    public void FieldsOf_ADefCarryingARuleAModifierAndAnEffect_PrintsEachOfThemAndTheirParts()
    {
        var def = Rules.Bind(DefThatCarriesRules, new List<ContentError>())!;

        var printed = DefPrinter.FieldsOf(def, Rules.Registered());

        Assert.That(
            printed.Select(field => (field.Path, field.Kind, field.Value)).ToArray(),
            Is.EqualTo(EveryFieldOfTheRuledDef));
    }

    [Test]
    public void FieldsOf_AFieldTheFileLeftOut_IsNotPrintedAtAll()
    {
        var printed = DefPrinter.FieldsOf(Bound(WholeDef), Things.Registered());

        Assert.That(printed.Select(field => field.Path), Has.None.EqualTo("note"));
    }

    [Test]
    public void FieldsOf_ADefOfEveryFieldKind_PrintsEveryValueTheSameWayWhateverTheCultureIs()
    {
        var invariant = DefPrinter.FieldsOf(Bound(WholeDef), Things.Registered());

        using var culture = new WhileTheCultureIs(WhileTheCultureIs.WhereNumbersReadDifferently());
        var printed = DefPrinter.FieldsOf(Bound(WholeDef), Things.Registered());

        Assert.That(printed, Is.EqualTo(invariant));
    }

    // The boundary: whoever prints a def hands in the registry that bound it, so a def type the registry
    // does not know is a mistake in the caller and is said so rather than printed as a def with no fields.
    [Test]
    public void FieldsOf_ADefTypeTheRegistryDoesNotKnow_ThrowsNamingTheDefType()
    {
        var def = Bound(WholeDef);

        var refused = Assert.Throws<ArgumentException>(
            () => DefPrinter.FieldsOf(def, new DefTypeRegistry()));

        Assert.That(refused!.Message, Does.Contain(Things.Type.ToString()));
    }

    private static ContentLocation Where(ImmutableArray<PrintedDefField> printed, string path) =>
        Only(printed, path).Where;

    private static string Value(ImmutableArray<PrintedDefField> printed, string path) =>
        Only(printed, path).Value;

    private static PrintedDefField Only(ImmutableArray<PrintedDefField> printed, string path)
    {
        var found = printed.Where(field => string.Equals(field.Path, path, StringComparison.Ordinal)).ToArray();
        Assert.That(found, Has.Length.EqualTo(1), path);
        return found[0];
    }

    private static BoundDef Bound(string text) =>
        Things.Registered().Binder().BindOne(
            Things.Type,
            Things.Id,
            new WrittenFields(ContentFiles.ReadWithoutFault(text).Root.Child(0)),
            new List<ContentError>())!;

    /// <summary>
    /// One def whose fields were written in two files, as a merged tree hands them over: the fields of
    /// <see cref="WholeDef"/>, some from a base pack's file and some from a mod's.
    /// </summary>
    private static BoundDef BoundFromTwoFiles()
    {
        var fromBase = Def("base", "defs/base.json", WholeDef);
        var fromPatch = Def("mod", "defs/patch.json", WholeDef.Replace("0.1", "2.5", StringComparison.Ordinal));
        return Things.Registered().Binder().BindOne(
            Things.Type,
            Things.Id,
            new WrittenFields(fromBase.Where, [
                Written(fromBase, "count"),
                Written(fromPatch, "rate"),
                Written(fromBase, "enabled"),
                Written(fromBase, "label"),
                Written(fromBase, "needs"),
                Written(fromBase, "steps"),
                Written(fromPatch, "part"),
            ]),
            new List<ContentError>())!;
    }

    /// <summary>The first def of a file read under a pack and path of its own.</summary>
    private static ContentValue Def(string pack, string path, string text)
    {
        var read = ContentReader.Read(pack, path, Encoding.UTF8.GetBytes(text));
        Assert.That(read.Error, Is.Null);
        return read.File!.Root.Child(0);
    }

    /// <summary>One field of a def as its file wrote it, which is what a merged tree is assembled from.</summary>
    private static ContentValue Written(ContentValue def, string name)
    {
        for (var at = 0; at < def.ChildCount; at++)
        {
            if (string.Equals(def.Child(at).Text, name, StringComparison.Ordinal))
            {
                return def.Child(at);
            }
        }

        throw new ArgumentException($"no field '{name}' was written", nameof(name));
    }
}
