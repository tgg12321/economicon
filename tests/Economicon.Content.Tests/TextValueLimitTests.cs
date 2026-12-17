// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Content.Tests;

public class TextValueLimitTests
{
    private static readonly RuleValueCatalogue NoRuleValues = new([]);

    [Test]
    public void WriteTo_ATextValueWhoseCanonicalEscapesExceedTheLimit_LoadsAgainWithTheSameValue()
    {
        var text = new string('\u2028', 2_000);
        using var folder = TestFolder.Create();
        WritePack(folder, text);
        var registry = Things.Registered();
        using var packs = PackSet.Open([folder.PathOf("text")]);
        var load = Loaded(packs, registry);
        Assert.That(((ThingDef)load.Defs[0].Value).Label, Is.EqualTo(text));
        using var elsewhere = TestFolder.Create();
        var canonical = CanonicalContent.Of(load, packs, registry);
        Assert.That(WrittenForm.TextOf(canonical), Does.Contain(string.Concat(Enumerable.Repeat("\\u2028", 2_000))));
        canonical.WriteTo(elsewhere.Path);

        using var written = PackSet.Open([elsewhere.PathOf("text")]);
        var again = Loaded(written, registry);

        Assert.That(((ThingDef)again.Defs[0].Value).Label, Is.EqualTo(text));
        Assert.That(WrittenForm.FieldsOf(again, registry), Is.EqualTo(WrittenForm.FieldsOf(load, registry)));
    }

    [Test]
    public void Of_ATextValueWhoseEscapesExceedTheLimitButDecodedBytesDoNot_Loads()
    {
        using var folder = TestFolder.Create();
        WritePack(folder, string.Concat(Enumerable.Repeat("\\u0041", DefSet.MaxTextBytes)));
        using var packs = PackSet.Open([folder.PathOf("text")]);

        var load = Loaded(packs, Things.Registered());

        Assert.That(((ThingDef)load.Defs[0].Value).Label, Is.EqualTo(new string('A', DefSet.MaxTextBytes)));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Of_ATextValueWhoseDecodedUtf8BytesExceedTheLimit_RefusesIt(bool escaped)
    {
        var count = (DefSet.MaxTextBytes / 2) + 1;
        var text = escaped ? string.Concat(Enumerable.Repeat("\\u00e9", count)) : new string('\u00e9', count);
        using var folder = TestFolder.Create();
        WritePack(folder, text);
        using var packs = PackSet.Open([folder.PathOf("text")]);
        Assert.That(packs.Errors, Is.Empty);

        var load = ContentLoad.Of(packs, Things.Registered(), NoRuleValues);

        Assert.That(load.Errors, Has.Length.EqualTo(1));
        Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.TextTooLong));
        Assert.That(load.Errors[0].Ids[^1], Is.EqualTo("label"));
        Assert.That(load.Errors[0].Message,
            Does.Contain("a text value holds at most 8192 bytes; this one holds 8194"));
    }

    private static void WritePack(TestFolder folder, string text)
    {
        folder.Write($"text/{PackManifest.FileName}", """
            { "id": "text", "version": "1.0.0", "gameVersions": "(,)" }
            """);
        folder.Write("text/defs/text.json", $$"""
            [
              {
                "type": "sample:thing", "id": "text:first",
                "count": 0, "rate": 0, "enabled": false, "label": "{{text}}",
                "needs": "text:first", "steps": [], "part": { "weight": 0, "limit": 0 }
              }
            ]
            """);
    }

    private static ContentLoad Loaded(PackSet packs, DefTypeRegistry registry)
    {
        Assert.That(packs.Errors, Is.Empty, string.Join("; ", packs.Errors.Select(fault => fault.ToString())));
        var load = ContentLoad.Of(packs, registry, NoRuleValues);
        Assert.That(load.Errors, Is.Empty, string.Join("; ", load.Errors.Select(fault => fault.ToString())));
        return load;
    }
}
