// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Content.Tests;

public class CanonicalDefSplittingTests
{
    private const int SmallThreshold = 400;
    private static readonly RuleValueCatalogue RuleValues = new([]);
    private static readonly int[] DefsPerFile = [2, 1, 2];
    private static readonly string[] SplitPaths =
    [
        "split/defs/defs-0001.json", "split/defs/defs-0002.json", "split/defs/defs-0003.json",
    ];
    private static readonly string[] SinglePath = ["split/defs/defs.json"];

    [Test]
    public void WriteTo_SplitDefs_ReloadsEveryDefInOrderWithTheSameFields()
    {
        using var source = SourceFolder();
        using var packs = PackSet.Open([source.PathOf("split")]);
        var registry = Registered();
        var load = Loaded(packs, registry);
        var content = CanonicalContent.Of(load, packs, registry, SmallThreshold);
        var defs = content.Files.Skip(1).ToArray();
        Assert.That(defs.Select(file => file.Path), Is.EqualTo(SplitPaths));
        for (var index = 0; index < defs.Length; index++)
        {
            using var json = JsonDocument.Parse(defs[index].Text);
            Assert.That(json.RootElement.GetArrayLength(), Is.EqualTo(DefsPerFile[index]));
            var bytes = Encoding.UTF8.GetByteCount(defs[index].Text);
            Assert.That(bytes > SmallThreshold, Is.EqualTo(index == 1));
        }

        using var destination = TestFolder.Create();
        content.WriteTo(destination.Path);
        using var written = PackSet.Open([destination.PathOf("split")]);
        var again = Loaded(written, registry);
        Assert.That(again.Defs.Select(def => def.Id), Is.EqualTo(load.Defs.Select(def => def.Id)));
        Assert.That(RoundTrip.ReasonTheWrittenContentDiffers(load, again, registry), Is.Null);
    }

    [Test]
    public void WriteTo_SplitDefsTwice_WritesIdenticalPathsAndBytes()
    {
        using var source = SourceFolder();
        using var packs = PackSet.Open([source.PathOf("split")]);
        var registry = Registered();
        var load = Loaded(packs, registry);
        using var once = TestFolder.Create();
        using var twice = TestFolder.Create();
        CanonicalContent.Of(load, packs, registry, SmallThreshold).WriteTo(once.Path);
        CanonicalContent.Of(load, packs, registry, SmallThreshold).WriteTo(twice.Path);

        Assert.That(WrittenForm.BytesOf(twice.Path), Is.EqualTo(WrittenForm.BytesOf(once.Path)));
    }

    [Test]
    public void Of_DefsExactlyAtTheThreshold_KeepsTheOriginalNameAndText()
    {
        using var source = SourceFolder();
        using var packs = PackSet.Open([source.PathOf("split")]);
        var registry = Registered();
        var load = Loaded(packs, registry);
        var original = CanonicalContent.Of(load, packs, registry);
        var bytes = Encoding.UTF8.GetByteCount(original.Files[1].Text);
        var fits = CanonicalContent.Of(load, packs, registry, bytes);

        Assert.That(fits.Files.Skip(1).Select(file => file.Path), Is.EqualTo(SinglePath));
        Assert.That(fits.Files, Is.EqualTo(original.Files));
        Assert.That(CanonicalContent.Of(load, packs, registry, bytes - 1).Files.Length, Is.GreaterThan(2));
    }

    private static TestFolder SourceFolder()
    {
        var folder = TestFolder.Create();
        folder.Write("split/pack.json", """
            { "id": "split", "version": "1.0.0", "gameVersions": "(,)" }
            """);
        var defs = Enumerable.Range(1, 5).Select(index => GroupText(index, index == 3 ? 400 : 1));
        folder.Write("split/defs/source.json", "[" + string.Join(",", defs) + "]");
        return folder;
    }

    private static string GroupText(int index, int repeats)
    {
        var label = string.Concat(Enumerable.Repeat("café", repeats));
        return $$"""
            { "type": "sample:group", "id": "split:group-{{index}}", "members": [], "measures": [],
              "labels": ["{{label}}"], "flags": [], "rates": [] }
            """;
    }

    private static DefTypeRegistry Registered()
    {
        var registry = new DefTypeRegistry();
        BasePack.Register(registry);
        return registry;
    }

    private static ContentLoad Loaded(PackSet packs, DefTypeRegistry registry)
    {
        Assert.That(packs.Errors, Is.Empty);
        var load = ContentLoad.Of(packs, registry, RuleValues);
        Assert.That(load.Errors, Is.Empty);
        return load;
    }
}
