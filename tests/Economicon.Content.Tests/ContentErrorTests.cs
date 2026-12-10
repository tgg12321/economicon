// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// The content error is the one type every later loading stage reports through, so its JSON form is fixed
/// here: the same keys whatever the fault, with the second place named only when a fault has one.
/// </summary>
public class ContentErrorTests
{
    [Test]
    public void WriteJson_AReaderFault_HasThePackFileLineColumnStageKindAndMessage()
    {
        var error = ContentFiles.Fault("{\n  \"a\": @\n}");

        var json = JsonOf(error);

        Assert.That(json, Does.Contain("\"stage\":\"reading\""));
        Assert.That(json, Does.Contain("\"kind\":\"stray-character\""));
        Assert.That(json, Does.Contain($"\"pack\":\"{ContentFiles.Pack}\""));
        Assert.That(json, Does.Contain("\"path\":\"defs/thing.json\""));
        Assert.That(json, Does.Contain("\"line\":2"));
        Assert.That(json, Does.Contain("\"column\":8"));
        Assert.That(json, Does.Contain("\"message\":"));
        Assert.That(json, Does.Not.Contain("\"also\""));
        Assert.That(json, Does.Not.Contain("\"ids\""));
    }

    [Test]
    public void WriteJson_AFaultWithASecondPlace_NamesBothPlaces()
    {
        var error = ContentFiles.Fault("{\n  \"a\": 1,\n  \"a\": 2\n}");

        var json = JsonOf(error);

        Assert.That(json, Does.Contain("\"kind\":\"repeated-key\""));
        Assert.That(json, Does.Contain("\"line\":3"));
        Assert.That(json, Does.Contain("\"also\":{"));
        Assert.That(json, Does.Contain("\"line\":2"));
    }

    [Test]
    public void WriteJson_AFaultThatNamesIds_ListsThem()
    {
        var error = new ContentError(
            ContentErrorKind.RepeatedKey,
            ContentStage.Reading,
            new ContentLocation("base", "pack.json", 1, 1),
            "two packs claim one name")
        {
            Ids = ["base", "mod"],
        };

        var json = JsonOf(error);

        Assert.That(json, Does.Contain("\"ids\":[\"base\",\"mod\"]"));
    }

    [Test]
    public void ToString_AFault_NamesThePackFileLineAndColumn()
    {
        var error = ContentFiles.Fault("{\n  \"a\": @\n}");

        Assert.That(error.ToString(), Does.StartWith($"{ContentFiles.Pack}/defs/thing.json:2:8: stray-character:"));
    }

    [Test]
    public void ToString_AFaultAboutAPathAcrossEveryPack_NamesThePathWithoutAPackBeforeIt()
    {
        // A path looked up across a load order belongs to no one pack, so there is no pack name to lead
        // with and nothing for a separator to separate.
        var error = new ContentError(
            ContentErrorKind.FileNotInPack,
            ContentStage.Reading,
            new ContentLocation(string.Empty, "text/missing.json", 0, 0),
            "no pack in the load order has a file at that path");

        Assert.That(error.ToString(), Does.StartWith("text/missing.json: file-not-in-pack:"));
    }

    [Test]
    public void KindName_EveryKind_HasItsOwnName()
    {
        var kinds = Enum.GetValues<ContentErrorKind>();

        var names = kinds.Select(ContentError.NameOf).ToArray();

        Assert.That(names, Is.Unique);
        Assert.That(names, Has.None.Empty);
    }

    private static string JsonOf(ContentError error)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            error.WriteJson(writer);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
