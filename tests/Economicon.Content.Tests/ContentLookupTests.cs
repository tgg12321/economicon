// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// Packs in load order answer two different questions (goal, *Layered lookup*). Def loading reads every
/// pack's files, pack by pack, because a def in a later pack overrides by ID and not by path; every other
/// file is overridden by path, so a path resolves to the file of the latest pack that holds it.
/// </summary>
public class ContentLookupTests
{
    private const string Shared = "text/names.json";

    private const string OnlyInTheBase = "art/logo.png";

    private static readonly string[] EveryPacksFiles =
    [
        "base/art/logo.png",
        "base/pack.json",
        "base/text/names.json",
        "mid/defs/goods.json",
        "mid/pack.json",
        "mid/text/names.json",
        "top/pack.json",
        "top/text/names.json",
    ];

    private static readonly string[] TheEarlierTwo = ["base", "mid"];

    [Test]
    public void Files_OfPacksInLoadOrder_ListsThemPackByPackAndInOrdinalPathOrderWithinAPack()
    {
        using var set = ThreePacks();

        var lookup = ContentLookup.Of(set.Packs);

        Assert.That(Named(lookup.Files), Is.EqualTo(EveryPacksFiles).AsCollection);
    }

    [Test]
    public void Find_APathThreePacksHold_GivesTheLatestPackAndNamesThePacksItOverrides()
    {
        using var set = ThreePacks();
        var lookup = ContentLookup.Of(set.Packs);

        var found = lookup.Find(Shared);

        Assert.That(found.Error, Is.Null);
        Assert.That(found.File!.Value.Pack.Pack, Is.EqualTo("top"));
        Assert.That(found.File.Value.Path, Is.EqualTo(Shared));
        Assert.That(found.Overrides, Is.EqualTo(TheEarlierTwo).AsCollection);
    }

    [Test]
    public void Find_TheFileItGivesBack_ReadsTheLatestPacksBytes()
    {
        using var set = ThreePacks();
        var lookup = ContentLookup.Of(set.Packs);

        var read = lookup.Find(Shared).File!.Value.Read();

        Assert.That(read.Error, Is.Null);
        Assert.That(System.Text.Encoding.UTF8.GetString(read.Bytes.Span), Is.EqualTo("{ \"from\": \"top\" }"));
    }

    [Test]
    public void Find_APathOnlyTheFirstPackHolds_GivesThatPackAndOverridesNothing()
    {
        using var set = ThreePacks();
        var lookup = ContentLookup.Of(set.Packs);

        var found = lookup.Find(OnlyInTheBase);

        Assert.That(found.Error, Is.Null);
        Assert.That(found.File!.Value.Pack.Pack, Is.EqualTo("base"));
        Assert.That(found.Overrides, Is.Empty);
    }

    [Test]
    public void Find_APathInAnArchivePackUnderAFolderPack_GivesTheArchivesFile()
    {
        // The set is mixed on purpose: the middle pack is a zip and the other two are folders, so a lookup
        // that only understood one kind of pack would fail here (goal, *Folders and archives*).
        using var set = ThreePacks();
        var lookup = ContentLookup.Of(set.Packs);

        var found = lookup.Find("defs/goods.json");

        Assert.That(found.Error, Is.Null);
        Assert.That(found.File!.Value.Pack, Is.InstanceOf<ZipPack>());
        Assert.That(found.File.Value.Pack.Pack, Is.EqualTo("mid"));
    }

    [Test]
    public void Find_APathNoPackHolds_IsReportedAsNotFoundRatherThanThrowing()
    {
        using var set = ThreePacks();
        var lookup = ContentLookup.Of(set.Packs);

        var found = lookup.Find("text/missing.json");

        Assert.That(found.Ok, Is.False);
        Assert.That(found.File, Is.Null);
        Assert.That(found.Error!.Kind, Is.EqualTo(ContentErrorKind.FileNotInPack));
        Assert.That(found.Error.Where.Path, Is.EqualTo("text/missing.json"));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Find_OverNoPacksAtAll_IsReportedAsNotFound(bool neverBuilt)
    {
        // Both ways of having no packs: an empty list, and the list a caller never built. A game with no
        // packs is a game asking for files nothing holds, not a crash.
        var lookup = ContentLookup.Of(neverBuilt ? default : []);

        Assert.That(lookup.Files, Is.Empty);
        Assert.That(lookup.Find(Shared).Error?.Kind, Is.EqualTo(ContentErrorKind.FileNotInPack));
    }

    [TestCase("../out.json")]
    [TestCase("/abs.json")]
    [TestCase("back\\slash.json")]
    [TestCase("")]
    public void Find_APathNoPackCouldHold_IsRefusedByTheOnePathRule(string path)
    {
        using var set = ThreePacks();
        var lookup = ContentLookup.Of(set.Packs);

        var found = lookup.Find(path);

        Assert.That(found.Error!.Kind, Is.EqualTo(ContentErrorKind.PathNotInsidePack));
    }

    private static string[] Named(ImmutableArray<PackFile> files)
    {
        var named = new string[files.Length];
        for (var index = 0; index < files.Length; index++)
        {
            named[index] = $"{files[index].Pack.Pack}/{files[index].Path}";
        }

        return named;
    }

    /// <summary>
    /// Three packs in load order - base, mid, top - holding one path all three have, one only the base has
    /// and one only the middle has. The middle is an archive and the others folders, so every test here
    /// runs over both kinds of pack.
    /// </summary>
    private static PackSet ThreePacks()
    {
        var holder = TestFolder.Create();
        var packs = ImmutableArray.CreateBuilder<ContentPack>(3);
        packs.Add(Folder(holder, "base", [
            ("pack.json", Manifest("base")),
            (Shared, "{ \"from\": \"base\" }"),
            (OnlyInTheBase, "a logo"),
        ]));
        packs.Add(Zip(holder, "mid", [
            ("pack.json", Manifest("mid")),
            (Shared, "{ \"from\": \"mid\" }"),
            ("defs/goods.json", "{ \"from\": \"mid\" }"),
        ]));
        packs.Add(Folder(holder, "top", [
            ("pack.json", Manifest("top")),
            (Shared, "{ \"from\": \"top\" }"),
        ]));
        return new PackSet(holder, packs.MoveToImmutable());
    }

    private static string Manifest(string id) =>
        $"{{ \"id\": \"{id}\", \"version\": \"1.0.0\", \"games\": \"[1.0.0,2.0.0)\" }}";

    private static ContentPack Folder(TestFolder holder, string id, (string Path, string Text)[] files)
    {
        foreach (var file in files)
        {
            holder.Write($"{id}/{file.Path}", file.Text);
        }

        var opened = FolderPack.Open(id, holder.PathOf(id));
        Assert.That(opened.Error, Is.Null, $"expected no fault opening '{id}' but got one");
        return opened.Pack!;
    }

    private static ContentPack Zip(TestFolder holder, string id, (string Path, string Text)[] files)
    {
        holder.WriteBytes($"{id}.zip", TestZip.OfText(files));
        var opened = ZipPack.Open(id, holder.PathOf($"{id}.zip"));
        Assert.That(opened.Error, Is.Null, $"expected no fault opening '{id}' but got one");
        return opened.Pack!;
    }

    private sealed class PackSet(TestFolder holder, ImmutableArray<ContentPack> packs) : IDisposable
    {
        public ImmutableArray<ContentPack> Packs { get; } = packs;

        public void Dispose()
        {
            foreach (var pack in Packs)
            {
                pack.Dispose();
            }

            holder.Dispose();
        }
    }
}
