// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// What the schema says about each of the field names the loader keeps for itself and for patching
/// (<see cref="ReservedFieldNames.All"/>). Two of them the loader reads off every entry, so every form of one
/// states them; the other five it takes only where it acts on them - a parent where the entry declares a def,
/// an operation's name on the form of that operation - and no def type may declare any of them
/// (DefTypeRegistry), so none is ever a field of the def type itself.
/// </summary>
internal sealed class DefSchemaReservedNameTests
{
    private static readonly NamespacedId ThingType = new("sample:thing");

    // Every name the loader keeps, as these tests cover them: the two it reads off a def and the five it
    // keeps for inheritance and patching.
    private static readonly string[] TheNamesCoveredHere =
        [ReservedFieldNames.Type, ReservedFieldNames.Id, "parent", "add", "replace", "patch", "remove"];

    [TestCase(ReservedFieldNames.Type, TestName = "the name a def writes its type under")]
    [TestCase(ReservedFieldNames.Id, TestName = "the name a def writes its own ID under")]
    public void Of_ANameTheLoaderReadsOffEveryDef_IsAFieldOfEveryFormAndRequiredOfIt(string name)
    {
        var schema = SampleThing();

        Assert.Multiple(() =>
        {
            Assert.That(EveryForm(schema).Select(form => Schemas.FieldNamesOf(form).Contains(name, Exactly)),
                Is.All.True);
            Assert.That(EveryForm(schema).Select(form => Schemas.RequiredOf(form).Contains(name, Exactly)),
                Is.All.True);
        });
    }

    [TestCase("parent", TestName = "the name inheritance reads")]
    [TestCase("add", TestName = "the name a pack adds with")]
    [TestCase("replace", TestName = "the name a pack replaces with")]
    [TestCase("patch", TestName = "the name a pack patches with")]
    [TestCase("remove", TestName = "the name a pack removes with")]
    public void Of_ANameKeptForPatching_IsStatedByTheFormsTheLoaderTakesItOnAndNoOther(string name)
    {
        var schema = SampleThing();

        Assert.That(
            EveryForm(schema).Select(form => Schemas.FieldNamesOf(form).Contains(name, Exactly)),
            Is.EqualTo(EveryOperation().Select(operation => TheLoaderTakesItOn(name, operation))));
    }

    [TestCase("parent", TestName = "the name inheritance reads")]
    [TestCase("add", TestName = "the name a pack adds with")]
    [TestCase("replace", TestName = "the name a pack replaces with")]
    [TestCase("patch", TestName = "the name a pack patches with")]
    [TestCase("remove", TestName = "the name a pack removes with")]
    public void Of_ANameKeptForPatching_IsNoFieldOfTheDefTypeAtAnyDepth(string name)
    {
        var schema = SampleThing();
        var declaring = Schemas.Declaring(schema);

        Assert.Multiple(() =>
        {
            Assert.That(Schemas.OwnFieldNamesOf(declaring), Does.Not.Contain(name));
            Assert.That(Schemas.FieldNamesOf(Schemas.BodyOf(schema, DefOperation.Patch)),
                Does.Not.Contain(name),
                "nor in the body an operation writes the fields in, which the loader reads the same way");
            Assert.That(Schemas.FieldNamesOf(Schemas.FieldOf(declaring, "measure")), Does.Not.Contain(name),
                "nor in a record nested in the def, where the loader calls it an unknown field");
            Assert.That(Schemas.RefusesUnknownFields(declaring), Is.True);
        });
    }

    [Test]
    public void All_TheNamesTheseTestsCover_AreEveryNameTheLoaderKeeps()
    {
        Assert.That(TheNamesCoveredHere, Is.EqualTo(ReservedFieldNames.All),
            "a name the loader starts keeping needs a case here saying what the schema does with it");
    }

    // Whether the loader itself reads this name off an entry that writes this operation: a parent wherever the
    // operation declares a def, and an operation's own name only on that operation (DefSet.Entries).
    private static bool TheLoaderTakesItOn(string name, DefOperation operation)
        => string.Equals(name, ReservedFieldNames.Parent, StringComparison.Ordinal)
            ? new WrittenOperation(operation, default).Declares
            : operation is not DefOperation.Declare
                && string.Equals(name, ReservedFieldNames.NameOf(operation), StringComparison.Ordinal);

    private static DefOperation[] EveryOperation() => Enum.GetValues<DefOperation>();

    private static IEnumerable<JsonObject> EveryForm(JsonObject schema)
        => EveryOperation().Select(operation => Schemas.FormOf(schema, operation));

    private static StringComparer Exactly => StringComparer.Ordinal;

    private static JsonObject SampleThing()
    {
        var registry = new DefTypeRegistry();
        SampleBasePack.BasePack.Register(registry);
        return DefSchema.Of(registry, ThingType);
    }
}
