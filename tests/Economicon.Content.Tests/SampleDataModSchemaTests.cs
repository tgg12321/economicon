// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// The sample data mod against the schema of the def type it changes: every entry the mod really ships, one
/// per way a pack may change a def, is accepted, and two entries the loader refuses are refused too. These
/// read the mod's committed files, so an editor and a load agree on the content this repo loads.
/// </summary>
internal sealed class SampleDataModSchemaTests
{
    private static readonly NamespacedId ThingType = new("sample:thing");

    private const string Changes = "defs/changes.json";

    [TestCase("sample.mod:thing-added", TestName = "the def the mod adds")]
    [TestCase("sample:thing-swap", TestName = "the def the mod replaces whole")]
    [TestCase("sample:thing-001", TestName = "the def the mod patches one field of")]
    [TestCase("sample:thing-spare", TestName = "the def the mod removes")]
    public void Of_ADefTheSampleDataModChanges_IsAccepted(string id)
    {
        var change = WrittenEntries.In(SampleDataModTests.Folder, Changes, id);

        Assert.That(SchemaFit.ReasonTheSchemaRefuses(SampleThing(), change), Is.Null);
    }

    [Test]
    public void Of_ADefWithAFieldWrittenBesideAnOperation_IsRefused()
    {
        var beside = WrittenEntries.In(SampleDataModTests.Folder, Changes, "sample:thing-001");
        beside["count"] = (JsonNode?)9;

        Assert.That(SchemaFit.ReasonTheSchemaRefuses(SampleThing(), beside), Is.Not.Null,
            "the loader refuses it, so an editor must too");
    }

    [Test]
    public void Of_APatchThatNamesAParent_IsRefused()
    {
        var patch = WrittenEntries.In(SampleDataModTests.Folder, Changes, "sample:thing-001");
        patch[ReservedFieldNames.Parent] = (JsonNode?)"sample:thing-parent";

        Assert.That(SchemaFit.ReasonTheSchemaRefuses(SampleThing(), patch), Is.Not.Null);
    }

    private static JsonObject SampleThing()
    {
        var registry = new DefTypeRegistry();
        SampleBasePack.BasePack.Register(registry);
        return DefSchema.Of(registry, ThingType);
    }
}
