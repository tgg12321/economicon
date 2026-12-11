// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// What the schema says about each of the field names the loader keeps for itself and for patching
/// (<see cref="ReservedFieldNames.All"/>). Two of them the loader reads off every def, so the schema states
/// them; the other five no def type may declare (DefTypeRegistry) and the loader refuses a def that writes
/// one (DefBinderTests.Bind_ADefWithAFieldUnderAReservedName_SaysSoNamingTheName), so the schema states none
/// of them and refuses them with every other field nobody declared.
/// </summary>
public class DefSchemaReservedNameTests
{
    private static readonly NamespacedId ThingType = new("sample:thing");

    // Every name the loader keeps, as these tests cover them: the two it reads off a def and the five it
    // keeps for inheritance and patching.
    private static readonly string[] TheNamesCoveredHere =
        [ReservedFieldNames.Type, ReservedFieldNames.Id, "parent", "add", "replace", "patch", "remove"];

    [TestCase(ReservedFieldNames.Type, TestName = "the name a def writes its type under")]
    [TestCase(ReservedFieldNames.Id, TestName = "the name a def writes its own ID under")]
    public void Of_ANameTheLoaderReadsOffEveryDef_IsAFieldOfTheSchemasOwnAndIsRequired(string name)
    {
        var schema = SampleThing();

        Assert.Multiple(() =>
        {
            Assert.That(Schemas.FieldNamesOf(schema), Does.Contain(name));
            Assert.That(Schemas.RequiredOf(schema), Does.Contain(name));
        });
    }

    [TestCase("parent", TestName = "the name inheritance will read")]
    [TestCase("add", TestName = "the name a pack will add with")]
    [TestCase("replace", TestName = "the name a pack will replace with")]
    [TestCase("patch", TestName = "the name a pack will patch with")]
    [TestCase("remove", TestName = "the name a pack will remove with")]
    public void Of_ANameKeptForPatching_IsStatedNowhereAndRefusedAsTheLoaderRefusesIt(string name)
    {
        var schema = SampleThing();

        Assert.Multiple(() =>
        {
            Assert.That(Schemas.FieldNamesOf(schema), Does.Not.Contain(name));
            Assert.That(Schemas.RefusesUnknownFields(schema), Is.True);
            Assert.That(Schemas.FieldNamesOf(Schemas.FieldOf(schema, "measure")), Does.Not.Contain(name),
                "nor in a record nested in the def, where the loader calls it an unknown field");
        });
    }

    [Test]
    public void All_TheNamesTheseTestsCover_AreEveryNameTheLoaderKeeps()
    {
        Assert.That(TheNamesCoveredHere, Is.EqualTo(ReservedFieldNames.All),
            "a name the loader starts keeping needs a case here saying what the schema does with it");
    }

    private static JsonObject SampleThing()
    {
        var registry = new DefTypeRegistry();
        SampleBasePack.BasePack.Register(registry);
        return DefSchema.Of(registry, ThingType);
    }
}
